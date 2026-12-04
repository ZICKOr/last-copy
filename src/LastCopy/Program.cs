using LastCopy.Services;

namespace LastCopy;

internal static class Program
{
    private const string MutexName = @"Local\LastCopyApp_SingleInstance";
    private const string ShowSignalName = @"Local\LastCopyApp_ShowPopup";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Any(a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase)))
        {
            return SelfTest.Run();
        }

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        using var showSignal = new EventWaitHandle(
            initialState: false,
            EventResetMode.AutoReset,
            ShowSignalName,
            out _);

        if (!createdNew)
        {
            showSignal.Set();
            return 0;
        }

        ApplicationConfiguration.Initialize();
        using var context = new TrayAppContext(showSignal);
        Application.Run(context);
        return 0;
    }
}
