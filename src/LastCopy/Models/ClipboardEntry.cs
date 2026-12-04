using System.Text;

namespace LastCopy.Models;

public sealed class ClipboardEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Text { get; set; } = string.Empty;
    public DateTimeOffset CopiedAt { get; set; } = DateTimeOffset.UtcNow;
    public bool IsPinned { get; set; }

    public string GetSingleLinePreview(int maxLength = 52)
    {
        if (string.IsNullOrEmpty(Text)) return string.Empty;

        var sb = new StringBuilder(Math.Min(Text.Length, maxLength + 16));
        bool lastWasSpace = true;
        foreach (char ch in Text)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace)
                {
                    sb.Append(' ');
                    lastWasSpace = true;
                }
            }
            else
            {
                sb.Append(ch);
                lastWasSpace = false;
            }

            if (sb.Length > maxLength + 4) break;
        }

        string normalized = sb.ToString().Trim();
        if (normalized.Length <= maxLength) return normalized;
        return normalized[..maxLength].TrimEnd() + "...";
    }

    public string GetMultiLinePreview(int maxLines = 2, int maxChars = 140)
    {
        if (string.IsNullOrEmpty(Text)) return string.Empty;

        string[] rawLines = Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var selected = new List<string>(maxLines);
        foreach (string raw in rawLines)
        {
            string trimmed = raw.Trim();
            if (trimmed.Length == 0) continue;
            selected.Add(trimmed);
            if (selected.Count >= maxLines) break;
        }

        if (selected.Count == 0) return GetSingleLinePreview(maxChars);

        string joined = string.Join(Environment.NewLine, selected);
        bool hadMoreLines = rawLines.Count(l => !string.IsNullOrWhiteSpace(l)) > selected.Count;
        if (joined.Length > maxChars)
        {
            return joined[..maxChars].TrimEnd() + "...";
        }

        return hadMoreLines ? joined + " ..." : joined;
    }

    public string GetRelativeTime()
    {
        TimeSpan age = DateTimeOffset.UtcNow - CopiedAt;
        if (age.TotalSeconds < 45) return "Just now";
        if (age.TotalMinutes < 60) return $"{(int)age.TotalMinutes}m ago";
        if (age.TotalHours < 24) return $"{(int)age.TotalHours}h ago";
        if (age.TotalDays < 2) return "Yesterday";
        return CopiedAt.LocalDateTime.ToString("MMM d");
    }

    public string GetStatsLabel()
    {
        int chars = Text.Length;
        int lines = 1;
        for (int i = 0; i < Text.Length; i++)
        {
            if (Text[i] == '\n') lines++;
        }

        return lines > 1
            ? $"{lines} lines · {chars} chars"
            : $"{chars} {(chars == 1 ? "char" : "chars")}";
    }
}
