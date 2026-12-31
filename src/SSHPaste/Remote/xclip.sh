#!/bin/sh
# SSHPaste가 넣은 파일, 설치한 사람: @OWNER@
# Claude Code가 요청한 그림만 이 접속의 PC에서 가져온다.
route=
if [ "$#" = 5 ] && [ "$1" = -selection ] && [ "$2" = clipboard ]; then
    case "$3 $4 $5" in
        '-t TARGETS -o'|'-o -t TARGETS') route=targets ;;
        '-t image/png -o'|'-o -t image/png') route=image ;;
    esac
fi
if [ -z "$route" ]; then
    IFS=:
    set -f
    for dir in $PATH; do
        other=$dir/xclip
        if [ -f "$other" ] && [ -x "$other" ] && ! [ "$other" -ef "$0" ]; then
            exec "$other" "$@"
        fi
    done
    exit 1
fi

exec 2>/dev/null
connection=$SSH_CONNECTION
if [ -n "$TMUX" ]; then
    pid=$(tmux display-message -p '#{client_pid}') || exit 1
    case $pid in ''|*[!0-9]*) exit 1 ;; esac
    connection=$(tr '\0' '\n' < "/proc/$pid/environ" | sed -n 's/^SSH_CONNECTION=//p')
fi
ip=${connection%% *}
case $ip in ''|*[!0-9a-fA-F.:]*) exit 1 ;; esac
base=$HOME/.cache/sshpaste
sock=$base/clip-$ip.sock
[ -S "$sock" ] || exit 1
read -r token < "$base/token-$ip" || exit 1
case $token in ''|*[!0-9a-fA-F]*) exit 1 ;; esac

if command -v curl >/dev/null; then
    exec 3>&1
    status=$(printf 'X-SSHPaste-Token: %s\n' "$token" |
        curl -fs --max-time 3 --http1.0 --unix-socket "$sock" -H @- \
        -w '%{stderr}%{http_code}' "http://localhost/$route" 2>&1 >&3) || exit 1
    [ "$status" = 200 ] || exit 1
elif command -v python3 >/dev/null; then
    # -I: 지금 폴더(작업 중인 저장소)에 있는 socket.py 같은 파일을 부르지 않는다.
    python3 -I - "$sock" "$route" "$base/token-$ip" <<'PY' || exit 1
import http.client, signal, socket, sys
signal.alarm(3)
s = socket.socket(socket.AF_UNIX)
s.connect(sys.argv[1])
token = open(sys.argv[3]).read().strip()
s.sendall(f"GET /{sys.argv[2]} HTTP/1.0\r\nX-SSHPaste-Token: {token}\r\n\r\n".encode())
r = http.client.HTTPResponse(s)
r.begin()
if r.status != 200: sys.exit(1)
sys.stdout.buffer.write(r.read())
PY
elif command -v perl >/dev/null; then
    perl -MIO::Socket::UNIX - "$sock" "$route" "$base/token-$ip" <<'PL' || exit 1
alarm 3;
open my $file, '<', $ARGV[2] or die;
chomp(my $token = <$file>);
my $s = IO::Socket::UNIX->new(Peer=>$ARGV[0]) or die;
print $s "GET /$ARGV[1] HTTP/1.0\r\nX-SSHPaste-Token: $token\r\n\r\n";
local $/;
my ($head,$body) = split /\r\n\r\n/, <$s>, 2;
die unless $head =~ m{^HTTP/1\.0 200 } && $head =~ /Content-Length: (\d+)/i && length($body) == $1;
print $body;
PL
else
    exit 1
fi
