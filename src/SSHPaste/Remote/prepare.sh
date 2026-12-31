[ -d "$bin" ] || fresh=fresh
mkdir -p "$bin" "$HOME/.claude" "$base"
[ ! -e "$shim" ] || owned || exit 20
