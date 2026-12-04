using System.Drawing.Drawing2D;
using LastCopy.Models;
using LastCopy.Native;
using LastCopy.Services;

namespace LastCopy.UI;

internal sealed class PopupForm : Form
{
    private static readonly Color BgWindow = Color.FromArgb(15, 23, 42);
    private static readonly Color BgHeader = Color.FromArgb(19, 28, 49);
    private static readonly Color BgInput = Color.FromArgb(24, 35, 58);
    private static readonly Color BgCard = Color.FromArgb(22, 32, 53);
    private static readonly Color BgCardHover = Color.FromArgb(31, 45, 74);
    private static readonly Color BgCardSelected = Color.FromArgb(35, 52, 86);
    private static readonly Color BorderColor = Color.FromArgb(40, 54, 82);
    private static readonly Color AccentCyan = Color.FromArgb(56, 189, 248);
    private static readonly Color AccentAmber = Color.FromArgb(251, 191, 36);
    private static readonly Color DangerRed = Color.FromArgb(248, 113, 113);
    private static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
    private static readonly Color TextMuted = Color.FromArgb(148, 163, 184);

    private enum ActionButtonKind
    {
        None,
        Pin,
        Copy,
        Delete
    }

    private readonly HistoryStore _store;
    private readonly ClipboardService _clipboard;
    private readonly Action _openSettingsAction;

    private readonly PictureBox _logoBox;
    private readonly Label _titleLabel;
    private readonly Label _countBadge;
    private readonly Button _pauseButton;
    private readonly Button _settingsButton;
    private readonly Button _closeButton;
    private readonly TextBox _searchBox;
    private readonly Button _clearSearchButton;
    private readonly HistoryListBox _listBox;
    private readonly Label _emptyLabel;
    private readonly Label _footerHintLabel;
    private readonly LinkLabel _clearUnpinnedLink;
    private readonly ToolTip _toolTip;

    private List<ClipboardEntry> _filtered = [];
    private int _hoveredIndex = -1;
    private ActionButtonKind _hoveredAction = ActionButtonKind.None;
    private bool _suppressDeactivate;
    private Bitmap? _headerLogoBitmap;

    public DateTime LastHiddenUtc { get; private set; } = DateTime.MinValue;

    public PopupForm(HistoryStore store, ClipboardService clipboard, Action openSettingsAction)
    {
        _store = store;
        _clipboard = clipboard;
        _openSettingsAction = openSettingsAction;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        BackColor = BgWindow;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f);
        Size = new Size(412, 540);
        Padding = new Padding(1);
        Icon = AssetLoader.GetAppIcon();

        _toolTip = new ToolTip
        {
            AutoPopDelay = 3000,
            InitialDelay = 350,
            ReshowDelay = 150
        };

        var root = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgWindow
        };

        // Header
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = BgHeader,
            Padding = new Padding(12, 8, 10, 8)
        };

        _headerLogoBitmap = AssetLoader.GetLogoIconBitmap(28);
        _logoBox = new PictureBox
        {
            Image = _headerLogoBitmap,
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(28, 28),
            Location = new Point(12, 10),
            BackColor = Color.Transparent
        };

        _titleLabel = new Label
        {
            Text = "Last Copy",
            Font = new Font("Segoe UI Semibold", 11f, FontStyle.Bold),
            ForeColor = TextPrimary,
            AutoSize = true,
            Location = new Point(48, 13)
        };

        _countBadge = new Label
        {
            Text = "0 items",
            Font = new Font("Segoe UI", 8f),
            ForeColor = AccentCyan,
            BackColor = Color.FromArgb(24, 48, 74),
            AutoSize = true,
            Padding = new Padding(6, 2, 6, 2),
            Location = new Point(132, 15)
        };

        _closeButton = CreateHeaderButton("✕", "Close (Esc)");
        _closeButton.Click += (_, _) => HidePopup();

        _settingsButton = CreateHeaderButton("⚙", "Settings & About");
        _settingsButton.Click += (_, _) =>
        {
            _suppressDeactivate = true;
            try
            {
                HidePopup();
                _openSettingsAction();
            }
            finally
            {
                _suppressDeactivate = false;
            }
        };

        _pauseButton = CreateHeaderButton("⏸", "Pause clipboard capture");
        _pauseButton.Click += (_, _) => TogglePause();

        var headerRight = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 2, 0, 0)
        };
        headerRight.Controls.Add(_closeButton);
        headerRight.Controls.Add(_settingsButton);
        headerRight.Controls.Add(_pauseButton);

        header.Controls.Add(headerRight);
        header.Controls.Add(_countBadge);
        header.Controls.Add(_titleLabel);
        header.Controls.Add(_logoBox);

        // Search row
        var searchContainer = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = BgWindow,
            Padding = new Padding(12, 8, 12, 6)
        };

        var searchInner = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgInput,
            Padding = new Padding(10, 6, 6, 4)
        };
        searchInner.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor);
            e.Graphics.DrawRectangle(pen, 0, 0, searchInner.Width - 1, searchInner.Height - 1);
        };

        _clearSearchButton = new Button
        {
            Dock = DockStyle.Right,
            Width = 24,
            FlatStyle = FlatStyle.Flat,
            Text = "✕",
            Font = new Font("Segoe UI", 8f),
            ForeColor = TextMuted,
            BackColor = BgInput,
            Visible = false,
            TabStop = false,
            Cursor = Cursors.Hand
        };
        _clearSearchButton.FlatAppearance.BorderSize = 0;
        _clearSearchButton.Click += (_, _) =>
        {
            _searchBox!.Clear();
            _searchBox.Focus();
        };

        _searchBox = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = BgInput,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f),
            PlaceholderText = "Search clipboard history..."
        };
        _searchBox.TextChanged += (_, _) =>
        {
            _clearSearchButton.Visible = _searchBox.TextLength > 0;
            RefreshList(keepSelection: false);
        };

        searchInner.Controls.Add(_searchBox);
        searchInner.Controls.Add(_clearSearchButton);
        searchContainer.Controls.Add(searchInner);

        // Body list container
        var bodyPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgWindow,
            Padding = new Padding(10, 2, 10, 4)
        };

        _listBox = new HistoryListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = BgWindow,
            ForeColor = TextPrimary,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 68,
            IntegralHeight = false
        };
        _listBox.DrawItem += OnDrawHistoryItem;
        _listBox.MouseMove += OnListMouseMove;
        _listBox.MouseLeave += (_, _) => UpdateHover(-1, ActionButtonKind.None);
        _listBox.MouseClick += OnListMouseClick;
        _listBox.DoubleClick += (_, _) => ActivateSelectedEntry(forceCopyOnly: false);

        _emptyLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 9.5f),
            Visible = false
        };

        bodyPanel.Controls.Add(_listBox);
        bodyPanel.Controls.Add(_emptyLabel);

        // Footer
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 34,
            BackColor = BgHeader,
            Padding = new Padding(12, 7, 12, 6)
        };

        _clearUnpinnedLink = new LinkLabel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            Text = "Clear unpinned",
            Font = new Font("Segoe UI", 8.25f),
            LinkColor = TextMuted,
            ActiveLinkColor = DangerRed,
            VisitedLinkColor = TextMuted,
            LinkBehavior = LinkBehavior.HoverUnderline,
            TabStop = false
        };
        _clearUnpinnedLink.Click += (_, _) => _store.ClearUnpinned();

        _footerHintLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Enter: Paste · Shift+Enter: Copy · 1–9: Quick",
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8f),
            TextAlign = ContentAlignment.MiddleLeft
        };

        footer.Controls.Add(_clearUnpinnedLink);
        footer.Controls.Add(_footerHintLabel);

        root.Controls.Add(bodyPanel);
        root.Controls.Add(searchContainer);
        root.Controls.Add(header);
        root.Controls.Add(footer);
        Controls.Add(root);

        _store.HistoryChanged += (_, _) =>
        {
            if (IsHandleCreated && InvokeRequired)
            {
                BeginInvoke(() => RefreshList(keepSelection: true));
            }
            else
            {
                RefreshList(keepSelection: true);
            }
        };

        Deactivate += (_, _) =>
        {
            if (!_suppressDeactivate && Visible)
            {
                HidePopup();
            }
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.ApplyDarkWindowAttributes(Handle, roundedCorners: true);
        float scale = DeviceDpi / 96f;
        _listBox.ItemHeight = (int)Math.Round(68 * scale);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(BorderColor);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        Keys keyCode = keyData & Keys.KeyCode;
        bool ctrl = (keyData & Keys.Control) == Keys.Control;
        bool shift = (keyData & Keys.Shift) == Keys.Shift;
        bool alt = (keyData & Keys.Alt) == Keys.Alt;

        if (keyCode == Keys.Escape)
        {
            if (_searchBox.TextLength > 0)
            {
                _searchBox.Clear();
                return true;
            }
            HidePopup();
            return true;
        }

        if (keyCode == Keys.Down)
        {
            MoveSelection(1);
            return true;
        }

        if (keyCode == Keys.Up)
        {
            MoveSelection(-1);
            return true;
        }

        if (keyCode == Keys.Enter && !ctrl && !alt)
        {
            ActivateSelectedEntry(forceCopyOnly: shift);
            return true;
        }

        if (ctrl && keyCode == Keys.P)
        {
            if (GetSelectedEntry() is { } selected)
            {
                _store.TogglePin(selected.Id);
            }
            return true;
        }

        if (keyCode == Keys.Delete && (ctrl || _searchBox.TextLength == 0))
        {
            if (GetSelectedEntry() is { } selected)
            {
                _store.Remove(selected.Id);
            }
            return true;
        }

        if (!ctrl && ((_searchBox.TextLength == 0 && !alt) || alt))
        {
            int digit = keyCode switch
            {
                >= Keys.D1 and <= Keys.D9 => keyCode - Keys.D1,
                >= Keys.NumPad1 and <= Keys.NumPad9 => keyCode - Keys.NumPad1,
                _ => -1
            };
            if (digit >= 0 && digit < _filtered.Count)
            {
                ActivateEntry(_filtered[digit], forceCopyOnly: shift);
                return true;
            }
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    public void TogglePopup()
    {
        if (Visible)
        {
            HidePopup();
            return;
        }

        if ((DateTime.UtcNow - LastHiddenUtc).TotalMilliseconds < 250)
        {
            return;
        }

        ShowPopup();
    }

    public void ShowPopup()
    {
        _clipboard.CaptureCurrentForegroundIfExternal();
        _searchBox.Clear();
        UpdatePauseStateVisuals();
        RefreshList(keepSelection: false);
        PositionNearTray();

        Show();
        Activate();
        _searchBox.Focus();
    }

    public void HidePopup()
    {
        if (!Visible) return;
        LastHiddenUtc = DateTime.UtcNow;
        Hide();
    }

    public void UpdatePauseStateVisuals()
    {
        if (_clipboard.IsPaused)
        {
            _pauseButton.Text = "▶";
            _pauseButton.ForeColor = AccentAmber;
            _toolTip.SetToolTip(_pauseButton, "Resume clipboard capture");
            _titleLabel.Text = "Last Copy (Paused)";
        }
        else
        {
            _pauseButton.Text = "⏸";
            _pauseButton.ForeColor = TextMuted;
            _toolTip.SetToolTip(_pauseButton, "Pause clipboard capture");
            _titleLabel.Text = "Last Copy";
        }
    }

    private void TogglePause()
    {
        _clipboard.IsPaused = !_clipboard.IsPaused;
        UpdatePauseStateVisuals();
    }

    private void RefreshList(bool keepSelection)
    {
        string? prevId = keepSelection ? GetSelectedEntry()?.Id : null;
        _filtered = _store.Search(_searchBox.Text).ToList();

        _listBox.BeginUpdate();
        _listBox.Items.Clear();
        foreach (ClipboardEntry entry in _filtered)
        {
            _listBox.Items.Add(entry);
        }
        _listBox.EndUpdate();

        int total = _store.Entries.Count;
        _countBadge.Text = total == 1 ? "1 item" : $"{total} items";
        _clearUnpinnedLink.Visible = _store.Entries.Any(e => !e.IsPinned);

        if (_filtered.Count == 0)
        {
            _listBox.Visible = false;
            _emptyLabel.Visible = true;
            _emptyLabel.Text = string.IsNullOrWhiteSpace(_searchBox.Text)
                ? "Nothing copied yet.\nPress Ctrl+C anywhere to capture text."
                : "No clips match your search.";
        }
        else
        {
            _emptyLabel.Visible = false;
            _listBox.Visible = true;
            int selectIdx = prevId is not null
                ? _filtered.FindIndex(e => e.Id == prevId)
                : 0;
            _listBox.SelectedIndex = Math.Clamp(selectIdx, 0, _filtered.Count - 1);
        }
    }

    private void PositionNearTray()
    {
        Screen screen = Screen.FromPoint(Cursor.Position);
        Rectangle work = screen.WorkingArea;
        int margin = (int)Math.Round(12 * (DeviceDpi / 96f));
        int x = work.Right - Width - margin;
        int y = work.Bottom - Height - margin;
        Location = new Point(Math.Max(work.Left + margin, x), Math.Max(work.Top + margin, y));
    }

    private void MoveSelection(int delta)
    {
        if (_filtered.Count == 0) return;
        int current = _listBox.SelectedIndex;
        int next = Math.Clamp(current + delta, 0, _filtered.Count - 1);
        _listBox.SelectedIndex = next;
    }

    private ClipboardEntry? GetSelectedEntry()
    {
        int idx = _listBox.SelectedIndex;
        return idx >= 0 && idx < _filtered.Count ? _filtered[idx] : null;
    }

    private void ActivateSelectedEntry(bool forceCopyOnly)
    {
        if (GetSelectedEntry() is { } entry)
        {
            ActivateEntry(entry, forceCopyOnly);
        }
    }

    private void ActivateEntry(ClipboardEntry entry, bool forceCopyOnly)
    {
        bool shouldPaste = !forceCopyOnly && _store.Settings.AutoPaste;
        HidePopup();
        _clipboard.ApplyEntry(entry, shouldPaste);
    }

    private void OnListMouseMove(object? sender, MouseEventArgs e)
    {
        int idx = _listBox.IndexFromPoint(e.Location);
        if (idx < 0 || idx >= _filtered.Count)
        {
            UpdateHover(-1, ActionButtonKind.None);
            return;
        }

        Rectangle bounds = _listBox.GetItemRectangle(idx);
        ActionButtonKind action = HitTestActionButton(bounds, e.Location);
        UpdateHover(idx, action);
    }

    private void UpdateHover(int idx, ActionButtonKind action)
    {
        if (_hoveredIndex == idx && _hoveredAction == action) return;
        _hoveredIndex = idx;
        _hoveredAction = action;
        _listBox.Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
        _listBox.Invalidate();
    }

    private void OnListMouseClick(object? sender, MouseEventArgs e)
    {
        int idx = _listBox.IndexFromPoint(e.Location);
        if (idx < 0 || idx >= _filtered.Count) return;

        ClipboardEntry entry = _filtered[idx];
        Rectangle bounds = _listBox.GetItemRectangle(idx);
        ActionButtonKind action = HitTestActionButton(bounds, e.Location);

        switch (action)
        {
            case ActionButtonKind.Pin:
                _store.TogglePin(entry.Id);
                return;
            case ActionButtonKind.Copy:
                ActivateEntry(entry, forceCopyOnly: true);
                return;
            case ActionButtonKind.Delete:
                _store.Remove(entry.Id);
                return;
            default:
                bool shift = (ModifierKeys & Keys.Shift) == Keys.Shift;
                ActivateEntry(entry, forceCopyOnly: shift);
                return;
        }
    }

    private void OnDrawHistoryItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _filtered.Count) return;

        ClipboardEntry entry = _filtered[e.Index];
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using var bgBrush = new SolidBrush(BgWindow);
        g.FillRectangle(bgBrush, e.Bounds);

        float scale = DeviceDpi / 96f;
        int padX = (int)Math.Round(4 * scale);
        int padY = (int)Math.Round(3 * scale);
        Rectangle card = new(
            e.Bounds.Left + padX,
            e.Bounds.Top + padY,
            e.Bounds.Width - padX * 2,
            e.Bounds.Height - padY * 2);

        bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        bool isHovered = e.Index == _hoveredIndex;
        Color cardFill = isSelected ? BgCardSelected : isHovered ? BgCardHover : BgCard;
        Color cardBorder = isSelected ? AccentCyan : entry.IsPinned ? Color.FromArgb(120, 92, 34) : BorderColor;

        using (var path = CreateRoundedRect(card, (int)Math.Round(8 * scale)))
        using (var cardBrush = new SolidBrush(cardFill))
        using (var borderPen = new Pen(cardBorder, 1f))
        {
            g.FillPath(cardBrush, path);
            g.DrawPath(borderPen, path);
        }

        // Badge on left: Pin or 1..9 shortcut
        int badgeSize = (int)Math.Round(22 * scale);
        Rectangle badgeRect = new(
            card.Left + (int)Math.Round(10 * scale),
            card.Top + (int)Math.Round(10 * scale),
            badgeSize,
            badgeSize);

        Color badgeFill = entry.IsPinned
            ? Color.FromArgb(62, 47, 20)
            : Color.FromArgb(26, 44, 72);
        Color badgeTextCol = entry.IsPinned ? AccentAmber : AccentCyan;
        string badgeText = entry.IsPinned ? "★" : e.Index < 9 ? (e.Index + 1).ToString() : "•";

        using (var badgePath = CreateRoundedRect(badgeRect, (int)Math.Round(6 * scale)))
        using (var badgeBrush = new SolidBrush(badgeFill))
        {
            g.FillPath(badgeBrush, badgePath);
        }

        using var badgeFont = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold);
        TextRenderer.DrawText(
            g,
            badgeText,
            badgeFont,
            badgeRect,
            badgeTextCol,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Action buttons width reserved on hover/selection
        bool showActions = isHovered || isSelected;
        int actionsReserved = showActions ? (int)Math.Round(84 * scale) : (int)Math.Round(10 * scale);

        int textLeft = badgeRect.Right + (int)Math.Round(10 * scale);
        int textWidth = Math.Max(40, card.Right - actionsReserved - textLeft);

        Rectangle previewRect = new(
            textLeft,
            card.Top + (int)Math.Round(7 * scale),
            textWidth,
            (int)Math.Round(34 * scale));

        string preview = entry.GetMultiLinePreview(maxLines: 2, maxChars: 130);
        using var previewFont = new Font("Segoe UI", 9f);
        TextRenderer.DrawText(
            g,
            preview,
            previewFont,
            previewRect,
            TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        Rectangle metaRect = new(
            textLeft,
            card.Bottom - (int)Math.Round(19 * scale),
            textWidth,
            (int)Math.Round(15 * scale));

        string meta = entry.IsPinned
            ? $"Pinned · {entry.GetRelativeTime()} · {entry.GetStatsLabel()}"
            : $"{entry.GetRelativeTime()} · {entry.GetStatsLabel()}";
        using var metaFont = new Font("Segoe UI", 7.75f);
        TextRenderer.DrawText(
            g,
            meta,
            metaFont,
            metaRect,
            entry.IsPinned ? AccentAmber : TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (showActions)
        {
            var (pinRect, copyRect, delRect) = GetActionButtonRects(e.Bounds);
            DrawMiniButton(g, pinRect, "★", entry.IsPinned ? AccentAmber : TextMuted, isHovered && _hoveredAction == ActionButtonKind.Pin);
            DrawMiniButton(g, copyRect, "⧉", TextMuted, isHovered && _hoveredAction == ActionButtonKind.Copy);
            DrawMiniButton(g, delRect, "✕", DangerRed, isHovered && _hoveredAction == ActionButtonKind.Delete);
        }
    }

    private void DrawMiniButton(Graphics g, Rectangle rect, string glyph, Color fg, bool hovered)
    {
        if (hovered)
        {
            using var path = CreateRoundedRect(rect, 5);
            using var fill = new SolidBrush(Color.FromArgb(48, 66, 102));
            g.FillPath(fill, path);
        }

        using var font = new Font("Segoe UI Symbol", 9f);
        TextRenderer.DrawText(
            g,
            glyph,
            font,
            rect,
            hovered ? TextPrimary : fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    private (Rectangle Pin, Rectangle Copy, Rectangle Delete) GetActionButtonRects(Rectangle itemBounds)
    {
        float scale = DeviceDpi / 96f;
        int btnSize = (int)Math.Round(22 * scale);
        int gap = (int)Math.Round(3 * scale);
        int right = itemBounds.Right - (int)Math.Round(12 * scale);
        int y = itemBounds.Top + (itemBounds.Height - btnSize) / 2;

        Rectangle del = new(right - btnSize, y, btnSize, btnSize);
        Rectangle copy = new(del.Left - gap - btnSize, y, btnSize, btnSize);
        Rectangle pin = new(copy.Left - gap - btnSize, y, btnSize, btnSize);
        return (pin, copy, del);
    }

    private ActionButtonKind HitTestActionButton(Rectangle itemBounds, Point location)
    {
        var (pin, copy, del) = GetActionButtonRects(itemBounds);
        if (pin.Contains(location)) return ActionButtonKind.Pin;
        if (copy.Contains(location)) return ActionButtonKind.Copy;
        if (del.Contains(location)) return ActionButtonKind.Delete;
        return ActionButtonKind.None;
    }

    private Button CreateHeaderButton(string text, string tooltip)
    {
        var btn = new Button
        {
            Text = text,
            Width = 30,
            Height = 28,
            FlatStyle = FlatStyle.Flat,
            ForeColor = TextMuted,
            BackColor = BgHeader,
            Font = new Font("Segoe UI Symbol", 9.5f),
            Cursor = Cursors.Hand,
            TabStop = false,
            Margin = new Padding(2, 0, 0, 0)
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = BgCardHover;
        _toolTip.SetToolTip(btn, tooltip);
        return btn;
    }

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        int d = Math.Max(2, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _headerLogoBitmap?.Dispose();
            _toolTip.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class HistoryListBox : ListBox
    {
        public HistoryListBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
    }
}
