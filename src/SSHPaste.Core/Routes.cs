using System.Text.Json.Nodes;

namespace SSHPaste.Core;

public sealed record Route(string Host, string User, int Port)
{
    public string Key => $"{User}@{Host}:{Port}";

    public static Route? Create(string host, string user, string port)
    {
        static bool Safe(string s) => s.Length is > 0 and <= 255 && s[0] != '-' &&
            s.All(c => char.IsLetterOrDigit(c) || "._-:".Contains(c));
        return Safe(host) && Safe(user) && ushort.TryParse(port,out var number) && number > 0
            ? new(host,user,number) : null;
    }

    public static int Delay(int failures) => failures >= 5 ? 30 : 1 << failures;
}

public enum Edit { Add, Keep, Conflict, Remove }

public static class Bindings
{
    public static Edit Plan(string? json, bool remove)
    {
        if (json == null) return remove ? Edit.Keep : Edit.Add;
        try
        {
            var root = JsonNode.Parse(json)!.AsObject();
            var groups = root.ContainsKey("bindings") ? root["bindings"]!.AsArray() : new JsonArray();
            bool existing = false;
            foreach (var group in groups)
            {
                var map = group!["bindings"]!.AsObject();
                foreach (var (key,value) in map)
                {
                    if (!key.Equals("alt+v", StringComparison.OrdinalIgnoreCase)) continue;
                    if (existing || key != "alt+v" || (string?)group["context"] != "Chat" ||
                        (string?)value != "chat:imagePaste") return Edit.Conflict;
                    existing = true;
                }
            }
            if (remove) return existing ? Edit.Remove : Edit.Keep;
            return existing ? Edit.Keep : Edit.Add;
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException
            or NullReferenceException or ArgumentException) { return Edit.Conflict; }
    }
}
