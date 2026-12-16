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


def lookup(path,template=None,key=None,asset=None,category=None,name=None,module=None,limit=20):
    if not 1<=limit<=200:
        raise ValueError("limit must be 1..200")
    db=sqlite3.connect(path.resolve().as_uri()+"?mode=ro&immutable=1",uri=True)
    db.row_factory=sqlite3.Row
    try:
        where=[]
        values=[]
        for field,value in (("b.template_id",template),("b.key",key),("r.path",asset),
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
        if where:
            query+=" WHERE "+" AND ".join(where)
        rows=[]
        for record in db.execute(query+" ORDER BY r.path,r.layer,b.key LIMIT ?",(*values,limit)):
            row=dict(record)
            row["links"]=[dict(r) for r in db.execute(
                "SELECT target,kind,detail FROM links WHERE parent=? ORDER BY kind,target,detail",(row["path"],))]
            row["issues"]=[dict(r) for r in db.execute(
                "SELECT reason,detail FROM issues WHERE path=? ORDER BY reason,detail",(row["path"],))]
            rows.append(row)
        return {"metadata":dict(db.execute("SELECT * FROM metadata")),"matches":rows}
    finally:
        db.close()
