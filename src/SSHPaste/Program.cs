namespace SSHPaste;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length != 0 && args is not ["uninstall"])
        {
            Pipe.Send(args);
            Environment.ExitCode = 1;
            return;
        }
        Run(args.Length == 1);
    }

    static void Run(bool remove)
    {
        using var mutex = new Mutex(true, "Local\\SSHPaste-" + Environment.UserName, out bool first);
        if (!first)
        {
            if (remove) Pipe.Send(["uninstall"]);
            return;
        }
        if (remove) { Installation.Remove().GetAwaiter().GetResult(); return; }
        ApplicationConfiguration.Initialize();
        using var tray = new Tray();
        Application.Run(tray);
    }
}
