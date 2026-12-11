"""ElevenLabs Sound Effects (owner's subscription): one prompt in, one mp3 out, with the prompt kept beside it.

The key is read from the Windows user environment variable ELEVENLABS_API_KEY and never printed.
Run with:  python -I Tools/ElevenLabs/sfx.py <out.mp3> <seconds> <prompt influence 0-1> "<prompt>"

Writes <out.mp3> and <out>.json (prompt, length, influence, date; no key) for the licence log.
"""
import datetime
import json
import os
import sys
import urllib.error
import urllib.request

URL = "https://api.elevenlabs.io/v1/sound-generation?output_format=mp3_44100_128"


def tls():
    """A verifying TLS context (certifi's CA bundle when present, as in Tools/Meshy/meshy.py); never unverified."""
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
            return winreg.QueryValueEx(k, "ELEVENLABS_API_KEY")[0]
    except OSError:
        v = os.environ.get("ELEVENLABS_API_KEY")
        if not v:
            sys.exit("ELEVENLABS_API_KEY is not set in the user environment")
        return v


def main(a):
    if len(a) < 4:
        sys.exit(__doc__)
    out, seconds, influence, prompt = a[0], float(a[1]), float(a[2]), a[3]
    body = {"text": prompt, "duration_seconds": seconds, "prompt_influence": influence}
    req = urllib.request.Request(URL, data=json.dumps(body).encode(), method="POST")
    req.add_header("xi-api-key", key())
    req.add_header("Content-Type", "application/json")
    req.add_header("Accept", "audio/mpeg")
    req.add_header("User-Agent", "game-asset-tool")
    try:
        with urllib.request.urlopen(req, timeout=180, context=tls()) as r:
            data = r.read()
    except urllib.error.HTTPError as e:
        sys.exit(f"HTTP {e.code}: {e.read().decode(errors='replace')[:600]}")
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, "wb") as f:
        f.write(data)
    record = dict(body, tool="ElevenLabs Sound Effects API", date=datetime.date.today().isoformat(), bytes=len(data))
    with open(os.path.splitext(out)[0] + ".json", "w", encoding="utf-8") as f:
        json.dump(record, f, indent=1)
    print(f"saved {out} ({len(data)} bytes)")


if __name__ == "__main__":
    main(sys.argv[1:])
