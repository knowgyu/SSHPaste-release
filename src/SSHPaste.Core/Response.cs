namespace SSHPaste.Core;

public static class Response
{
    public static int Status(bool token, bool paused, bool terminal, bool png) =>
        !token ? 403 : paused || !terminal || !png ? 204 : 200;
}
