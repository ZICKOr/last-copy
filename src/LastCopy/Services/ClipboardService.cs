using System.Diagnostics;
using LastCopy.Models;
using LastCopy.Native;

namespace LastCopy.Services;

public sealed class ClipboardService : IDisposable
{
    private static readonly HashSet<string> IgnoredWindowClasses = new(StringComparer.Ordinal)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "TopLevelOverflowWindow",
        "Windows.UI.Core.CoreWindow",
        "Progman",
        "WorkerW"
    };

    private readonly HistoryStore _store;
    private readonly ClipboardListenerWindow _listenerWindow;
    private readonly System.Windows.Forms.Timer _debounceTimer;
    private readonly System.Windows.Forms.Timer _pasteTimer;
    private readonly NativeMethods.WinEventDelegate _winEventDelegate;
    private readonly IntPtr _winEventHook;
    private readonly uint _currentPid;

    private IntPtr _lastExternalForegroundHwnd;
    private string? _suppressedText;
    private DateTime _suppressedUntilUtc = DateTime.MinValue;
    private bool _disposed;

    public bool IsPaused { get; set; }

    public ClipboardService(HistoryStore store)
    {
        _store = store;
        _currentPid = (uint)Environment.ProcessId;

        _debounceTimer = new System.Windows.Forms.Timer { Interval = 45 };
        _debounceTimer.Tick += OnDebounceTick;

        _pasteTimer = new System.Windows.Forms.Timer { Interval = 90 };
        _pasteTimer.Tick += OnPasteTimerTick;

        _listenerWindow = new ClipboardListenerWindow(OnClipboardChanged);
        _winEventDelegate = OnForegroundChanged;
        _winEventHook = NativeMethods.SetWinEventHook(
            NativeMethods.EventSystemForeground,
            NativeMethods.EventSystemForeground,
            IntPtr.Zero,
            _winEventDelegate,
            0,
            0,
            NativeMethods.WinEventOutOfContext);

        CaptureCurrentForegroundIfExternal();
    }

    public void CaptureCurrentForegroundIfExternal()
    {
        IntPtr hwnd = NativeMethods.GetForegroundWindow();
        if (IsEligibleExternalWindow(hwnd))
        {
            _lastExternalForegroundHwnd = hwnd;
        }
    }

    public void ApplyEntry(ClipboardEntry entry, bool paste)
    {
        _suppressedText = entry.Text;
        _suppressedUntilUtc = DateTime.UtcNow.AddMilliseconds(800);

        if (!TrySetClipboardText(entry.Text))
        {
            return;
        }

        _store.AddOrPromote(entry.Text);

        if (!paste) return;

        RestoreLastExternalWindow();
        _pasteTimer.Stop();
        _pasteTimer.Start();
    }

    private void OnClipboardChanged()
    {
        if (_disposed || IsPaused) return;
        _debounceTimer.Stop();
        _debounceTimer.Start();
    }

    private void OnDebounceTick(object? sender, EventArgs e)
    {
        _debounceTimer.Stop();
        if (_disposed || IsPaused) return;

        string? text = TryReadClipboardText();
        if (string.IsNullOrWhiteSpace(text)) return;

        if (_suppressedText is not null &&
            DateTime.UtcNow <= _suppressedUntilUtc &&
            string.Equals(text, _suppressedText, StringComparison.Ordinal))
        {
            return;
        }

        _store.AddOrPromote(text);
    }

    private void OnPasteTimerTick(object? sender, EventArgs e)
    {
        _pasteTimer.Stop();
        if (_disposed) return;

        try
        {
            NativeMethods.SendCtrlV();
        }
        catch
        {
            // Clipboard still holds the selected text even if SendInput fails.
        }
    }

    private void OnForegroundChanged(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (IsEligibleExternalWindow(hwnd))
        {
            _lastExternalForegroundHwnd = hwnd;
        }
    }

    private bool IsEligibleExternalWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd) || !NativeMethods.IsWindowVisible(hwnd))
        {
            return false;
        }

        _ = NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0 || pid == _currentPid)
        {
            return false;
        }

        string className = NativeMethods.GetWindowClassName(hwnd);
        return !IgnoredWindowClasses.Contains(className);
    }

    private void RestoreLastExternalWindow()
    {
        IntPtr target = _lastExternalForegroundHwnd;
        if (target == IntPtr.Zero || !NativeMethods.IsWindow(target)) return;

        if (NativeMethods.IsIconic(target))
        {
            NativeMethods.ShowWindow(target, NativeMethods.SwRestore);
        }
        NativeMethods.SetForegroundWindow(target);
    }

    private static string? TryReadClipboardText()
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                if (!Clipboard.ContainsText()) return null;
                return Clipboard.GetText();
            }
            catch
            {
                Thread.Sleep(25);
            }
        }
        return null;
    }

    private static bool TrySetClipboardText(string text)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Clipboard.SetText(text);
                return true;
            }
            catch
            {
                Thread.Sleep(30);
            }
        }
        return false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _debounceTimer.Stop();
        _debounceTimer.Dispose();
        _pasteTimer.Stop();
        _pasteTimer.Dispose();

        if (_winEventHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_winEventHook);
        }

        _listenerWindow.Dispose();
    }

    private sealed class ClipboardListenerWindow : NativeWindow, IDisposable
    {
        private readonly Action _onClipboardUpdate;
        private bool _listening;

        public ClipboardListenerWindow(Action onClipboardUpdate)
        {
            _onClipboardUpdate = onClipboardUpdate;
            CreateHandle(new CreateParams
            {
                Caption = "LastCopyClipboardListener",
                Parent = NativeMethods.HwndMessage
            });
            _listening = NativeMethods.AddClipboardFormatListener(Handle);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WmClipboardUpdate)
            {
                _onClipboardUpdate();
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero)
            {
                if (_listening)
                {
                    NativeMethods.RemoveClipboardFormatListener(Handle);
                    _listening = false;
                }
                DestroyHandle();
            }
        }
    }
}
