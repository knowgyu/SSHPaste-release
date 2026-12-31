namespace SSHPaste;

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
