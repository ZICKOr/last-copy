using LastCopy.Models;
using LastCopy.UI;

namespace LastCopy.Services;

internal sealed class TrayAppContext : ApplicationContext
{
    private readonly HistoryStore _store;
    private readonly ClipboardService _clipboard;
    private readonly HotkeyService _hotkeyService;
    private readonly PopupForm _popup;
    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _menu;
    private readonly Bitmap _menuHeaderIcon;
    private readonly EventWaitHandle _showSignal;
    private readonly CancellationTokenSource _signalCts = new();

    private SettingsForm? _activeSettings;
    private bool _disposed;

    public TrayAppContext(EventWaitHandle showSignal)
    {
        _showSignal = showSignal;
        _store = new HistoryStore();
        _clipboard = new ClipboardService(_store);
        _hotkeyService = new HotkeyService();
        _menuHeaderIcon = AssetLoader.GetLogoIconBitmap(16);

        _popup = new PopupForm(_store, _clipboard, OpenSettings);
        // Force handle creation so BeginInvoke works from the single-instance signal listener.
        _ = _popup.Handle;

        _menu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            ShowImageMargin = true
        };
        _menu.Opening += (_, _) => RebuildContextMenu();

        _trayIcon = new NotifyIcon
        {
            Icon = AssetLoader.GetTrayIcon(),
            ContextMenuStrip = _menu,
            Visible = true
        };
        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _popup.TogglePopup();
            }
        };
        _trayIcon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _popup.ShowPopup();
            }
        };

        _hotkeyService.HotkeyPressed += (_, _) => _popup.TogglePopup();
        _hotkeyService.ApplyPreset(_store.Settings.HotkeyPreset);

        _store.HistoryChanged += (_, _) => UpdateTrayTooltip();
        _store.SettingsChanged += (_, _) => UpdateTrayTooltip();
        UpdateTrayTooltip();

        StartSignalListener();
    }

    private void StartSignalListener()
    {
        var thread = new Thread(() =>
        {
            WaitHandle[] handles = [_showSignal, _signalCts.Token.WaitHandle];
            while (!_signalCts.IsCancellationRequested)
            {
                int index = WaitHandle.WaitAny(handles);
                if (index != 0) break;

                try
                {
                    if (_popup.IsHandleCreated && !_popup.IsDisposed)
                    {
                        _popup.BeginInvoke(() => _popup.ShowPopup());
                    }
                }
                catch
                {
                    // Ignore shutdown races.
                }
            }
        })
        {
            IsBackground = true,
            Name = "LastCopyShowSignalListener"
        };
        thread.Start();
    }

    private void UpdateTrayTooltip()
    {
        int count = _store.Entries.Count;
        string countText = count == 1 ? "1 item" : $"{count} items";
        string status = _clipboard.IsPaused
            ? "Paused"
            : string.Equals(_hotkeyService.ActivePreset, "Disabled", StringComparison.OrdinalIgnoreCase)
                ? countText
                : $"{countText} · {_hotkeyService.ActivePreset}";

        string text = $"Last Copy — {status}";
        _trayIcon.Text = text.Length > 63 ? text[..63] : text;
    }

    private void RebuildContextMenu()
    {
        _menu.Items.Clear();

        var headerItem = new ToolStripMenuItem("Last Copy")
        {
            Image = _menuHeaderIcon,
            Enabled = false
        };
        _menu.Items.Add(headerItem);
        _menu.Items.Add(new ToolStripSeparator());

        IReadOnlyList<ClipboardEntry> entries = _store.Entries;
        if (entries.Count == 0)
        {
            _menu.Items.Add(new ToolStripMenuItem("Nothing copied yet") { Enabled = false });
        }
        else
        {
            int limit = Math.Min(entries.Count, 15);
            for (int i = 0; i < limit; i++)
            {
                ClipboardEntry entry = entries[i];
                string prefix = entry.IsPinned ? "★ " : string.Empty;
                string label = $"{i + 1}. {prefix}{entry.GetSingleLinePreview(46)}";
                var item = new ToolStripMenuItem(label)
                {
                    ToolTipText = entry.Text.Length > 1000 ? entry.Text[..1000] : entry.Text
                };
                item.Click += (_, _) =>
                {
                    bool shift = (Control.ModifierKeys & Keys.Shift) == Keys.Shift;
                    bool paste = !shift && _store.Settings.AutoPaste;
                    _clipboard.ApplyEntry(entry, paste);
                };
                _menu.Items.Add(item);
            }
        }

        _menu.Items.Add(new ToolStripSeparator());

        string openLabel = string.Equals(_hotkeyService.ActivePreset, "Disabled", StringComparison.OrdinalIgnoreCase)
            ? "Open History Window"
            : $"Open History Window ({_hotkeyService.ActivePreset})";
        var openItem = new ToolStripMenuItem(openLabel);
        openItem.Click += (_, _) => _popup.ShowPopup();
        _menu.Items.Add(openItem);

        var pauseItem = new ToolStripMenuItem(_clipboard.IsPaused ? "Resume Capture" : "Pause Capture")
        {
            Checked = _clipboard.IsPaused
        };
        pauseItem.Click += (_, _) =>
        {
            _clipboard.IsPaused = !_clipboard.IsPaused;
            _popup.UpdatePauseStateVisuals();
            UpdateTrayTooltip();
        };
        _menu.Items.Add(pauseItem);

        var startupItem = new ToolStripMenuItem("Start with Windows")
        {
            Checked = StartupService.IsEnabled()
        };
        startupItem.Click += (_, _) =>
        {
            bool next = !StartupService.IsEnabled();
            _ = StartupService.SetEnabled(next);
            AppSettings updated = new()
            {
                MaxItems = _store.Settings.MaxItems,
                AutoPaste = _store.Settings.AutoPaste,
                HotkeyPreset = _store.Settings.HotkeyPreset,
                StartWithWindows = StartupService.IsEnabled()
            };
            _store.UpdateSettings(updated);
        };
        _menu.Items.Add(startupItem);

        var settingsItem = new ToolStripMenuItem("Settings & About...");
        settingsItem.Click += (_, _) => OpenSettings();
        _menu.Items.Add(settingsItem);

        var clearItem = new ToolStripMenuItem("Clear Unpinned History")
        {
            Enabled = entries.Any(e => !e.IsPinned)
        };
        clearItem.Click += (_, _) => _store.ClearUnpinned();
        _menu.Items.Add(clearItem);

        _menu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => ExitThread();
        _menu.Items.Add(exitItem);
    }

    private void OpenSettings()
    {
        if (_activeSettings is not null && !_activeSettings.IsDisposed)
        {
            _activeSettings.Activate();
            return;
        }

        using var form = new SettingsForm(_store, _hotkeyService);
        _activeSettings = form;
        form.ShowDialog();
        _activeSettings = null;
        UpdateTrayTooltip();
    }

    protected override void ExitThreadCore()
    {
        Cleanup();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Cleanup();
        }
        base.Dispose(disposing);
    }

    private void Cleanup()
    {
        if (_disposed) return;
        _disposed = true;

        _signalCts.Cancel();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _menu.Dispose();
        _menuHeaderIcon.Dispose();
        _popup.Dispose();
        _hotkeyService.Dispose();
        _clipboard.Dispose();
        _signalCts.Dispose();
    }
}
