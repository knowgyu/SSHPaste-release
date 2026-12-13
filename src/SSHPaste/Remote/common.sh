set -eu
umask 077
base=$HOME/.cache/sshpaste
bin=$HOME/.local/bin
shim=$bin/xclip
keys=$HOME/.claude/keybindings.json
for dir in "$HOME/.cache" "$base" "$HOME/.local" "$bin" "$HOME/.claude" "$keys" "$shim"; do
    [ ! -L "$dir" ] || exit 10
done
ip=${SSH_CONNECTION%% *}
case $ip in ''|*[!0-9a-fA-F.:]*) exit 10 ;; esac
owned() {
    [ -f "$shim" ] && sed -n '2p' "$shim" | grep -q '^# SSHPaste가 넣은 파일, 설치한 사람: '
}
snapshot() {
    if [ -f "$keys" ]; then base64 -w0 "$keys"; else printf '-'; fi
}
