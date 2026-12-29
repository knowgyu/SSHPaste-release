namespace SSHPaste;

internal sealed class Startup(string folder,string exe)
{
    readonly string path = Path.Combine(folder,"SSHPaste.lnk");
    const string Marker = "SSHPaste 자동 시작";

    public bool Enabled
    {
        get => File.Exists(path);
        set
        {
            if (!value && !Enabled) return;
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic link = shell.CreateShortcut(path);
            if (Enabled && link.Description != Marker) return;
            if (!value) { File.Delete(path); return; }
            link.TargetPath = exe;
            link.Description = Marker;
            link.Save();
        }
    }
}

internal static class Installation
{
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SSHPaste");
    public static Startup Login => new(Environment.GetFolderPath(Environment.SpecialFolder.Startup),Environment.ProcessPath!);
    static string SshConfig => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh","config");
    public static Config Hook => new(SshConfig,Environment.ProcessPath!);
    public static Ssh Ssh() => new(null,SshConfig,Path.Combine(Folder,"ssh_config"));

    public static async Task Remove()
    {
        Hook.Change(false);
        Login.Enabled = false;
        using var ssh = Ssh();
        var remote = new Remote(Folder,ssh,TimeProvider.System);
        foreach (var entry in remote.Load().Values)
        {
            try { await remote.Undo(entry); }
            catch (Exception e) when (e is RemoteFailure or IOException or FormatException) { }
        }
        foreach (string file in new[]{"servers.json","hook","settings.json","ssh_config"})
            File.Delete(Path.Combine(Folder,file));
    }
}
