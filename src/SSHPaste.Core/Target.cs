namespace SSHPaste.Core;

// 사용자가 친 ssh 명령에서 읽은 접속 대상. 명령에 없던 값은 null이고 ssh 설정에서 정해진다.
// Command: 터미널(-t) 없이 명령만 돌린다. git, scp, rsync가 이렇게 접속한다.
public sealed record Target(string Host, string? User, string? Port, string? Config, bool Command = false)
{
    const string WithValue = "bceilmopBDEFIJLOPQRSwW";

    public static Target? Parse(string[] args)
    {
        string? host = null, user = null, port = null, config = null;
        bool options = true, command = false, tty = false;
        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (options && arg == "--") { options = false; continue; }
            if (!options || arg.Length < 2 || arg[0] != '-')
            {
                if (host != null) { command = true; break; } // 여기부터는 서버에서 돌릴 명령이다.
                host = arg;
                if (arg.StartsWith("ssh://",StringComparison.OrdinalIgnoreCase))
                {
                    host = arg[6..].TrimEnd('/');
                    int colon = host.LastIndexOf(':');
                    if (colon > host.LastIndexOf(']') && colon > host.LastIndexOf('@'))
                    {
                        port ??= host[(colon+1)..];
                        host = host[..colon];
                    }
                }
                int at = host.LastIndexOf('@');
                if (at >= 0) (user,host) = (user ?? host[..at],host[(at+1)..]);
                if (host is ['[',..,']']) host = host[1..^1];
                continue;
            }
            for (int j = 1; j < arg.Length; j++)
            {
                if (arg[j] is 'G' or 'V' or 'Q' or 'O') return null; // 접속하지 않는 호출
                if (arg[j] is 'N' or 'W' or 's') return null; // 포트만 여는 접속, 중간 서버, sftp
                if (arg[j] == 't') tty = true;
                if (!WithValue.Contains(arg[j])) continue;
                var value = j+1 < arg.Length ? arg[(j+1)..] : ++i < args.Length ? args[i] : null;
                if (value == null) return null;
                // ssh처럼 먼저 나온 값을 쓴다.
                switch (arg[j])
                {
                    case 'l': user ??= value; break;
                    case 'p': port ??= value; break;
                    case 'F': config ??= value; break;
                    case 'o':
                        var pair = value.Trim().Split(['=',' ','\t'],2);
                        if (pair.Length < 2) break;
                        var set = pair[1].Trim(' ','\t','=');
                        if (pair[0].Equals("User",StringComparison.OrdinalIgnoreCase)) user ??= set;
                        if (pair[0].Equals("Port",StringComparison.OrdinalIgnoreCase)) port ??= set;
                        if (pair[0].Equals("RequestTTY",StringComparison.OrdinalIgnoreCase)) tty |= Terminal(set);
                        break;
                }
                break;
            }
        }
        return string.IsNullOrEmpty(host) ? null : new(host,user,port,config,command && !tty);
    }

    public static bool Terminal(string requestTty) => requestTty.ToLowerInvariant() is "yes" or "true" or "force";
}
