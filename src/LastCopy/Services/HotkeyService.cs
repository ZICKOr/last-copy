using LastCopy.Native;

namespace LastCopy.Services;

public sealed class HotkeyService : IDisposable
{
    private const int HotkeyId = 0x4C43; // "LC"
    private readonly HotkeyWindow _window;
    private bool _registered;
    private bool _disposed;

    public event EventHandler? HotkeyPressed;
    public string? RegistrationError { get; private set; }
    public string ActivePreset { get; private set; } = "Disabled";

    public HotkeyService()
    {
        _window = new HotkeyWindow(() => HotkeyPressed?.Invoke(this, EventArgs.Empty));
    }

    public bool ApplyPreset(string preset)
    {
        Unregister();
        ActivePreset = preset;
        RegistrationError = null;

        if (string.Equals(preset, "Disabled", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        uint modifiers = preset switch
        {
            "Ctrl+Shift+V" => NativeMethods.ModControl | NativeMethods.ModShift | NativeMethods.ModNoRepeat,
            "Ctrl+Alt+V" => NativeMethods.ModControl | NativeMethods.ModAlt | NativeMethods.ModNoRepeat,
            "Alt+Shift+V" => NativeMethods.ModAlt | NativeMethods.ModShift | NativeMethods.ModNoRepeat,
            _ => NativeMethods.ModControl | NativeMethods.ModShift | NativeMethods.ModNoRepeat
        };

        _registered = NativeMethods.RegisterHotKey(_window.Handle, HotkeyId, modifiers, (uint)Keys.V);
        if (!_registered)
        {
            RegistrationError = $"Could not register {preset} (already used by another app).";
        }
        return _registered;
    }

    private void Unregister()
    {
        if (_registered && _window.Handle != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(_window.Handle, HotkeyId);
            _registered = false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Unregister();
        _window.Dispose();
    }

    private sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private readonly Action _onHotkey;

        public HotkeyWindow(Action onHotkey)
        {
            _onHotkey = onHotkey;
            CreateHandle(new CreateParams
            {
                Caption = "LastCopyHotkeyListener",
                Parent = NativeMethods.HwndMessage
            });
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WmHotKey && m.WParam.ToInt32() == HotkeyId)
            {
                _onHotkey();
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero)
            {
                DestroyHandle();
            }
        }
    }
}
