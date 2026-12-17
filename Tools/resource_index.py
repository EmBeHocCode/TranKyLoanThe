"""Private asset library for content.py. Never imports player or session data."""
import csv
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import sqlite3
import struct
import sys
import zlib


def files(root):
    """Read directory entries once. Do not follow links out of an approved tree."""
    if not root.is_dir():
        return
    def failed(error):
        raise error
    for current, dirs, names in os.walk(root, onerror=failed):
        parent = Path(current)
        for name in sorted(dirs + names):
            child = parent / name
            if child.is_symlink() or getattr(child, "is_junction", lambda: False)():
                raise ValueError("linked asset: " + str(child))
        for name in sorted(names):
            path = parent / name
            yield path.relative_to(root).as_posix(), path


def safe(name):
    p = PurePosixPath(name)
    return bool(name and not p.is_absolute() and ".." not in p.parts and ":" not in name
                and "\\" not in name and p.as_posix() == name and name != ".")


def inspect(path, raw, png):
    if not raw:
        return "empty", None, None, "empty"
    if raw.startswith(b"\xfe"*4):
        return "FEFEFEFE", None, None, "opaque"
    if raw.startswith(b"\x89PNG\r\n\x1a\n"):
        w, h = png(raw)
        return "PNG", w, h, "png_checked" if path.lower().endswith(".png") else "extension_mismatch"
    if path.lower().endswith(".png"):
        return "unknown", None, None, "extension_mismatch"
    if raw[44:48] == b"PVR!" or raw[:4] == b"PVR\x03":
        h, w = struct.unpack_from("<II", raw, 4 if raw[44:48] == b"PVR!" else 24)
        return "PVR", w, h, "header_only"
    for prefix, fmt in ((b"CCZ!","CCZ"),(b"\xff\xd8\xff","JPEG"),(b"SQLite format 3","SQLite3"),
                        (b"ID3","ID3"),(b"OggS","OGG"),(b"RIFF","RIFF"),(b"<?xml","XML")):
        if raw.startswith(prefix):
            return fmt, None, None, "header_only"
    if raw[:1] == b"\xff" and len(raw)>1 and raw[1]&224 == 224:
        return "MPEG audio candidate", None, None, "header_only"
    if path.endswith(".json"):
        json.loads(raw)
        return "JSON", None, None, "parsed"
    return "unknown", None, None, "unverified"


def hud_mapping(source, version):
    """Project only reviewed fields from MenuButtonDto, MainMenuBtn and OpenFuncTipsBtn."""
    def unique(pairs):
        obj=dict(pairs)
        if len(obj)!=len(pairs):
            raise ValueError("duplicate HUD input field")
        return obj
    data=json.loads(source.read_text(encoding="utf-8-sig"),object_pairs_hook=unique)
    if data.get("version")!=version:
        raise ValueError("HUD baseline mismatch")
    def records(table):
        rows={}
        for row in data[table]:
            number=row["id"]
            if type(number) is not int or number<1 or number in rows:
                raise ValueError("invalid or duplicate "+table+" ID")
            rows[number]=row
        if not rows:
            raise ValueError("empty "+table)
        return rows
    def identifier(value):
        if not isinstance(value,str) or not re.fullmatch(r"[A-Za-z0-9_-]{1,128}",value):
            raise ValueError("invalid HUD identifier")
        return value
    def image(value):
        if not value.endswith(".png"):
            raise ValueError("expected HUD PNG")
        return identifier(value[:-4])+".png"
    nodes=records("function_node")
    # Same numeric projection and property order as ConfigCatalog.ImportUnlocks.
    def optional(row,key):
        raw=row.get(key)
        if raw is None or not str(raw).strip():
            return None
        if not re.fullmatch("[0-9]+",str(raw).strip()) or int(raw)>2147483647:
            raise ValueError("invalid HUD gate")
        return int(raw)
    rules=[dict(Id=node,Level=optional(row,"require_lv"),Stage=optional(row,"require_strongh_id"),
                Vip=optional(row,"vip")) for node,row in sorted(nodes.items())]
    encoded=json.dumps(dict(Build=version,Nodes=rules),separators=(",",":")).encode()
    unlock_revision=hashlib.sha256(encoded).hexdigest()
    result={}
    for node,row in nodes.items():
        if row.get("icon_open"):
            icon=identifier(row["icon_open"])
            result[f"unlock:{node}"]=dict(node=node,name=icon,paths=["gameImage/icon/achieve/"+icon+".png"])
    for group,row in records("function_button").items():
        count=str(row["button_number"])
        if not re.fullmatch(r"[1-9][0-9]{0,2}",count) or int(count)>len(row):
            raise ValueError("invalid HUD button count")
        for slot in range(1,int(count)+1):
            key=f"button:{group}/{slot}"
            fields=row.get("button_"+str(slot),"").split(",")
            if len(fields)!=7 or not all(re.fullmatch(r"[0-9]+",fields[i]) for i in (3,6)):
                raise ValueError("invalid "+key)
            node=int(fields[3])
            if node and node not in nodes:
                raise ValueError("unknown node for "+key)
            parts=fields[0].split("|")
            paths=[]
            if len(parts)==1:
                paths.append("jsonUI/publicSource/main_button/"+image(parts[0]))
            else:
                if len(parts) not in (8,9) or not all(re.fullmatch(r"-?[0-9]+(?:\.[0-9]+)?",v) for v in parts[2:]):
                    raise ValueError("invalid animation for "+key)
                motion=identifier(parts[0])
                paths.extend("ArmatureRes/main/"+motion+"."+ext for ext in ("xmlb","plistb","pvr.ccz"))
                # Numeric label selectors have no verified filename. Never invent a PNG.
                if not re.fullmatch("[0-9]+",parts[1]):
                    paths.append("jsonUI/uiSource/main/word/"+image(parts[1]))
            result[key]=dict(node=node,name=identifier(fields[2]),level=int(fields[6]),paths=paths,
                             unresolvedLabel=len(parts)>1 and len(paths)==3)
    return {"version":version,"unlockRevision":unlock_revision,"entries":result}


def hud_revision(mapping):
    return hashlib.sha256(json.dumps(mapping,sort_keys=True,separators=(",",":")).encode()).hexdigest()


def packaged_hud(archive, png):
    """Return byte-level packaging evidence only. Never claim native rendering."""
    if "assets/hud.json" not in archive.namelist():
        return None,{}
    doc=json.loads(archive.read("assets/hud.json"))
    mapping=doc["mapping"]
    if doc["revision"]!=hud_revision(mapping):
        raise ValueError("HUD mapping revision mismatch")
    checked={}
    states={}
    for key,entry in mapping["entries"].items():
        if not entry["paths"]:
            raise ValueError("empty HUD binding")
        for path in entry["paths"]:
            if path in checked:
                continue
            if not safe(path):
                raise ValueError("invalid packaged HUD reference")
            data=archive.read("assets/res/"+path)
            if not data:
                raise ValueError("empty HUD asset "+path)
            if path.endswith(".png"):
                png(data)
            checked[path]=data.startswith(b"\xfe"*4)
        states[key]=("LABEL_UNRESOLVED" if entry.get("unresolvedLabel") else
                     "OPAQUE_DEPENDENCY" if any(checked[p] for p in entry["paths"]) else
                     "ANIMATION_PACKAGED" if len(entry["paths"])>1 else "PNG_CHECKED")
    return doc,states


def idle_dependencies(motion,key,idle):
    """Trace explicit child movement names only. Empty selectors depend on native state."""
    arms={a["name"]:{b["name"]:b["displays"] for b in a["bones"]} for a in motion["armatures"]}
    clips={(a["name"],m["name"]):m for a in motion.get("animations",[]) for m in a["movements"]}
    columns=motion["frame_columns"]
    index=columns.index("display_index")
    selector=columns.index("extra_string") if "extra_string" in columns else None
    direct,nested,implicit,unresolved=set(),set(),set(),set()
    queue=[(key,idle)]
    seen={(key,"STAND")}
    while queue:
        arm,clip=queue.pop()
        for track in clip["tracks"]:
            choices=arms[arm][track["bone"]]
            for frame in track["frames"]:
                slot=frame[index]
                if slot<0:
                    continue
                if slot>=len(choices):
                    unresolved.add(f'{arm}/{track["bone"]}#{slot}')
                    continue
                display=choices[slot]
                name=display["name"]
                if display["type"]==0:
                    (direct if clip is idle else nested).add(name)
                elif display["type"]==1:
                    child=frame[selector] if selector is not None else ""
                    if not child:
                        implicit.add(name)
                    elif name not in arms or (name,child) not in clips:
                        unresolved.add(name+"/"+child)
                    elif (name,child) not in seen:
                        seen.add((name,child))
                        queue.append((name,clips[name,child]))
                else:
                    unresolved.add(f'{arm}/{name}:type{display["type"]}')
    return direct,nested,dict(childClips=len(seen)-1,implicitChildren=sorted(implicit),
                              unresolvedSelectors=sorted(unresolved))


def unresolved_frames(motion,key,idle,frames,details=None):
    # Both literal ".png" and exported ".png.png" keys occur in a single atlas.
    # Resolve each texture separately. Never rename a frame or guess by basename.
    missing=set()
    names={t["name"] for t in motion["textures"]}
    aliases=set()
    for name in sorted(names):
        # If both "x" and "x.png" are declared, the former already requires
        # x.png. A second pivot must not silently reuse that same frame.
        literal=name.endswith(".png") and name in frames and name[:-4] not in names
        appended=name+".png" in frames
        if literal and appended:
            raise ValueError("ambiguous texture frame")
        if literal:
            aliases.add(name)
        if not (literal or appended):
            missing.add(name)
    direct,nested,trace=idle_dependencies(motion,key,idle)
    missing.update((direct|nested)-names)
    if details is not None:
        details.update(trace,literalFrames=sorted(aliases))
    if not missing and not trace["unresolvedSelectors"]:
        return
    # The runtime may preload every display, including nested armatures. Absence
    # from the root STAND tracks is insufficient to approve a partial atlas.
    root=next(a for a in motion["armatures"] if a["name"]==key)
    markers={bone["name"] for bone in root["bones"] if bone["name"] in ("mode_head","mode_body","mode_bullet")}
    return {"reason":"missing texture frame" if missing else "unresolved idle selector",
            "missing":sorted(missing),"directIdle":sorted(direct & missing),
            "nestedIdle":sorted(nested & missing),"alsoUsedAsBone":sorted(missing & markers),**trace}


def motion_paths(key):
    if not isinstance(key,str) or not re.fullmatch(r"[A-Za-z0-9_-]{1,96}",key):
        raise ValueError("invalid hero motion key")
    return [f"ArmatureRes/hero/{key}.{ext}" for ext in ("xmlb","plistb","pvr.ccz")]


def motion_digest(key,read):
    # Bind the paths and individual digests in a fixed order, preserving original bytes.
    digest=hashlib.sha256()
    for path in motion_paths(key):
        digest.update(path.encode("ascii")+b"\0"+hashlib.sha256(read(path)).digest())
    return digest.hexdigest()


def hero_models(raw, metadata, requested=None):
    """Validate the idle clip and its original atlas before exposing a motion key to Lua."""
    folder="ArmatureRes/hero/"
    accepted, pending={},{}
    for source in sorted((raw/folder).glob("*.xmlb")):
        key=source.stem
        if requested is not None and key not in requested:
            continue
        if not re.fullmatch(r"[a-zA-Z0-9_-]+",key):
            raise ValueError("invalid hero motion key")
        base=folder+key
        try:
            motion=json.loads((metadata/(base+".xmlb.json")).read_bytes())
            atlas=json.loads((metadata/(base+".plistb.json")).read_bytes())
            if atlas["texture"]!=key+".pvr.ccz":
                raise ValueError("atlas texture mismatch")
            if not any(a["name"]==key for a in motion["armatures"]):
                raise ValueError("no matching armature")
            idle=[m for a in motion["animations"] if a["name"]==key
                  for m in a["movements"] if m["name"]=="STAND" and m["duration"]>0 and m["tracks"]]
            if len(idle)!=1:
                raise ValueError("no unique STAND")
            frames={f["name"] for f in atlas["frames"]}
            if not frames or len(frames)!=len(atlas["frames"]):
                raise ValueError("empty or duplicate frames")
            details={}
            missing=unresolved_frames(motion,key,idle[0],frames,details)
            if missing:
                pending[key]=missing
                continue
            with (raw/(base+".pvr.ccz")).open("rb") as stream:
                header=stream.read(4096)
            if header[:4]!=b"CCZ!":
                raise ValueError("unsupported texture")
            pvr=zlib.decompressobj().decompress(header[16:],52)
            if pvr[44:48]==b"PVR!":
                height,width=struct.unpack_from("<II",pvr,4)
            elif pvr[:4]==b"PVR\x03":
                height,width=struct.unpack_from("<II",pvr,24)
            else:
                raise ValueError("missing PVR header")
            for frame in atlas["frames"]:
                x,y=frame["xy"]
                w,h=frame["trim_size"]
                if frame["rotated"]:
                    w,h=h,w
                if min(x,y)<0 or min(w,h)<=0 or x+w>width or y+h>height:
                    raise ValueError("frame outside texture")
            if not (raw/(base+".plistb")).stat().st_size or not source.stat().st_size:
                raise ValueError("empty hero stream")
            accepted[key]={"frames":len(frames),"idleDuration":idle[0]["duration"],
                           "width":width,"height":height,**details}
        except (OSError,KeyError,IndexError,TypeError,ValueError,zlib.error,struct.error) as error:
            pending[key]={"reason":str(error) if type(error) is ValueError else type(error).__name__}
    if requested is None and not {"nanzhu","nvzhu"}<=accepted.keys():
        raise ValueError("starter armature not verified")
    return accepted,pending


def build_index(target, root, local, sources, pack, revision, category, png, checked_plist):
    # Share the same folder mapping and resolver used by the gameplay builder.
    sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"Client/Tooling"))
    try:
        from ui_preview import PreviewCatalog, dependencies
        from build import ATLAS_FOLDERS
    finally:
        sys.path.pop(0)
    raw = root/sources["referenceResources"]
    exported = root/sources["processedResources"]
    layouts = root/sources["processedLayouts"]
    metadata = root/sources["processedMetadata"]
    inventory = root/sources["resourceInventory"]
    if not raw.is_dir() or not inventory.is_file():
        raise ValueError("reference tree and prior decode inventory required")
    with inventory.open(encoding="utf-8-sig",newline="") as stream:
        baseline = {}
        for row in csv.DictReader(stream):
            name = row["path"]
            if not safe(name) or name in baseline or not re.fullmatch("[a-f0-9]{64}",row["source_sha256"]):
                raise ValueError("invalid reference inventory: "+name)
            baseline[name] = row
    layers = {"baseline":dict(files(raw)), "processed":dict(files(exported)), "local":dict(files(local))}
    if not baseline or not layers["baseline"]:
        raise ValueError("empty reference")
    if any(target.resolve().is_relative_to(p.resolve()) for p in (root,local)):
        raise ValueError("index must be outside asset trees")
    with target.open("xb"):
        pass
    db = sqlite3.connect(target)
    try:
        db.executescript("""
            BEGIN;
            CREATE TABLE metadata(key TEXT PRIMARY KEY, value TEXT);
            CREATE TABLE resources(layer TEXT,path TEXT,category TEXT,name TEXT,format TEXT,bytes INTEGER,
                sha256 TEXT,width INTEGER,height INTEGER,status TEXT,source_status TEXT,
                PRIMARY KEY(layer,path)) WITHOUT ROWID;
            CREATE TABLE links(parent TEXT,target TEXT,kind TEXT,detail TEXT,PRIMARY KEY(parent,target,kind,detail)) WITHOUT ROWID;
            CREATE TABLE bindings(kind TEXT,template_id INTEGER,key TEXT UNIQUE,name TEXT,path TEXT,sha256 TEXT,
                PRIMARY KEY(kind,template_id));
            CREATE TABLE issues(path TEXT,reason TEXT,detail TEXT);
            CREATE INDEX by_path ON resources(path);
            CREATE INDEX by_category ON resources(category);
            CREATE INDEX by_digest ON resources(sha256);
            CREATE INDEX by_target ON links(target);
            CREATE INDEX by_binding ON bindings(path);
            CREATE INDEX by_issue ON issues(path);
        """)
        def issue(path,reason,detail=""):
            db.execute("INSERT INTO issues VALUES(?,?,?)",(path,reason,str(detail)[:512]))
        def link(path,target,kind,detail=""):
            if not safe(target):
                issue(path,"invalid_reference",target)
                return
            db.execute("INSERT OR IGNORE INTO links VALUES(?,?,?,?)",(path,target,kind,detail))
        for layer,paths in layers.items():
            for path,file in sorted(paths.items()):
                if not safe(path):
                    raise ValueError("invalid asset path")
                size = file.stat().st_size
                w = h = digest = source_status = None
                row = baseline.get(path) if layer=="baseline" else None
                fmt,status = "unknown","unverified"
                if row and int(row["source_bytes"]) == size:
                    # Never describe an imported SHA as a fresh byte verification.
                    digest,fmt = row["source_sha256"],row["signature"]
                    source_status = row["status"]
                    status = "opaque" if fmt=="FEFEFEFE" else "indexed" if size else "empty"
                    w,h = (int(float(row[k])) if row[k] else None for k in ("width","height"))
                else:
                    if layer=="baseline":
                        issue(path,"size_changed" if row else "not_in_prior_inventory")
                    try:
                        buf = file.read_bytes()
                        digest = hashlib.sha256(buf).hexdigest()
                        fmt,w,h,status = inspect(path,buf,png)
                    except (OSError,ValueError,struct.error,zlib.error) as error:
                        status = "inspection_failed"
                        issue(path,layer+" inspection_failed",error)
                if status in ("empty","extension_mismatch"):
                    issue(path,status,layer)
                db.execute("INSERT INTO resources VALUES(?,?,?,?,?,?,?,?,?,?,?)",
                    (layer,path,category(path),file.name,fmt,size,digest,w,h,status,source_status))
        for path in sorted(baseline.keys()-layers["baseline"].keys()):
            issue(path,"missing_baseline")
        for path in layers["local"].keys() & (layers["baseline"].keys() | layers["processed"].keys()):
            issue(path,"local_shadow")
        preview = PreviewCatalog(raw,exported,layouts,ATLAS_FOLDERS)
        for path,row in baseline.items():
            for output in filter(None,row["outputs"].split("|")):
                prefix=sources["processedResources"].rstrip("/")+"/"
                if output.startswith(prefix):
                    target_name=output[len(prefix):]
                    if target_name not in layers["processed"]:
                        issue(path,"missing_processed",target_name)
                    link(path,target_name,"export")
            parent=PurePosixPath(path).parent
            try:
                if path.endswith(".pb"):
                    obj=json.loads((layouts/(path+".json")).read_bytes())
                    for kind,ref in dependencies(obj):
                        matches,reason=preview.resolve(kind,ref)
                        if reason:
                            issue(path,"layout_"+reason,ref)
                        for dep in matches:
                            link(path,dep,"widget",ref)
                elif path.endswith(".plistb"):
                    meta=metadata/(path+".json")
                    obj=json.loads(meta.read_bytes())
                    link(path,str(parent/obj["texture"]),"atlas",str(len(obj["frames"])))
                elif path.endswith(".plist") and row["signature"]!="FEFEFEFE":
                    dep,info=checked_plist(path,(raw/path).read_bytes())
                    link(path,dep,"atlas",str(len(info["frames"])))
                elif path.endswith(".xmlb"):
                    link(path,path[:-5]+".plistb","armature_candidate")
                elif path.endswith(".atlas"):
                    atlas=layers["processed"].get(path)
                    if not atlas and row["signature"]!="FEFEFEFE":
                        atlas=raw/path
                    if atlas:
                        pages=[line.strip() for line in atlas.read_text(encoding="utf-8-sig").splitlines()
                               if line.strip().lower().endswith((".png",".pvr.ccz",".jpg"))]
                        if not pages:
                            issue(path,"unknown_atlas_pages")
                        for page in pages:
                            link(path,str(parent/page),"spine_page")
                    else:
                        issue(path,"opaque_atlas")
            except (OSError,ValueError,KeyError,TypeError,AttributeError,struct.error) as error:
                issue(path,"dependency_unverified",error)
        db.execute("""INSERT INTO issues SELECT DISTINCT parent,'missing_'||kind,target FROM links
                      WHERE NOT EXISTS (SELECT 1 FROM resources r WHERE r.path=links.target)""")
        db.execute("""INSERT INTO issues SELECT DISTINCT parent,'opaque_'||kind,target FROM links
                      JOIN resources r ON r.path=target AND r.layer='baseline' AND r.status='opaque'
                      WHERE kind IN ('atlas','spine_page') AND NOT EXISTS
                      (SELECT 1 FROM resources e WHERE e.layer='processed' AND e.path=target)""")
        db.execute("""INSERT INTO issues SELECT min(path),'case_collision',max(path)
                      FROM resources GROUP BY lower(path) HAVING count(DISTINCT path)>1""")
        for t in (pack or {}).get("templates",[]):
            db.execute("INSERT INTO bindings VALUES(?,?,?,?,?,?)",
                       tuple(t[k] for k in ("kind","templateId","key","name","path","sha256")))
            if not db.execute("SELECT 1 FROM resources WHERE path=? AND sha256=? AND layer IN ('processed','local')",
                              (t["path"],t["sha256"])).fetchone():
                raise ValueError("template mismatch "+t["key"])
            if "motionKey" in t:
                key=t["motionKey"]
                if motion_digest(key,lambda path:layers["baseline"][path].read_bytes())!=t["motionSha256"]:
                    raise ValueError("motion mismatch "+key)
                for path in motion_paths(key):
                    link(t["path"],path,"hero_motion",t["key"])
        db.execute("""CREATE VIEW duplicate_streams AS SELECT sha256,count(*) AS copies FROM resources
                      WHERE bytes>0 AND sha256 IS NOT NULL GROUP BY sha256 HAVING count(*)>1""")
        fingerprint=hashlib.sha256()
        for query in ("SELECT * FROM resources ORDER BY layer,path","SELECT * FROM links ORDER BY parent,target,kind,detail",
                      "SELECT * FROM bindings ORDER BY key"):
            for record in db.execute(query):
                fingerprint.update(json.dumps(record,separators=(",",":")).encode()+b"\n")
        db.executemany("INSERT INTO metadata VALUES(?,?)",[
            ("baseline",sources["baselineVersion"]),("content_revision",revision),
            ("content_origin",(pack or {}).get("origin")),("library_revision",fingerprint.hexdigest()),
            ("inventory_sha256",hashlib.sha256(inventory.read_bytes()).hexdigest())])
        if db.execute("PRAGMA integrity_check").fetchall()!=[("ok",)]:
            raise ValueError("index integrity")
        db.commit()
        print(json.dumps({"revision":fingerprint.hexdigest(),"layers":{k:len(v) for k,v in layers.items()},
              "links":db.execute("SELECT count(*) FROM links").fetchone()[0],
              "issues":dict(db.execute("SELECT reason,count(*) FROM issues GROUP BY reason"))}))
    finally:
        db.close()


def atlas_gaps(path, raw, version, checked_plist, layout=None):
    """Read only indexed UI gaps. A validated rectangle says nothing about native texture decoding."""
    from contextlib import closing
    from functools import lru_cache
    from collections import Counter
    import plistlib
    from xml.parsers.expat import ExpatError

    if layout is not None and (not safe(layout) or not layout.endswith(".pb")):
        raise ValueError("expected relative layout path")
    with closing(sqlite3.connect(path.resolve().as_uri()+"?mode=ro&immutable=1",uri=True)) as db:
        meta=dict(db.execute("SELECT * FROM metadata"))
        if meta["baseline"]!=version:
            raise ValueError("index baseline mismatch")
        if layout and not db.execute("SELECT 1 FROM resources WHERE layer='baseline' AND path=?",(layout,)).fetchone():
            raise ValueError("layout absent from index")

        @lru_cache(maxsize=None)
        def package(name):
            indexed=db.execute("SELECT sha256,status FROM resources WHERE path=? AND layer='baseline'",(name,)).fetchone()
            if indexed is None:
                return None
            file=raw/name
            if not file.resolve().is_relative_to(raw.resolve()) or file.is_symlink():
                raise ValueError("external atlas")
            data=file.read_bytes()
            if hashlib.sha256(data).hexdigest()!=indexed[0]:
                raise ValueError("changed metadata")
            texture,info=checked_plist(name,data)
            if not db.execute("SELECT 1 FROM links WHERE parent=? AND kind='atlas' AND target=?",(name,texture)).fetchone():
                raise ValueError("atlas dependency differs from index")
            rows=db.execute("SELECT layer,status,sha256 FROM resources WHERE path=? ORDER BY layer",(texture,))
            states={layer:dict(status=status,sha256=sha) for layer,status,sha in rows}
            return texture,info,states,indexed[0]

        results=[]
        query="""SELECT DISTINCT path,detail FROM issues WHERE reason='layout_unresolved_file_or_frame'
                 AND (? IS NULL OR path=?) ORDER BY path,detail"""
        for parent,ref in db.execute(query,(layout,layout)):
            record=dict(layout=parent,reference=ref,status="unresolved")
            results.append(record)
            match=re.fullmatch(r"(?:jsonUI/)?uiSource/([A-Za-z0-9_-]+)/([A-Za-z0-9_.-]+[.]png)",ref)
            if not match:
                continue
            folder,frame=match.groups()
            candidates=[]
            for prefix in ("","UI_"):
                name="jsonUI/uiSourcePkg/"+prefix+folder+".plist"
                try:
                    result=package(name)
                except (ValueError,TypeError,KeyError,OSError,AttributeError,plistlib.InvalidFileException,ExpatError):
                    record.update(status="metadata_unverified",plist=name)
                    break
                if result and frame in result[1]["frames"]:
                    texture,info,states,sha=result
                    candidates.append(dict(plist=name,plistSha256=sha,texture=texture,indexedLayers=states,
                                           atlasSize=info["size"],frame=frame,geometry=info["frames"][frame]))
            else:
                if len(candidates)>1:
                    record.update(status="ambiguous",candidates=[c["plist"] for c in candidates])
                elif candidates:
                    record.update(candidates[0])
                    layers=record["indexedLayers"]
                    record["status"]=("frame_texture_missing" if not layers else
                        "frame_texture_opaque" if all(r["status"]=="opaque" for r in layers.values()) else
                        "frame_texture_unverified")
        return dict(baseline=version,libraryRevision=meta["library_revision"],runtimeVerified=False,
                    counts=dict(Counter(r["status"] for r in results)),matches=results)


def lookup(path,template=None,key=None,asset=None,category=None,name=None,module=None,limit=20,hud=None):
    if not 1<=limit<=200:
        raise ValueError("limit must be 1..200")
    db=sqlite3.connect(path.resolve().as_uri()+"?mode=ro&immutable=1",uri=True)
    db.row_factory=sqlite3.Row
    try:
        metadata=dict(db.execute("SELECT * FROM metadata"))
        if hud is not None:
            if metadata["baseline"]!=hud["version"]:
                raise ValueError("HUD/index baseline mismatch")
            metadata["hud_revision"]=hud_revision(hud)
            # In-memory join only. A button slot is not an item or hero template.
            db.execute("CREATE TEMP TABLE hud_refs(key TEXT,node INTEGER,name TEXT,path TEXT,unresolved INTEGER)")
            db.executemany("INSERT INTO hud_refs VALUES(?,?,?,?,?)",(
                (k,v["node"],v["name"],p,v.get("unresolvedLabel",False))
                for k,v in hud["entries"].items() for p in v["paths"]))
            if template is not None or module is not None:
                raise ValueError("HUD references are not gameplay templates")
        where=[]
        values=[]
        for field,value in (("b.template_id",template),("b.key",key),("b.path" if hud is not None else "r.path",asset),
                            ("r.category",category),("b.kind",module)):
            if value is not None:
                where.append(field+"=?")
                values.append(value)
        if name:
            where.append("(instr(lower(r.name),lower(?))>0 OR instr(lower(b.name),lower(?))>0)")
            values.extend([name,name])
        query="""SELECT r.*,b.kind,b.template_id,b.key,b.name AS template_name
                 FROM resources r LEFT JOIN bindings b ON r.path=b.path AND r.sha256=b.sha256
                 AND r.layer IN ('processed','local')"""
        if hud is not None:
            query="""SELECT r.*,b.path AS reference_path,b.key,b.node,b.name AS route_or_icon,b.unresolved
                     FROM hud_refs b LEFT JOIN resources r ON r.path=b.path AND r.layer=CASE WHEN
                     EXISTS(SELECT 1 FROM resources x WHERE x.layer='processed' AND x.path=b.path)
                     THEN 'processed' ELSE 'baseline' END"""
        if where:
            query+=" WHERE "+" AND ".join(where)
        rows=[]
        for record in db.execute(query+" ORDER BY r.path,r.layer,b.key LIMIT ?",(*values,limit)):
            row=dict(record)
            if hud is not None and row["path"] is None:
                row.update(path=row["reference_path"],status="missing")
            row["links"]=[dict(r) for r in db.execute(
                "SELECT target,kind,detail FROM links WHERE parent=? ORDER BY kind,target,detail",(row["path"],))]
            row["issues"]=[dict(r) for r in db.execute(
                "SELECT reason,detail FROM issues WHERE path=? ORDER BY reason,detail",(row["path"],))]
            rows.append(row)
        return {"metadata":metadata,"matches":rows}
    finally:
        db.close()


def validate_index(path, *, strict=False):
    """Validate an asset index without touching the source asset trees.

    The index deliberately records unresolved, opaque and unsupported resources
    as evidence.  They are returned in ``issues`` instead of being promoted to
    a ready state.  ``strict`` is for release gates and raises when any such
    issue exists.  This checks the manifest itself, including SQLite integrity,
    digest shape, safe paths and link targets.  It cannot prove native rendering
    or re-hash source bytes that are not supplied to this read-only call.
    """
    from contextlib import closing

    path = Path(path).resolve(strict=True)
    if not path.is_file() or path.suffix.lower() not in (".db", ".sqlite", ".sqlite3"):
        raise ValueError("asset index must be a SQLite file")
    required = {"metadata", "resources", "links", "bindings", "issues"}
    with closing(sqlite3.connect(path.as_uri() + "?mode=ro&immutable=1", uri=True)) as db:
        db.row_factory = sqlite3.Row
        integrity = db.execute("PRAGMA integrity_check").fetchone()[0]
        if integrity != "ok":
            raise ValueError("asset index integrity check failed")
        tables = {r[0] for r in db.execute(
            "SELECT name FROM sqlite_master WHERE type='table'")}
        missing = sorted(required - tables)
        if missing:
            raise ValueError("asset index missing tables: " + ", ".join(missing))
        metadata = dict(db.execute("SELECT key,value FROM metadata"))
        absent_meta = sorted(k for k in ("baseline", "library_revision")
                             if not metadata.get(k))
        violations = ["missing_metadata:" + k for k in absent_meta]
        valid_layers = {"baseline", "processed", "local"}
        resource_paths = set()
        rows = db.execute(
            "SELECT layer,path,bytes,sha256,status FROM resources ORDER BY layer,path")
        resources = 0
        for layer, item, size, digest, status in rows:
            resources += 1
            if layer not in valid_layers:
                violations.append("invalid_layer:" + str(layer))
            if not safe(item):
                violations.append("unsafe_resource_path:" + str(item))
            resource_paths.add(item)
            if type(size) is not int or size < 0:
                violations.append("invalid_size:" + str(item))
            if digest is not None and not re.fullmatch(r"[0-9a-f]{64}", digest):
                violations.append("invalid_sha256:" + str(item))
            if status not in {"indexed", "opaque", "empty", "unverified",
                              "inspection_failed", "header_only", "parsed",
                              "png_checked", "extension_mismatch"}:
                violations.append("unsupported_status:" + str(item))
        link_count = 0
        for parent, target, kind, detail in db.execute(
                "SELECT parent,target,kind,detail FROM links ORDER BY parent,target,kind,detail"):
            link_count += 1
            if not safe(parent) or not safe(target):
                violations.append("unsafe_link:" + str(parent))
            if parent not in resource_paths:
                violations.append("missing_link_parent:" + str(parent))
            if target not in resource_paths:
                violations.append("missing_link_target:" + str(target))
        issue_counts = dict(db.execute(
            "SELECT reason,count(*) FROM issues GROUP BY reason ORDER BY reason"))
        has_duplicate_view = db.execute(
            "SELECT 1 FROM sqlite_master WHERE type='view' AND name='duplicate_streams'"
        ).fetchone()
        duplicate_streams = dict(db.execute(
            ("SELECT sha256,copies FROM duplicate_streams ORDER BY sha256" if has_duplicate_view
             else "SELECT sha256,count(*) FROM resources WHERE bytes>0 AND sha256 IS NOT NULL "
                  "GROUP BY sha256 HAVING count(*)>1 ORDER BY sha256")))
        result = {"ok": not violations and not issue_counts,
                  "structurallyValid": not violations,
                  "runtimeVerified": False,
                  "metadata": metadata,
                  "counts": {"resources": resources, "links": link_count,
                             "issues": sum(issue_counts.values()),
                             "duplicates": sum(duplicate_streams.values())},
                  "issues": issue_counts,
                  "duplicates": duplicate_streams,
                  "violations": sorted(set(violations))}
        if strict and not result["ok"]:
            problems = result["violations"] + ["issue:" + k for k in issue_counts]
            raise ValueError("asset index is not release-ready: " + ", ".join(problems[:8]))
        return result
