"""Capture only the installed static distribution. No launch, install, logcat or run-as."""
from datetime import datetime, timezone
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import zipfile

from device import BASE, DEV, GAME, connect, digest, find_aapt, identify
from inventory import scan, summarize

def now():
    return datetime.now(timezone.utc).isoformat(timespec="microseconds")

def write(path, value):
    with path.open("x",encoding="utf-8",newline="\n") as stream:
        json.dump(value,stream,ensure_ascii=False,sort_keys=True,separators=(",",":"))
        stream.write("\n")

def read(path):
    return json.loads(path.read_text(encoding="utf-8"))

def probe(args):
    device=connect(args.adb,args.conf,args.instance)
    base=device.package(BASE)
    dev=device.package(DEV)
    report,files=device.public(BASE)
    return device,base,dev,report,files

def describe(args):
    device,base,dev,hot,files=probe(args)
    return {"device":device.info,"base":base[0],"dev":dev[0],"hot":hot,"eligible":len(files),
            "identity":"Package Manager. Xác minh nhãn khi thu APK."}

def nearby(project, assets, pkg, filename):
    if filename!="base.apk":
        return
    if pkg==BASE:
        yield assets/"base.apk"
    else:
        # Never select by highest build number. A local candidate must match MSI byte-for-byte.
        builds=project/"Build"/"MSI"
        if builds.is_dir():
            paths=sorted(builds.glob("*/Dev-*.apk"),key=lambda p:p.stat().st_mtime_ns,reverse=True)
            yield from paths[:4]

def capture(args, stage, project, root):
    device,base,dev,hot,files=probe(args)
    aapt=args.aapt2 or find_aapt()
    manifest={"schema":1,"captured_utc":now(),"device":device.info,"hot":hot,
              "game":GAME,"base":base[0],"dev":dev[0]}
    print("MSI",device.info["instance"],"BASE",base[0]["versionName"],"Dev",dev[0]["versionName"],flush=True)
    (stage/"hot").mkdir()
    (stage/"manifests").mkdir()
    with TemporaryDirectory(dir=root,prefix=".dev-") as tmp:
        for role,(app,paths) in [("base",base),("dev",dev)]:
            folder=stage/"apk" if role=="base" else Path(tmp)
            apks=[]
            hashes,methods={},{}
            for remote in paths:
                name=Path(remote).name
                dest=folder/name
                print("SHA-256",role,name,flush=True)
                hashes[name],methods[name]=device.copy(remote,dest,nearby(project,root.parent.parent,app["package"],name))
                if name=="base.apk":
                    app["label"]=identify(dest,app,aapt)
                if role=="base":
                    with zipfile.ZipFile(dest) as z:
                        xml=z.getinfo("AndroidManifest.xml")
                        if xml.file_size>16*1024*1024:
                            raise ValueError("AndroidManifest.xml quá lớn")
                        (stage/"manifests"/(name+".AndroidManifest.xml")).write_bytes(z.read(xml))
                apks.append(dest)
            if role=="base":
                for rel,remote in files:
                    key="hot/"+rel
                    hashes[key],methods[key]=device.copy(remote,stage/key)
            app["sha256"]=hashes
            app["origin"]=methods
            print("Index",role,flush=True)
            inventory,stats=scan(apks,stage/"hot" if role=="base" else None,root/".cache",hashes)
            app["summary"]=summarize(inventory)
            app["analysis"]=stats
            write(stage/(role+".json"),inventory)
            print(role, len(inventory), "entries,",stats["reused_entries"],"reused",flush=True)
            del inventory
    for app,paths in (base,dev):
        latest,current=device.package(app["package"])
        if current!=paths or any(app[k]!=value for k,value in latest.items()):
            raise RuntimeError("Ứng dụng đổi phiên bản trong lúc thu thập. Chạy lại sau khi cập nhật xong.")
    if files:
        if sorted(device.public(BASE)[1])!=sorted(files) or any(
                device.file_hash(remote)!=manifest["base"]["sha256"]["hot/"+rel] for rel,remote in files):
            raise RuntimeError("Tài nguyên ngoài APK đã thay đổi trong lúc thu thập.")
    manifest["finished_utc"]=now()
    write(stage/"capture.json",manifest)
    return manifest
