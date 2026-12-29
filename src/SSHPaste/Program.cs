using Microsoft.Win32;
using System.Net.NetworkInformation;
using SSHPaste.Core;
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

internal sealed class Tray : ApplicationContext
{
    readonly ContextMenuStrip menu = new();
    readonly NotifyIcon icon = new() { Icon = SystemIcons.Application, Text = "SSHPaste" };

    readonly string folder = Installation.Folder;
    readonly ToolStripMenuItem pause = new("일시 정지") { CheckOnClick = true };
    readonly ToolStripMenuItem alerts = new("알림 켜기") { CheckOnClick = true };
    readonly Control ui = new();

    LocalServer Serve(string host) => new(f => ui.InvokeAsync(f), () => pause.Checked,
        Desktop.Terminal, Desktop.Png, size => ui.BeginInvoke(() =>
        {
            if (size > 0) Desktop.Log(folder, host, size);
            if (alerts.Checked) icon.ShowBalloonTip(2000, "SSHPaste",
                size == LocalServer.NotTerminal ? "터미널 창이 맨 앞에 없어서 이미지를 보내지 않음" :
                size == LocalServer.NoImage ? "클립보드에 보낼 이미지가 없음" :
                $"{host}에 이미지 보냄 ({(size + 1023) / 1024} KB)", ToolTipIcon.Info);
        }));

    readonly Ssh ssh = Installation.Ssh();
    readonly Tunnels tunnels;
    readonly Remote remote;
    readonly Dictionary<string,ToolStripItem> states = [];

    void Status(Route route, string text)
    {
        if (!states.TryGetValue(route.Key,out var item))
        {
            item = new ToolStripMenuItem { Enabled = false };
            states.Add(route.Key,item);
            menu.Items.Insert(0,item);
        }
        item.Text = $"{route.Key}  {text}";
    }

    void Warn(Route route, int code)
    {
        string reason = code switch
        {
            20 => "기존 xclip을 덮어쓰지 않았습니다.",
            23 => "Alt+V 설정을 변경하지 않았습니다.",
            _ => "통로를 열 수 없습니다."
        };
        icon.ShowBalloonTip(2000,"SSHPaste",route.Host + " " + reason,ToolTipIcon.Warning);
    }

    void Reconnect(Route route) => icon.ShowBalloonTip(5000,"SSHPaste",
        $"{route.Host} 준비 끝. 서버에서 나갔다가 다시 접속하면 Alt+V를 쓸 수 있습니다.",ToolTipIcon.Info);

    void Power(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) ui.BeginInvoke(tunnels.Resume);
    }

    void Wake(object? sender, EventArgs e) => ui.BeginInvoke(tunnels.Wake);

    readonly CancellationTokenSource stop = new();
    async void Remove()
    {
        if (stop.IsCancellationRequested) return;
        stop.Cancel();
        pause.Checked = true;
        menu.Enabled = false;
        tunnels.Dispose();
        try { await Installation.Remove(); }
        finally { ExitThread(); }
    }

    public Tray()
    {
        ui.CreateControl();
        Directory.CreateDirectory(folder);
        remote = new Remote(folder,ssh,TimeProvider.System);
        tunnels = new Tunnels(ssh,remote,Serve,Status,Warn,TimeProvider.System,Reconnect);
        string choice = Path.Combine(folder,"hook");
        var startup = Installation.Login;
        bool first = !File.Exists(choice);
        if (first)
        {
            bool agree = MessageBox.Show("SSH 설정에 접속 알림 훅을 추가할까요?", "SSHPaste",
                MessageBoxButtons.YesNo) == DialogResult.Yes;
            File.WriteAllText(choice,agree ? "yes" : "no");
        }
        bool hooked = true;
        try { if (File.ReadAllText(choice) == "yes") Installation.Hook.Change(true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { hooked = false; }
        if (first || startup.Enabled) startup.Enabled = true;
        var login = new ToolStripMenuItem("자동 시작") { Checked = startup.Enabled, CheckOnClick = true };
        login.CheckedChanged += (_,_) => startup.Enabled = login.Checked;
        _ = Pipe.Listen(tunnels.Open,stop.Token,Remove);
        SystemEvents.PowerModeChanged += Power;
        NetworkChange.NetworkAddressChanged += Wake;
        var settings = Path.Combine(folder, "settings.json");
        alerts.Checked = !File.Exists(settings) || File.ReadAllText(settings) != "false";
        alerts.CheckedChanged += (_, _) => File.WriteAllText(settings, alerts.Checked ? "true" : "false");
        pause.CheckedChanged += (_, _) => pause.Text = pause.Checked ? "재개" : "일시 정지";
        menu.Items.Add(pause);
        menu.Items.Add(alerts);
        menu.Items.Add(login);
        menu.Items.Add("SSHPaste 제거", null, (_, _) => Remove());
        menu.Items.Add("끝내기", null, (_, _) => ExitThread());
        icon.ContextMenuStrip = menu;
        icon.Visible = true;
        if (!hooked) icon.ShowBalloonTip(2000,"SSHPaste","SSH 설정을 바꾸지 못했습니다.",ToolTipIcon.Warning);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.PowerModeChanged -= Power;
            NetworkChange.NetworkAddressChanged -= Wake;
            stop.Cancel();
            tunnels.Dispose();
            ui.Dispose();
            icon.Dispose();
            menu.Dispose();
        }
        base.Dispose(disposing);
    }
}
