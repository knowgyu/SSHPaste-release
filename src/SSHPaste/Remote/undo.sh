rm -f "$base/clip-$address.sock" "$base/token-$address"
for other in "$base"/clip-*.sock; do
    if [ -e "$other" ] || [ -L "$other" ]; then exit 0; fi
done
if owned; then rm -f "$shim"; fi
marker=$base/alt-v
[ -f "$marker" ] && [ ! -L "$marker" ] || exit 0
[ "$edit" = Remove ] && [ "$(snapshot)" = "$expected" ] || exit 0
if command -v python3 >/dev/null; then
    python3 -I - "$keys" "$marker" <<'PY'
import json, os, pathlib, sys, tempfile
path, marker = map(pathlib.Path,sys.argv[1:])
kind = marker.read_text().strip()
if kind not in ('SSHPaste file','SSHPaste group','SSHPaste key'): sys.exit()
data = json.loads(path.read_bytes())
groups = data['bindings']
for group in groups:
    if group.get('context') == 'Chat' and group['bindings'].get('alt+v') == 'chat:imagePaste':
        del group['bindings']['alt+v']
        if kind != 'SSHPaste key' and group == {'context':'Chat','bindings':{}}:
            groups.remove(group)
        if kind == 'SSHPaste file' and data == {'bindings':[]}:
            path.unlink()
        else:
            with tempfile.NamedTemporaryFile(mode='w',dir=path.parent,delete=False) as f:
                json.dump(data,f,ensure_ascii=False,indent=2)
            os.replace(f.name,path)
        marker.unlink()
        break
PY
elif [ "$(cat "$marker")" = 'SSHPaste file' ] &&
    [ "$(cat "$keys")" = '{"bindings":[{"context":"Chat","bindings":{"alt+v":"chat:imagePaste"}}]}' ]; then
    rm -f "$keys" "$marker"
fi
