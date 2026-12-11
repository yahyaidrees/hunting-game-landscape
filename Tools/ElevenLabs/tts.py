"""ElevenLabs Text to Speech (owner's subscription): one line in, one mp3 out, with the text kept beside it.

The farmer's voice is the premade voice "Bill" on Eleven v3 (as the first lines, 2026-12-10). Eleven v3 takes
audio tags in the text ([shouting], [softly], [panting]...).
The key is read from the Windows user environment variable ELEVENLABS_API_KEY and never printed.

Run with:  python -I Tools/ElevenLabs/tts.py <out.mp3> "<text>" [voice name=Bill] [model=eleven_v3]
           python -I Tools/ElevenLabs/tts.py --voices        (lists the premade voices' names and ids)

Writes <out.mp3> and <out>.json (text, voice, model, date; no key) for the licence log.
"""
import datetime
import json
import os
import sys
import urllib.error
import urllib.request

API = "https://api.elevenlabs.io/v1"


def tls():
    """A verifying TLS context (certifi's CA bundle when present); never unverified."""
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


def call(path, body=None, accept="application/json"):
    req = urllib.request.Request(API + path, data=json.dumps(body).encode() if body is not None else None,
                                 method="POST" if body is not None else "GET")
    req.add_header("xi-api-key", key())
    req.add_header("Accept", accept)
    req.add_header("User-Agent", "game-asset-tool")
    if body is not None:
        req.add_header("Content-Type", "application/json")
    try:
        with urllib.request.urlopen(req, timeout=180, context=tls()) as r:
            return r.read()
    except urllib.error.HTTPError as e:
        sys.exit(f"HTTP {e.code}: {e.read().decode(errors='replace')[:600]}")


def voices():
    return json.loads(call("/voices"))["voices"]


def voice_id(name):
    for v in voices():
        if v["name"].split(" ")[0].lower() == name.lower() or v["name"].lower() == name.lower():
            return v["voice_id"], v["name"]
    sys.exit(f"no voice named {name}")


def main(a):
    if a and a[0] == "--voices":
        for v in voices():
            print(v["voice_id"], v["name"], v.get("category", ""))
        return
    if len(a) < 2:
        sys.exit(__doc__)
    out, text = a[0], a[1]
    name = a[2] if len(a) > 2 else "Bill"
    model = a[3] if len(a) > 3 else "eleven_v3"
    vid, full = voice_id(name)
    body = {"text": text, "model_id": model}
    data = call(f"/text-to-speech/{vid}?output_format=mp3_44100_128", body, accept="audio/mpeg")
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, "wb") as f:
        f.write(data)
    record = dict(text=text, voice=full, voice_id=vid, model=model, tool="ElevenLabs Text to Speech API",
                  date=datetime.date.today().isoformat(), bytes=len(data))
    with open(os.path.splitext(out)[0] + ".json", "w", encoding="utf-8") as f:
        json.dump(record, f, indent=1)
    print(f"saved {out} ({len(data)} bytes, {full})")


if __name__ == "__main__":
    main(sys.argv[1:])
