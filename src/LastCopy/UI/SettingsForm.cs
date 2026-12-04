using System.Diagnostics;
using LastCopy.Models;
using LastCopy.Native;
using LastCopy.Services;

namespace LastCopy.UI;

internal sealed class SettingsForm : Form
{
    private static readonly Color BgWindow = Color.FromArgb(15, 23, 42);
    private static readonly Color BgPanel = Color.FromArgb(22, 32, 53);
    private static readonly Color BgInput = Color.FromArgb(30, 41, 59);
    private static readonly Color AccentCyan = Color.FromArgb(56, 189, 248);
    private static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
    private static readonly Color TextMuted = Color.FromArgb(148, 163, 184);

    private readonly HistoryStore _store;
    private readonly HotkeyService _hotkeyService;
    private readonly NumericUpDown _maxItemsInput;
    private readonly ComboBox _hotkeyCombo;
    private readonly CheckBox _autoPasteCheck;
    private readonly CheckBox _startupCheck;
    private readonly Label _hotkeyStatusLabel;
    private readonly Bitmap _bannerBitmap;

    public SettingsForm(HistoryStore store, HotkeyService hotkeyService)
    {
        _store = store;
        _hotkeyService = hotkeyService;

        Text = "Last Copy — Settings & About";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgWindow;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f);
        ClientSize = new Size(460, 440);
        Icon = AssetLoader.GetAppIcon();

        _bannerBitmap = AssetLoader.GetLogoBannerBitmap();
        var bannerBox = new PictureBox
        {
            Image = _bannerBitmap,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = BgWindow,
            Location = new Point(16, 12),
            Size = new Size(428, 124)
        };

        var subtitleLabel = new Label
        {
            Text = "v1.0.0  ·  Lightweight Windows clipboard history in your system tray",
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.5f),
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(16, 140),
            Size = new Size(428, 22)
        };

        var card = new Panel
        {
            BackColor = BgPanel,
            Location = new Point(16, 172),
            Size = new Size(428, 206),
            Padding = new Padding(16)
        };

        var lblLimit = new Label
        {
            Text = "Unpinned history limit (5–50):",
            ForeColor = TextPrimary,
            AutoSize = true,
            Location = new Point(18, 20)
        };

        _maxItemsInput = new NumericUpDown
        {
            Minimum = AppSettings.MinHistoryLimit,
            Maximum = AppSettings.MaxHistoryLimit,
            Value = Math.Clamp(_store.Settings.MaxItems, AppSettings.MinHistoryLimit, AppSettings.MaxHistoryLimit),
            BackColor = BgInput,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(280, 17),
            Width = 128
        };

        var lblHotkey = new Label
        {
            Text = "Global popup shortcut:",
            ForeColor = TextPrimary,
            AutoSize = true,
            Location = new Point(18, 60)
        };

        _hotkeyCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = BgInput,
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(244, 57),
            Width = 164
        };
        _hotkeyCombo.Items.AddRange(AppSettings.HotkeyPresets);
        _hotkeyCombo.SelectedItem = AppSettings.HotkeyPresets.Contains(_store.Settings.HotkeyPreset)
            ? _store.Settings.HotkeyPreset
            : "Ctrl+Shift+V";

        _hotkeyStatusLabel = new Label
        {
            Text = _hotkeyService.RegistrationError ?? string.Empty,
            ForeColor = Color.FromArgb(251, 191, 36),
            Font = new Font("Segoe UI", 8f),
            Location = new Point(18, 88),
            Size = new Size(392, 18)
        };

        _autoPasteCheck = new CheckBox
        {
            Text = "Automatically paste (Ctrl+V) when selecting an item",
            Checked = _store.Settings.AutoPaste,
            ForeColor = TextPrimary,
            AutoSize = true,
            Location = new Point(18, 118)
        };

        _startupCheck = new CheckBox
        {
            Text = "Start Last Copy automatically with Windows",
            Checked = StartupService.IsEnabled() || _store.Settings.StartWithWindows,
            ForeColor = TextPrimary,
            AutoSize = true,
            Location = new Point(18, 150)
        };

        card.Controls.Add(lblLimit);
        card.Controls.Add(_maxItemsInput);
        card.Controls.Add(lblHotkey);
        card.Controls.Add(_hotkeyCombo);
        card.Controls.Add(_hotkeyStatusLabel);
        card.Controls.Add(_autoPasteCheck);
        card.Controls.Add(_startupCheck);

        var openFolderBtn = new Button
        {
            Text = "Open Data Folder",
            FlatStyle = FlatStyle.Flat,
            BackColor = BgPanel,
            ForeColor = TextPrimary,
            Location = new Point(16, 392),
            Size = new Size(140, 34),
            Cursor = Cursors.Hand
        };
        openFolderBtn.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
        openFolderBtn.Click += (_, _) => OpenDataFolder();

        var saveBtn = new Button
        {
            Text = "Save",
            FlatStyle = FlatStyle.Flat,
            BackColor = AccentCyan,
            ForeColor = BgWindow,
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
            Location = new Point(272, 392),
            Size = new Size(82, 34),
            Cursor = Cursors.Hand
        };
        saveBtn.FlatAppearance.BorderSize = 0;
        saveBtn.Click += OnSaveClicked;

        var cancelBtn = new Button
        {
            Text = "Cancel",
            FlatStyle = FlatStyle.Flat,
            BackColor = BgPanel,
            ForeColor = TextMuted,
            Location = new Point(362, 392),
            Size = new Size(82, 34),
            DialogResult = DialogResult.Cancel,
            Cursor = Cursors.Hand
        };
        cancelBtn.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);

        AcceptButton = saveBtn;
        CancelButton = cancelBtn;

        Controls.Add(bannerBox);
        Controls.Add(subtitleLabel);
        Controls.Add(card);
        Controls.Add(openFolderBtn);
        Controls.Add(saveBtn);
        Controls.Add(cancelBtn);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.ApplyDarkWindowAttributes(Handle, roundedCorners: false);
    }

    private void OnSaveClicked(object? sender, EventArgs e)
    {
        string preset = _hotkeyCombo.SelectedItem as string ?? "Ctrl+Shift+V";
        bool startWithWindows = _startupCheck.Checked;
        _ = StartupService.SetEnabled(startWithWindows);

        var updated = new AppSettings
        {
            MaxItems = (int)_maxItemsInput.Value,
            HotkeyPreset = preset,
            AutoPaste = _autoPasteCheck.Checked,
            StartWithWindows = StartupService.IsEnabled()
        };

        _store.UpdateSettings(updated);
        _hotkeyService.ApplyPreset(updated.HotkeyPreset);

        DialogResult = DialogResult.OK;
        Close();
    }

    private void OpenDataFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _store.DataDirectory,
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore shell launch errors.
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _bannerBitmap.Dispose();
        }
        base.Dispose(disposing);
    }
}
