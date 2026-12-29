mkdir -p "$base"
chmod 700 "$base"
rm -f "$base/clip-$ip.sock" "$base/token-$ip"
( set -C; printf '%s\n' "$token" > "$base/token-$ip" )
printf '%s\n%s\n%s\n' "$HOME" "$ip" "${fresh:-}"
