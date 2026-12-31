# 임시 파일에 다 쓴 뒤 한 번에 바꾼다. SSHPaste가 넣지 않은 xclip은 건드리지 않고, 설치한 사람 줄은 그대로 둔다.
temp=$(mktemp "$bin/.xclip.XXXXXXXX")
trap 'rm -f "$temp"' EXIT
cat > "$temp" <<'END_SHIM'
@SHIM@
END_SHIM
if owned; then
    owner=$(sed -n 2p "$shim")
    body=$(sed 1,2d "$temp")
    printf '#!/bin/sh\n%s\n%s\n' "$owner" "$body" > "$temp"
    chmod 755 "$temp"
    mv -f "$temp" "$shim"
elif [ ! -e "$shim" ]; then
    chmod 755 "$temp"
    ln "$temp" "$shim" || exit 20
fi
