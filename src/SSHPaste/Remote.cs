using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SSHPaste.Core;

namespace SSHPaste;

internal sealed record Entry(Route Route, string Home, string Ip, DateTimeOffset Prepared, string? Shim = null)
{
    // Shim: 서버에 넣은 xclip의 해시. 앱에 든 것과 다르면 새것으로 바꾼다.


    // ~/.local/bin을 방금 만들었다. 이미 열려 있던 셸의 PATH에는 없어서 다시 접속해야 한다.
    [System.Text.Json.Serialization.JsonIgnore] public bool Fresh { get; init; }
}

internal sealed class Remote(string folder, Ssh ssh, TimeProvider clock)
{
    readonly string file = Path.Combine(folder,"servers.json");
    readonly object sync = new();

    static string Script(string name)
    {
        using var stream = typeof(Remote).Assembly.GetManifestResourceStream($"SSHPaste.Remote.{name}.sh")!;
        return new StreamReader(stream).ReadToEnd() + "\n";
    }

    public Dictionary<string,Entry> Load()
    {
        lock (sync)
        {
            try { return File.Exists(file) ? JsonSerializer.Deserialize<Dictionary<string,Entry>>(File.ReadAllText(file)) ?? [] : []; }
            catch (JsonException) { return []; } // 깨진 파일은 다시 접속할 때 새로 채워진다.
        }
    }

    public async Task Undo(Entry entry)
    {
        if (!System.Net.IPAddress.TryParse(entry.Ip,out _) ||
            Route.Create(entry.Route.Host,entry.Route.User,entry.Route.Port.ToString()) != entry.Route) return;
        string common = Script("common");
        string snapshot = await ssh.Run(entry.Route,common+"snapshot",default);
        var edit = Bindings.Plan(snapshot == "-" ? null : Encoding.UTF8.GetString(Convert.FromBase64String(snapshot)),true);
        await ssh.Run(entry.Route, common + $"address='{entry.Ip}'\nedit={edit}\nexpected='{snapshot}'\n" +
            Script("undo"),default);
    }

    public async Task<Entry> Prepare(Route route, string token, CancellationToken ct)
    {
        var known = Load().GetValueOrDefault(route.Key);
        try { return await Prepare(route,token,known,ct); }
        // 준비했던 서버에서 xclip이 사라졌으면(홈 초기화, 다른 PC에서 제거) 다시 준비한다.
        catch (RemoteFailure e) when (known != null && e.Code == RemoteFailure.Unprepared)
        {
            return await Prepare(route,token,null,ct);
        }
    }

    async Task<Entry> Prepare(Route route, string token, Entry? known, CancellationToken ct)
    {
        var common = Script("common");
        var xclip = Script("xclip");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(xclip)));
        var shim = Script("shim").Replace("@SHIM@",xclip.Replace("@OWNER@",Environment.UserName.ReplaceLineEndings(" ")));
        var script = common;
        if (known != null)
        {
            script += $"[ -e \"$shim\" ] || exit {RemoteFailure.Unprepared}\n";
            if (known.Shim != hash) script += shim;
        }
        else
        {
            var snapshot = await ssh.Run(route, common + "if [ -e \"$shim\" ]; then owned || exit 20; fi\nsnapshot", ct);
            var edit = Bindings.Plan(snapshot == "-" ? null : Encoding.UTF8.GetString(Convert.FromBase64String(snapshot)),false);
            if (edit == Edit.Conflict) throw new RemoteFailure(23);
            script += $"edit={edit}\nexpected='{snapshot}'\n" + Script("prepare") + shim + Script("bind");
        }
        var result = await ssh.Run(route,script + $"token={token}\n" + Script("refresh"),ct);
        var lines = result.Split('\n');
        if (lines.Length is not (2 or 3) || !Regex.IsMatch(lines[0],@"^/[\w./-]+$") ||
            !System.Net.IPAddress.TryParse(lines[1],out _)) throw new InvalidDataException();
        var entry = new Entry(route, lines[0], lines[1], known?.Prepared ?? clock.GetUtcNow(),hash) { Fresh = lines.Length == 3 };
        lock (sync)
        {
            var all = Load();
            all[route.Key] = entry;
            File.WriteAllText(file+".new",JsonSerializer.Serialize(all));
            File.Move(file+".new",file,true);
        }
        return entry;
    }
}
