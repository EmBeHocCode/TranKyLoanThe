"""Read-only MSI discovery. Never start an app, inspect private storage or enable ADB."""
import hashlib
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import socket
import subprocess

GAME = "放开那三国2"
BASE = "com.babeltime.sg2.zyx"
DEV = "vn.trankyloan.the.localdev"
PACKAGE = r"[A-Za-z][A-Za-z0-9_]*(?:\.[A-Za-z0-9_]+)+"
STATIC = {"assets", "res", "resources", "scripts", "patch", "patches", "update",
          "hotupdate", "hot_update"}
SITE = re.compile(r"(?i)(?:user|profile|session|token|auth|account|password|cookie|deviceid|avatar|player|log[/._]|chat|save|cache[/._]|bugly|telemetry|analytics|preferences|screenshot|private|secret|upload|crash)")
MEDIA = {".png", ".jpg", ".jpeg", ".webp", ".pvr", ".ccz", ".ktx", ".pkm",
         ".ogg", ".mp3", ".wav", ".ttf", ".otf", ".fnt", ".atlas", ".csb",
         ".skel", ".xmlb", ".luac", ".lua", ".proto", ".plist", ".plistb", ".anim", ".pb"}
STATIC_META = {"version.lua", "version.manifest", "project.manifest", "version.json",
               "resversion.json", "resource.manifest"}
SEGMENT = re.compile(r"[A-Za-z0-9_\u3400-\u9fff][A-Za-z0-9_+.\-\u3400-\u9fff]{0,190}")

def digest(path):
    with Path(path).open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()

def run(*cmd, timeout=60):
    # Package manager output can include unrelated private fields. Never print subprocess output on errors.
    try:
        res = subprocess.run(cmd, capture_output=True, timeout=timeout, creationflags=getattr(subprocess,"CREATE_NO_WINDOW",0))
    except (OSError, subprocess.TimeoutExpired):
        raise RuntimeError(f"Không chạy được {Path(cmd[0]).name} hoặc quá {timeout}s.") from None
    if res.returncode:
        raise RuntimeError(f"{Path(cmd[0]).name} trả mã {res.returncode}. Kiểm tra quyền đọc và kết nối.")
    return res.stdout.decode("utf8","replace").replace("\r","")

def msi_paths():
    import winreg
    install = Path(os.environ.get("ProgramFiles","C:/Program Files"))/"BlueStacks_msi5"
    data = Path("C:/BlueStacks_msi5")
    try:
        with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\BlueStacks_msi5") as key:
            install = Path(winreg.QueryValueEx(key,"InstallDir")[0])
            data = Path(winreg.QueryValueEx(key,"DataDir")[0]).parent
    except OSError:
        pass
    return install/"HD-Adb.exe",data/"bluestacks.conf"

def find_aapt():
    local = Path(os.environ.get("LOCALAPPDATA","."))
    for root in [local/"TranKyLoanThe/android-build", local/"Android/Sdk/build-tools",
                 *(Path(os.environ[k])/"build-tools" for k in ("ANDROID_SDK_ROOT","ANDROID_HOME") if os.environ.get(k))]:
        if root.is_dir():
            tools = sorted(root.rglob("aapt2.exe"),reverse=True)
            if tools:
                return tools[0]
    if shutil.which("aapt2"):
        return Path(shutil.which("aapt2"))
    raise RuntimeError("Thiếu Android SDK aapt2. Chỉ định --aapt2.")

def instances(conf):
    ports = {}
    with Path(conf).open(encoding="utf-8-sig") as f:
        for line in f:
            m = re.fullmatch(r'bst\.instance\.([\w-]+)\.(status\.)?adb_port="(\d+)"',line.strip())
            if m and 1024 <= int(m[3]) <= 65535:
                if m[2] or m[1] not in ports:
                    ports[m[1]] = int(m[3])
    return ports

def listening(port):
    try:
        with socket.create_connection(("127.0.0.1",port),timeout=.4):
            return True
    except OSError:
        return False

def connect(adb=None, conf=None, instance=None):
    exe, default = msi_paths()
    adb = Path(adb or exe)
    if not adb.is_file():
        raise RuntimeError("Không tìm thấy MSI HD-Adb. Chỉ định --adb.")
    ports = instances(conf or default)
    active = [(name,port) for name,port in ports.items() if (not instance or name==instance) and listening(port)]
    if len(active)!=1:
        raise RuntimeError(f"MSI có {len(active)} instance ADB đang nghe phù hợp. Kiểm tra MSI/ADB hoặc chọn --instance trong {list(ports)}.")
    name,port=active[0]
    # Older HD-Adb may replace an incompatible running ADB server. Abort before that can happen.
    version = re.search(r"version 1\.0\.(\d+)",run(adb,"version"))
    if listening(5037):
        with socket.create_connection(("127.0.0.1",5037),timeout=2) as sock:
            sock.sendall(b"000chost:version")
            reply = sock.makefile("rb").read(12)
            if not version or not reply.startswith(b"OKAY0004") or reply[8:].lower()!=f"{int(version[1]):04x}".encode():
                raise RuntimeError("ADB server 5037 khác phiên bản. Chọn --adb tương thích, không khởi động lại dịch vụ.")
    serial=f"127.0.0.1:{port}"
    run(adb,"connect",serial,timeout=15)
    if not re.search(r"^"+re.escape(serial)+r"\s+device\b",run(adb,"devices","-l"),re.M):
        raise RuntimeError("MSI chưa cho phép ADB hoặc thiết bị đang offline.")
    return Device(adb, serial, name)

class Device:
    def __init__(self, adb, serial, name):
        self.prefix=(adb,"-s",serial)
        self.info={"instance":name,"serial":serial,"android":self.shell("getprop ro.build.version.release").strip()}

    def shell(self, cmd, timeout=60):
        return run(*self.prefix,"shell",cmd,timeout=timeout).strip()

    def package(self, pkg):
        if not re.fullmatch(PACKAGE,pkg):
            raise ValueError("Package không hợp lệ")
        paths=self.shell("pm path "+pkg).splitlines()
        if not paths or any(not re.fullmatch(r"package:/data/app/[\w.+/=\-]+/[\w.\-]+\.apk",p) or ".." in p for p in paths):
            raise RuntimeError(f"Không xác nhận được APK đã cài của {pkg}. Kiểm tra package/instance.")
        paths=[p[8:] for p in paths]
        paths.sort(key=lambda p:(not p.endswith("/base.apk"),p))
        if not paths[0].endswith("/base.apk") or len(set(Path(p).name.casefold() for p in paths))!=len(paths):
            raise RuntimeError("Danh sách APK thiếu base.apk hoặc trùng tên.")
        versions=self.shell("dumpsys package "+pkg+" | grep -E '^[[:space:]]*(versionName|versionCode|lastUpdateTime)='")
        info={"package":pkg,"apks":[Path(p).name for p in paths]}
        for key,pattern in {"versionCode":r"\d+", "versionName":r"[\w.+\-]+", "lastUpdateTime":r"[\d: -]+"}.items():
            m=re.search(r"^\s*"+key+"=("+pattern+r")(?=\s|$)",versions,re.M)
            if not m:
                raise RuntimeError("Thiếu trường Android "+key)
            info[key]=m[1].strip()
        return info,paths

    def file_hash(self, remote):
        line=self.shell("sha256sum '"+remote+"'",timeout=600)
        if not re.match(r"^[0-9a-f]{64}\s",line):
            raise RuntimeError("Không đọc được SHA-256 qua ADB. Dừng trước khi công bố snapshot.")
        return line[:64]

    def copy(self, remote, dest, local=()):
        wanted=self.file_hash(remote)
        dest.parent.mkdir(exist_ok=True,parents=True)
        if dest.exists():
            raise FileExistsError(dest)
        for path in local:
            if path.is_file() and digest(path)==wanted:
                shutil.copyfile(path,dest)
                method="local-copy-matched-device-sha256"
                break
        else:
            run(*self.prefix,"pull",remote,dest,timeout=1800)
            method="adb-pull"
        if digest(dest)!=wanted:
            raise RuntimeError("SHA-256 khác thiết bị. Bỏ lần thu này và kiểm tra cập nhật đang chạy.")
        return wanted,method

    def public(self,pkg):
        """Read only known static roots. Never enumerate a mixed directory recursively."""
        if not re.fullmatch(PACKAGE,pkg):
            raise ValueError("Package không hợp lệ")
        report={"private":"outside-scope", "roots":{}, "excluded":0, "complete":False}
        files={}
        # Check access only. Do not read, list or descend into the private directory.
        check=self.shell(f"ls -ld /data/user/0/{pkg}/files 2>&1 || true")
        if "Permission denied" in check:
            report["private"]="permission-denied"
        for sub in ("data","data/files","data/cache","obb","media"):
            key,_,extra=sub.partition("/")
            root=f"/sdcard/Android/{key}/{pkg}"+("/"+extra if extra else "")
            listing=self.shell(f"ls -1 '{root}' 2>&1 || true")
            if "No such file or directory" in listing or "Permission denied" in listing or "Not a directory" in listing:
                report["roots"][sub]="permission-denied" if "Permission denied" in listing else "absent"
                continue
            if "ls:" in listing:
                report["roots"][sub]="unreadable"
                continue
            count=0
            for entry in listing.splitlines():
                if entry in ("files","cache") and sub=="data":
                    continue
                if not valid_part(entry):
                    report["excluded"]+=1
                    continue
                remote=root+"/"+entry
                if sub=="obb" and re.fullmatch(r"(main|patch)\.\d+\."+re.escape(pkg)+r"\.obb",entry):
                    candidates=[remote]
                elif sub!="obb" and entry.lower() in STATIC:
                    found=self.shell(f"find '{remote}' -type f 2>&1 || true",timeout=180)
                    candidates=[]
                    for item in found.splitlines():
                        if item.startswith(remote+"/") and allowed_static(item[len(remote)+1:]):
                            candidates.append(item)
                        else:
                            report["excluded"]+=1
                elif sub!="obb" and entry.lower() in STATIC_META:
                    candidates=[remote]
                else:
                    report["excluded"]+=1
                    continue
                for item in candidates:
                    rel=sub+"/"+item[len(root)+1:]
                    if rel.casefold() in files or len(rel)>210:
                        raise RuntimeError("Trùng đường dẫn tài nguyên trên Windows.")
                    files[rel.casefold()]=(rel,item)
                    count+=1
            report["roots"][sub]=f"static-files:{count}"
        return report,list(files.values())

def valid_part(name):
    return bool(SEGMENT.fullmatch(name) and not name.endswith(".") and
                not re.fullmatch(r"(?i)(?:con|prn|aux|nul|com[1-9]|lpt[1-9])",name.split(".")[0]))

def allowed_static(name):
    return (all(valid_part(s) for s in name.split("/")) and not SITE.search(name)
            and (PurePosixPath(name).suffix.lower() in MEDIA or PurePosixPath(name).name.lower() in STATIC_META))

def identify(apk,expected,aapt):
    # dump badging on the actual byte-verified APK. Store only identity fields.
    data=run(aapt,"dump","badging",apk,timeout=180)
    m=re.search(r"^package: name='([^']+)' versionCode='(\d+)' versionName='([^']+)'",data,re.M)
    if not m or m.groups()!=(expected["package"],expected["versionCode"],expected["versionName"]):
        raise RuntimeError("Manifest APK không khớp Package Manager.")
    labels=re.findall(r"^application-label(?:-[\w-]+)?:'([^']*)'",data,re.M)
    if expected["package"]!=DEV and GAME not in labels:
        raise RuntimeError("Tên trên APK khác "+GAME+". Dừng thu thập.")
    return GAME if GAME in labels else (labels[0] if labels else DEV)
