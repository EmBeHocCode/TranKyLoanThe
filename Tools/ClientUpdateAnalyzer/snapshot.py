"""Append-only snapshot publication and verification. Only the staging tree is writable."""
from datetime import datetime
import hashlib
from pathlib import Path
import re
import stat
import uuid
import zipfile

from collect import now, read, write, probe
from compare import compare, source_inventory
from device import GAME, digest
from features import generate

REQUIRED={"manifest.json","capture.json","base.json","dev.json","sources.json","apk/base.apk",
          "reports/README.md","reports/features.md","reports/features.json","reports/TASKS.proposed.md",
          "reports/dev/diff.md","reports/previous/diff.md","reports/static.json"}
HEX=re.compile("[0-9a-f]{64}")

def tool_revision():
    files=sorted(p for p in Path(__file__).parent.glob("*.py") if not p.name.startswith("test_"))
    return hashlib.sha256("".join(digest(p) for p in files).encode()).hexdigest()

def paths(folder):
    def check(p):
        attr=getattr(p.lstat(),"st_file_attributes",0)
        if p.is_symlink() or attr & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise ValueError("Snapshot chứa liên kết. Không tiếp tục.")
    def walk(p):
        for child in p.iterdir():
            check(child)
            if child.is_dir():
                yield from walk(child)
            elif child.is_file():
                yield child.relative_to(folder).as_posix()
            else:
                raise ValueError("Tệp không hợp lệ.")
    check(folder)
    return set(walk(folder))

def verify(folder, *, indexes_only=False):
    actual=paths(folder)
    if not REQUIRED <= actual or "SHA256SUMS" not in actual:
        raise ValueError(f"Thiếu tệp bắt buộc trong {folder.name}.")
    expected={}
    for line in (folder/"SHA256SUMS").read_text("utf-8").splitlines():
        code,_,name=line.partition("  ")
        if not HEX.fullmatch(code) or name in expected:
            raise ValueError("Danh sách SHA-256 không hợp lệ.")
        expected[name]=code
    if set(expected)!=actual-{"SHA256SUMS"}:
        raise ValueError("Danh sách tệp thiếu hoặc thừa so với SHA256SUMS.")
    for name,code in expected.items():
        if indexes_only and name.startswith(("apk/","hot/")):
            continue
        if digest(folder/name)!=code:
            raise ValueError(f"Sai SHA-256 tại {folder.name}/{name}.")
    manifest=read(folder/"manifest.json")
    capture=read(folder/"capture.json")
    if manifest["id"]!=folder.name and not folder.name.startswith(".pending-"):
        raise ValueError("Định danh snapshot không khớp thư mục.")
    for name,code in capture["base"]["sha256"].items():
        payload=name if name.startswith("hot/") else "apk/"+name
        if expected.get(payload)!=code:
            raise ValueError("Tệp không khớp SHA-256 thu từ MSI.")
    if any("manifests/"+apk+".AndroidManifest.xml" not in expected for apk in capture["base"]["apks"]):
        raise ValueError("Thiếu manifest Android.")
    return manifest

def snapshots(root):
    if not root.is_dir():
        return []
    return sorted((p for p in root.iterdir() if not p.name.startswith(".") and p.is_dir()
                   and (p/"manifest.json").is_file()),key=lambda p:p.name)

def select(root,key):
    history=snapshots(root)
    if history and key=="latest":
        return history[-1]
    for p in history:
        if p.name==key:
            return p
    raise ValueError("Không thấy snapshot. Xem lệnh list.")

def event(root,kind,folder):
    store=root/".history"
    store.mkdir(exist_ok=True)
    t=now()
    write(store/(t.replace(":","-")+"-"+uuid.uuid4().hex[:8]+".json"),
          {"utc":t,"action":kind,"id":folder.name,"sha256sums":digest(folder/"SHA256SUMS")})

def unchanged(args,folder,project):
    old=verify(folder,indexes_only=True)
    if old["tool"]!=tool_revision() or read(folder/"sources.json")!=source_inventory(project):
        return False
    capture=read(folder/"capture.json")
    device,base,dev,hot,files=probe(args)
    if device.info!=capture["device"] or hot!=capture["hot"]:
        return False
    for role,(app,paths_) in (("base",base),("dev",dev)):
        prior=capture[role]
        if any(prior[k]!=v for k,v in app.items()):
            return False
        hashes={Path(p).name:device.file_hash(p) for p in paths_}
        if role=="base":
            hashes.update({"hot/"+k:device.file_hash(p) for k,p in files})
        if hashes!=prior["sha256"] or device.package(app["package"])!=(app,paths_):
            return False
    if device.public(base[0]["package"])!=(hot,files) or read(folder/"sources.json")!=source_inventory(project):
        return False
    verify(folder)
    return True

def static_evidence(stage,base,dev,sources):
    # Extract only line numbers of known Cocos path declarations, never their contents.
    anchors={}
    main="assets/scripts/main.lua"
    if main in base and base[main].get("format")=="lua-text":
        with zipfile.ZipFile(stage/"apk/base.apk") as z:
            lines=z.read(main).decode("utf-8-sig").splitlines()
        for name,pattern in {"writable":r"local\s+writePath\s*=.*:getWritablePath\(",
                             "resources":r'g\.resourcePath\s*=\s*g\.writablePath\s*\.\.\s*"Resources"',
                             "scripts":r'g\.scriptPath\s*=\s*g\.resourcePath\s*\.\.\s*"/scripts"',
                             "res":r'g\.resPath\s*=\s*g\.resourcePath\s*\.\.\s*"/res"'}.items():
            for n,line in enumerate(lines,1):
                if re.match(pattern,line.strip()):
                    anchors[name]=n
                    break
    source_match={}
    for name,item in sources.items():
        if name.startswith("Client/src/Lua/") and name.endswith(".lua"):
            hits=[k for k in dev if k.endswith("/"+Path(name).name)]
            source_match[name]={"paths":hits,"identical":[p for p in hits if dev[p]["sha256"]==item["sha256"]]}
    return {"main_lua_lines":anchors,"source_vs_installed":source_match,
            "hud_layout_candidates":[p for p in base if p.startswith("assets/res/jsonUI/UI_main_")],
            "protocol":[{"path":p,"definitions":v["message_definitions"]} for p,v in base.items() if v.get("message_definitions")],
            "tables":{p:v["tables"] for p,v in base.items() if v.get("tables")},
            "opaque_db":[p for p,v in base.items() if p.endswith(".db") and v.get("format")=="opaque"],
            "limited":[p for p,v in base.items() if v.get("limited") or v.get("error") or v.get("format") in ("opaque","unparsed-json","lua-bytecode")]}

def overview(stage,manifest,c,static):
    b,d=c["base"],c["dev"]
    m=manifest["comparison"]
    f=manifest["features"]
    ver=b["analysis"]["versions"].get("assets/scripts/version.lua",{})
    hot=c["hot"]
    anchors=static["main_lua_lines"]
    prev=manifest["previous"] or "chưa có, lấy bản này làm mốc"
    gaps=read(stage/"reports/features.json")["gaps"]
    pairs=static["source_vs_installed"]
    changed=[Path(k).name for k,v in pairs.items() if v["paths"] and not v["identical"]]
    defs=sum(len(p["definitions"]) for p in static["protocol"])
    lines=[
        f"# {GAME} · Đối chiếu Trận Ký Loạn Thế", "",
        f"Thu lúc {c['captured_utc']} · MSI {c['device']['instance']} · Android {c['device']['android']}.",
        "", "## Kết quả cần xem", "",
        f"- [Đề xuất TASKS.md](TASKS.proposed.md) có **{f['confirmed_gaps']} nhánh** với bằng chứng chặn trong source trên {f['blocked_branches']} nhánh BLOCKED. Chưa kiểm thử gameplay.",
        f"- [Báo cáo tính năng](features.md) đối chiếu {f['modules']} module. [Dữ liệu đầy đủ](features.json) ghi từng giả thuyết, trạng thái ma trận, dependency và cách thử.",
        f"- [Dev → gốc](dev/diff.md) có **{m['added']:,}** đường dẫn chỉ ở bản gốc, **{m['removed']:,}** chỉ ở Dev, **{m['modified']:,}** khác SHA-256, **{m['unchanged']:,}** giống và **{m['unknown']:,}** chưa rõ. Chênh lệch tệp không xác nhận thiếu gameplay.",
        f"- [Mốc trước → hiện tại](previous/diff.md) · {prev}." +
        (" Xem [thay đổi Dev](previous-dev/diff.md) và [thay đổi source](previous-sources/diff.md)." if manifest["previous"] else ""),
        "", "## Nhận diện và nguồn", "",
        "| | Gốc | Dev đã cài |","|---|---|---|",
        f"| Gói | {b['package']} | {d['package']} |",
        f"| Phiên bản (code) | {b['versionName']} ({b['versionCode']}) | {d['versionName']} ({d['versionCode']}) |",
        f"| APK / split | {len(b['apks'])} / {len(b['apks'])-1} | {len(d['apks'])} / {len(d['apks'])-1} |",
        f"| Tệp | {b['summary']['files']:,} | {d['summary']['files']:,} |",
        f"| SHA-256 base.apk | `{b['sha256']['base.apk']}` | `{d['sha256']['base.apk']}` |", "",
        f"Đối chiếu SHA-256 thiết bị trước khi dùng bản sao cục bộ hoặc ADB. Xem [nguồn từng tệp](../capture.json). Chỉ lưu APK gốc. Kiểm kê Dev theo bản cài, source theo [danh mục dự án](../sources.json).",
        f"Trong {len(pairs)} tệp Lua dự án, {sum(bool(v['identical']) for v in pairs.values())} tệp trùng tên và nội dung trong Dev. Cùng tên nhưng khác SHA-256 · {', '.join(changed) or 'không thấy'}. Đóng gói có thể biến đổi mã.",
        "", "## Hot Update và giới hạn", "",
        f"`assets/scripts/version.lua` đóng gói ghi package **{ver.get('package','?')}**, script **{ver.get('script','?')}**, SVN {ver.get('svn','?')}, CSV SVN {ver.get('csvSvn','?')}. Chưa xác định phiên bản thực sự đang chạy.",
        f"Thu được {sum(p.startswith('hot/') for p in b['sha256'])} tệp tĩnh bên ngoài APK. Phạm vi bộ nhớ riêng · `{hot['private']}`. Bỏ qua {hot['excluded']} mục ngoài danh sách cho phép. Không suy ra game chưa cập nhật.",
        " · ".join(f"`Android/{k}` {v}" for k,v in hot["roots"].items())+".",
        "Các đường dẫn trên rút gọn tên package. Không đọc vùng riêng, nhật ký, dữ liệu tài khoản hay người chơi. Nếu cần đối chiếu Hot Update, dùng bản xuất tài nguyên tĩnh chính thức có quyền sử dụng.",
        "", "## Bằng chứng tĩnh", "",
        f"Chỉ dấu trong `assets/scripts/main.lua` (dòng) · {anchors or 'chưa xác định'}. " +
        ("Mã ghép Resources/scripts và Resources/res với thư mục ghi của Cocos. Chưa xác minh có tệp ở đường dẫn đó." if len(anchors)==4 else ""),
        f"Có {b['summary']['formats'].get('lua-text',0):,} tệp Lua văn bản, {defs:,} khai báo ánh xạ thông điệp, {b['summary']['network_calls']:,} điểm gọi mạng theo cú pháp và {b['summary']['sqlite_tables']:,} bảng SQLite. Không thực thi Lua hoặc gọi server.",
        f"Tìm thấy {len(static['hud_layout_candidates'])} tên bố cục UI_main_ cần rà HUD. Phân loại theo đường dẫn và định dạng, chưa kiểm hình ảnh khi chạy.",
        f"Chỉ phân tích một phần nội dung {b['analysis']['limited']:,} tệp. Không đọc được SHA-256 của {b['analysis']['unreadable']} mục. Bỏ qua {b['analysis']['unsafe_paths']} đường dẫn không an toàn. DB chưa rõ định dạng · {', '.join(Path(p).name for p in static['opaque_db']) or 'không thấy'}.",
        "", "[Chi tiết tĩnh](static.json) · [Tệp gốc](../base.json) · [Tệp Dev](../dev.json) · [SHA-256](../SHA256SUMS)", "",
        "## Các nhánh có bằng chứng trong mã", ""]
    for g in gaps:
        status={True:"khớp APK Dev",False:"source khác APK Dev",None:"chưa rõ bản cài"}[g["dev_apk_matches_source"]]
        lines.append(f"- {g['name']} · `{g['source']}:{g['line']}` · {status}.")
    return "\n".join(lines)+"\n"

def publish(stage,project,root,previous):
    c=read(stage/"capture.json")
    b=c["base"]
    stamp=datetime.fromisoformat(c["captured_utc"]).strftime("%Y%m%dT%H%M%S%fZ")
    ident=f"{stamp}_{b['versionName']}_{b['versionCode']}_{b['sha256']['base.apk'][:10]}"
    dest=root/ident
    if dest.exists():
        raise FileExistsError(dest)
    base,dev=read(stage/"base.json"),read(stage/"dev.json")
    sources=source_inventory(project)
    write(stage/"sources.json",sources)
    reports=stage/"reports"
    reports.mkdir()
    static=static_evidence(stage,base,dev,sources)
    write(reports/"static.json",static)
    diff=compare(dev,base,reports/"dev",old_label="Dev "+c["dev"]["versionName"],new_label=GAME+" "+b["versionName"])
    past=None
    if previous:
        verify(previous,indexes_only=True)
        for name,label in (("base","previous"),("dev","previous-dev"),("sources","previous-sources")):
            old=read(previous/(name+".json"))
            new={"base":base,"dev":dev,"sources":sources}[name]
            compare(old,new,reports/label,old_label=previous.name+" "+name,new_label=ident+" "+name)
            if name=="base":
                past=old
    else:
        (reports/"previous").mkdir()
        (reports/"previous/diff.md").write_text("# Mốc đầu tiên\n\nChưa có snapshot trước. Chưa thể kết luận thay đổi theo thời gian. Xem [Dev và bản gốc](../dev/diff.md).\n",encoding="utf8")
    version=b["versionName"]+" · "+ident
    features=generate(project,reports,version,base,dev,past,sources=sources)
    if sources!=source_inventory(project):
        raise RuntimeError("Source Dev thay đổi giữa hai lượt kiểm. Chạy lại để tránh trộn phiên bản.")
    manifest={"schema":1,"id":ident,"tool":tool_revision(),"previous":previous.name if previous else None,
              "capture":"capture.json","features":features,"comparison":diff,"source_files":len(sources)}
    write(stage/"manifest.json",manifest)
    (reports/"README.md").write_text(overview(stage,manifest,c,static),encoding="utf8")
    names=paths(stage)
    with (stage/"SHA256SUMS").open("x",encoding="utf8",newline="\n") as out:
        for name in sorted(names):
            out.write(digest(stage/name)+"  "+name+"\n")
    verify(stage)
    stage.rename(dest)
    event(root,"captured",dest)
    return dest
