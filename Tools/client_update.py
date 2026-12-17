"""Prepare one cumulative overlay against an installed APK. The publisher signs it before activation."""
import base64
import hashlib
import json
from pathlib import Path
import re
import sys
from zipfile import ZipFile, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
ASSET = re.compile(r"res/(?:[A-Za-z0-9_-]+/)*[A-Za-z0-9_-][A-Za-z0-9_.-]*\.(?:png|jpg|plist|ccz|pb|json|atlas|mp3|ogg|fnt|ttf|xmlb|plistb)")
LUA = re.compile(r"scripts/[A-Za-z0-9_-]+\.lua")


def inputs(resources):
    for file in sorted((ROOT / "Client/src/Lua").glob("*.lua")):
        yield "scripts/" + file.name, file.read_bytes().replace(b"\r\n", b"\n")
    yield "scripts/vi_VN.lua", (ROOT / "Config/Localization/vi_VN.lua").read_bytes().replace(b"\r\n", b"\n")
    if resources.is_dir():
        for file in sorted(resources.rglob("*")):
            if not file.is_file():
                continue
            if not file.resolve().is_relative_to(resources.resolve()):
                raise ValueError("Resource escapes source folder")
            yield "res/" + file.relative_to(resources).as_posix(), file.read_bytes()


def prepare(apk, previous, pending, seq, resources, key):
    if previous.exists():
        with ZipFile(previous) as z:
            old = json.loads(base64.b64decode(json.loads(z.read("manifest"))["payload"]))
            if seq <= old["sequence"]:
                raise ValueError("Publish a strictly newer sequence")
    with ZipFile(apk) as base, ZipFile(pending, "x", compression=ZIP_DEFLATED) as pack:
        if base.read("assets/update-public.der") != base64.b64decode(key, validate=True):
            raise ValueError("Wrong signing identity for this APK")
        anchor = base.read("assets/update-base.txt").decode("ascii")
        if previous.exists() and anchor != old["base"]:
            raise ValueError("Use a different bundle for a different binary")
        files, seen, copies, total = [], set(), set(), 0
        names = set(base.namelist())
        for name, data in inputs(resources):
            if not (ASSET.fullmatch(name) or LUA.fullmatch(name)) or name in ("scripts/main.lua", "scripts/bootstrap.lua"):
                raise ValueError("Unsupported overlay path: " + name)
            if name.lower() in seen or len(name)>220 or not 0<len(data)<=128*1024**2:
                raise ValueError("Duplicate or oversized entry: " + name)
            seen.add(name.lower())
            if "assets/"+name in names and base.read("assets/"+name)==data:
                continue
            if LUA.fullmatch(name):
                data.decode("utf-8")
                if data.startswith(b"\x1b") or b"\0" in data:
                    raise ValueError("Expected Lua source")
            digest=hashlib.sha256(data).hexdigest()
            if digest not in copies:
                pack.writestr("data/"+digest,data)
                copies.add(digest)
            files.append(dict(path=name,sha256=digest,size=len(data)))
            total+=len(data)
            if total>512*1024**2 or len(files)>4096:
                raise ValueError("Make a new base APK for an oversized update")
        raw=json.dumps(dict(format=1,base=anchor,sequence=seq,bytes=total,files=files),
                       separators=(",",":"),sort_keys=True).encode()
        if len(raw)>1400000:
            raise ValueError("Manifest too large")
        return base64.b64encode(raw).decode("ascii")


if __name__=="__main__":
    apk,previous,pending,sequence,resources,key=sys.argv[1:]
    print(prepare(Path(apk),Path(previous),Path(pending),int(sequence),Path(resources),key))
