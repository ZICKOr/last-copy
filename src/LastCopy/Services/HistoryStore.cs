using System.Text;
using System.Text.Json;
using LastCopy.Models;

namespace LastCopy.Services;

public sealed class HistoryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _historyPath;
    private readonly string _settingsPath;
    private readonly List<ClipboardEntry> _entries = [];

    public event EventHandler? HistoryChanged;
    public event EventHandler? SettingsChanged;

    public AppSettings Settings { get; private set; } = new();
    public IReadOnlyList<ClipboardEntry> Entries => _entries;

    public HistoryStore(string? dataDirectory = null)
    {
        string baseDir = string.IsNullOrWhiteSpace(dataDirectory)
            ? AppContext.BaseDirectory
            : dataDirectory;
        Directory.CreateDirectory(baseDir);

        _historyPath = Path.Combine(baseDir, "history.json");
        _settingsPath = Path.Combine(baseDir, "settings.json");

        LoadSettings();
        LoadHistory();
    }

    public string DataDirectory => Path.GetDirectoryName(_historyPath) ?? AppContext.BaseDirectory;

    public bool AddOrPromote(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;

        int existingIndex = _entries.FindIndex(e => string.Equals(e.Text, text, StringComparison.Ordinal));
        if (existingIndex >= 0)
        {
            ClipboardEntry existing = _entries[existingIndex];
            bool alreadyAtSectionTop = existingIndex == 0 ||
                (!existing.IsPinned && _entries[existingIndex - 1].IsPinned);
            existing.CopiedAt = DateTimeOffset.UtcNow;

            if (!alreadyAtSectionTop)
            {
                _entries.RemoveAt(existingIndex);
                InsertAtSectionTop(existing);
            }
            else if (existingIndex == 0 && (DateTimeOffset.UtcNow - existing.CopiedAt).TotalSeconds < 1)
            {
                // Still save timestamp update when promoted.
            }

            SaveHistory();
            HistoryChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        var entry = new ClipboardEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            Text = text,
            CopiedAt = DateTimeOffset.UtcNow,
            IsPinned = false
        };

        InsertAtSectionTop(entry);
        TrimUnpinnedInternal(Settings.MaxItems);
        SaveHistory();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool TogglePin(string id)
    {
        int index = _entries.FindIndex(e => string.Equals(e.Id, id, StringComparison.Ordinal));
        if (index < 0) return false;

        ClipboardEntry target = _entries[index];
        target.IsPinned = !target.IsPinned;
        SortEntries();
        TrimUnpinnedInternal(Settings.MaxItems);
        SaveHistory();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool Remove(string id)
    {
        int index = _entries.FindIndex(e => string.Equals(e.Id, id, StringComparison.Ordinal));
        if (index < 0) return false;

        _entries.RemoveAt(index);
        SaveHistory();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void ClearUnpinned()
    {
        int removed = _entries.RemoveAll(e => !e.IsPinned);
        if (removed == 0) return;

        SaveHistory();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearAll()
    {
        if (_entries.Count == 0) return;

        _entries.Clear();
        SaveHistory();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateSettings(AppSettings updated)
    {
        updated.Normalize();
        Settings = updated;
        SaveSettings();

        if (TrimUnpinnedInternal(Settings.MaxItems))
        {
            SaveHistory();
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        }

        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void TrimToLimit(int maxItems)
    {
        Settings.MaxItems = Math.Clamp(maxItems, AppSettings.MinHistoryLimit, AppSettings.MaxHistoryLimit);
        if (TrimUnpinnedInternal(Settings.MaxItems))
        {
            SaveHistory();
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public IReadOnlyList<ClipboardEntry> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return _entries;
        }

        string trimmed = query.Trim();
        return _entries
            .Where(e => e.Text.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private void InsertAtSectionTop(ClipboardEntry entry)
    {
        if (entry.IsPinned)
        {
            _entries.Insert(0, entry);
            return;
        }

        int insertIndex = _entries.FindIndex(e => !e.IsPinned);
        if (insertIndex < 0)
        {
            _entries.Add(entry);
        }
        else
        {
            _entries.Insert(insertIndex, entry);
        }
    }

    private void SortEntries()
    {
        _entries.Sort((a, b) =>
        {
            int pinCmp = b.IsPinned.CompareTo(a.IsPinned);
            return pinCmp != 0 ? pinCmp : b.CopiedAt.CompareTo(a.CopiedAt);
        });
    }

    private bool TrimUnpinnedInternal(int maxUnpinned)
    {
        int unpinnedCount = 0;
        bool changed = false;
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].IsPinned) continue;
            unpinnedCount++;
            if (unpinnedCount > maxUnpinned)
            {
                _entries.RemoveAt(i);
                i--;
                changed = true;
            }
        }
        return changed;
    }

    private void LoadSettings()
    {
        if (!File.Exists(_settingsPath))
        {
            Settings = new AppSettings();
            return;
        }

        try
        {
            string json = File.ReadAllText(_settingsPath, Encoding.UTF8);
            AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            Settings = loaded ?? new AppSettings();
            Settings.Normalize();
        }
        catch
        {
            Settings = new AppSettings();
        }
    }

    private void SaveSettings()
    {
        try
        {
            string json = JsonSerializer.Serialize(Settings, JsonOptions);
            WriteAtomic(_settingsPath, json);
        }
        catch
        {
            // Ignore write errors to keep tray app resilient.
        }
    }

    private void LoadHistory()
    {
        _entries.Clear();
        if (!File.Exists(_historyPath)) return;

        try
        {
            string raw = File.ReadAllText(_historyPath, Encoding.UTF8).Trim();
            if (string.IsNullOrEmpty(raw)) return;

            using JsonDocument doc = JsonDocument.Parse(raw);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return;

            DateTimeOffset migrationBase = DateTimeOffset.UtcNow;
            int idx = 0;
            bool migratedLegacy = false;

            foreach (JsonElement elem in doc.RootElement.EnumerateArray())
            {
                if (elem.ValueKind == JsonValueKind.String)
                {
                    migratedLegacy = true;
                    string? text = elem.GetString();
                    if (!string.IsNullOrWhiteSpace(text) &&
                        !_entries.Any(e => string.Equals(e.Text, text, StringComparison.Ordinal)))
                    {
                        _entries.Add(new ClipboardEntry
                        {
                            Id = Guid.NewGuid().ToString("N"),
                            Text = text,
                            CopiedAt = migrationBase.AddSeconds(-idx),
                            IsPinned = false
                        });
                    }
                }
                else if (elem.ValueKind == JsonValueKind.Object)
                {
                    ClipboardEntry? entry = elem.Deserialize<ClipboardEntry>(JsonOptions);
                    if (entry is not null &&
                        !string.IsNullOrWhiteSpace(entry.Text) &&
                        !_entries.Any(e => string.Equals(e.Text, entry.Text, StringComparison.Ordinal)))
                    {
                        if (string.IsNullOrWhiteSpace(entry.Id))
                        {
                            entry.Id = Guid.NewGuid().ToString("N");
                        }
                        if (entry.CopiedAt == default)
                        {
                            entry.CopiedAt = migrationBase.AddSeconds(-idx);
                        }
                        _entries.Add(entry);
                    }
                }

                idx++;
            }

            SortEntries();
            TrimUnpinnedInternal(Settings.MaxItems);
            if (migratedLegacy)
            {
                SaveHistory();
            }
        }
        catch
        {
            // Keep running with empty history if the file is unreadable or malformed.
        }
    }

    private void SaveHistory()
    {
        try
        {
            string json = JsonSerializer.Serialize(_entries, JsonOptions);
            WriteAtomic(_historyPath, json);
        }
        catch
        {
            // Ignore write errors to avoid disrupting clipboard workflow.
        }
    }

    private static void WriteAtomic(string targetPath, string content)
    {
        string tempPath = targetPath + ".tmp";
        File.WriteAllText(tempPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, targetPath, overwrite: true);
    }
}
