"""Meshy API helper (owner's account): text/image to 3D, quadruped rigging, animations, downloads.

The key is read from the Windows user environment variable MESHY_API_KEY and never printed.
Run with:  python -I Tools/Meshy/meshy.py <command> [args]

Commands
  balance                                  credits left
  library [category]                       animation library (e.g. dog)
  text3d <json-file>                       start a Text to 3D task from a JSON request body
  image3d <json-file>                      start an Image to 3D task from a JSON request body
  rig <input_task_id> [height_m]           quadruped rig of a finished model task
  animate <rig_task_id> <id,id,...>        one file with a clip per library action
  task <kind> <id>                         status (kind: text-to-3d | image-to-3d | rigging | animations)
  wait <kind> <id>                         poll until finished, print the result JSON
  get <url> <out-file>                     download a result file
"""
import json
import sys
import time
import urllib.request
import urllib.error

BASE = "https://api.meshy.ai/openapi"


def tls():
    """A verifying TLS context. Uses certifi's CA bundle when present (this PC's Windows store has an expired
    intermediate that breaks Python's default check); verification is never turned off."""
    import ssl
    try:
        import certifi
        return ssl.create_default_context(cafile=certifi.where())
    except ImportError:
        return ssl.create_default_context()


def key():
    try:
        import winreg
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Environment") as k:
            return winreg.QueryValueEx(k, "MESHY_API_KEY")[0]
    except OSError:
        import os
        v = os.environ.get("MESHY_API_KEY")
        if not v:
            sys.exit("MESHY_API_KEY is not set in the user environment")
        return v


def call(method, path, body=None):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(BASE + path, data=data, method=method)
    req.add_header("Authorization", "Bearer " + key())
    req.add_header("Content-Type", "application/json")
    req.add_header("User-Agent", "game-asset-tool")
    try:
        with urllib.request.urlopen(req, timeout=120, context=tls()) as r:
            raw = r.read()
            return json.loads(raw) if raw else {}
    except urllib.error.HTTPError as e:
        sys.exit(f"HTTP {e.code}: {e.read().decode(errors='replace')[:800]}")


PATHS = {
    "text-to-3d": "/v2/text-to-3d/{}",
    "image-to-3d": "/v2/tasks/{}",
    "rigging": "/v2/tasks/{}",
    "animations": "/v1/animations/{}",
}


def task(kind, tid):
    return call("GET", PATHS[kind].format(tid))


def main(a):
    cmd = a[0] if a else "help"
    if cmd == "balance":
        print(json.dumps(call("GET", "/v1/balance")))
    elif cmd == "library":
        q = "?category=" + a[1] if len(a) > 1 else ""
        print(json.dumps(call("GET", "/v1/animations/library" + q), indent=1))
    elif cmd in ("text3d", "image3d"):
        body = json.load(open(a[1], encoding="utf-8"))
        path = "/v2/text-to-3d" if cmd == "text3d" else "/v2/image-to-3d"
        print(json.dumps(call("POST", path, body)))
    elif cmd == "rig":
        body = {"input_task_id": a[1], "animation_type": "quadruped"}
        if len(a) > 2:
            body["height_meters"] = float(a[2])
        print(json.dumps(call("POST", "/v2/rigging", body)))
    elif cmd == "animate":
        ids = [int(x) for x in a[2].split(",")]
        body = {"rig_task_id": a[1]}
        if len(ids) == 1:
            body["action_id"] = ids[0]
        else:
            body["action_ids"] = ids
        print(json.dumps(call("POST", "/v1/animations", body)))
    elif cmd == "task":
        print(json.dumps(task(a[1], a[2]), indent=1))
    elif cmd == "wait":
        while True:
            t = task(a[1], a[2])
            s = t.get("status")
            print(f"{s} {t.get('progress', '')}", file=sys.stderr, flush=True)
            if s in ("SUCCEEDED", "FAILED", "CANCELED", "EXPIRED"):
                print(json.dumps(t, indent=1))
                return
            time.sleep(15)
    elif cmd == "get":
        req = urllib.request.Request(a[1], headers={"User-Agent": "game-asset-tool"})
        with urllib.request.urlopen(req, timeout=300, context=tls()) as r, open(a[2], "wb") as f:
            f.write(r.read())
        print("saved", a[2])
    else:
        print(__doc__)


if __name__ == "__main__":
    main(sys.argv[1:])
