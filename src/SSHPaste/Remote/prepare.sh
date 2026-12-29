[ -d "$bin" ] || fresh=fresh
mkdir -p "$bin" "$HOME/.claude" "$base"
if [ -e "$shim" ]; then
    owned || exit 20
else
    temp=$(mktemp "$bin/.xclip.XXXXXXXX")
    trap 'rm -f "$temp"' EXIT
    cat > "$temp" <<'END_SHIM'
@SHIM@
END_SHIM
    chmod 755 "$temp"
    ln "$temp" "$shim" || exit 20
fi
if [ "$edit" = Add ]; then
    [ "$(snapshot)" = "$expected" ] || exit 23
    if command -v python3 >/dev/null; then
        python3 - "$keys" "$base" <<'PY' || exit 23
import json, os, pathlib, shutil, sys, tempfile, time
path, base = map(pathlib.Path,sys.argv[1:])
data = {}
had_keys = path.exists()
if had_keys:
    data = json.loads(path.read_bytes())
    shutil.copyfile(path, base / ('keybindings.backup-' + str(time.time_ns())))
groups = data.setdefault('bindings', [])
chat = next((g for g in groups if g.get('context')=='Chat'), None)
created = chat is None
if created:
    chat = {'context':'Chat','bindings':{}}
    groups.append(chat)
chat['bindings']['alt+v'] = 'chat:imagePaste'
with tempfile.NamedTemporaryFile(mode='w',dir=path.parent,delete=False) as f:
    json.dump(data,f,ensure_ascii=False,indent=2)
os.replace(f.name,path)
(base / 'alt-v').write_text('SSHPaste ' + ('file' if not had_keys else 'group' if created else 'key'))
PY
    elif [ ! -e "$keys" ]; then
        set -C
        printf '%s\n' '{"bindings":[{"context":"Chat","bindings":{"alt+v":"chat:imagePaste"}}]}' > "$keys"
        printf 'SSHPaste file' > "$base/alt-v"
    else
        exit 23
    fi
fi
