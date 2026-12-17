"""Compile local content to a deterministic catalog. No SQL input is executed."""
import argparse
import csv
import hashlib
import json
import math
import os
import plistlib
from pathlib import Path
import re
import sqlite3
import struct
import zipfile
import zlib

ROOT = Path(__file__).resolve().parents[1]
SOURCES = json.loads((ROOT / "Resources/sources.json").read_text(encoding="utf8"))
SPECS = {
    "item": ("item_normal", "item_normal", "bagType", 6, ("item",)),
    "hero": ("hero", "hero", "prototypeId", 2147483647, ("hero",)),
    "equipment": ("item", "item_arm", "equipType", 4, ("EquipSmall", "ArmSmall")),
}
COLUMNS = ["version", "origin", "kind", "templateId", "name", "quality", "key", "path",
           "prototypeId", "bagType", "equipType", "display", "motionKey", "modelDisplay"]


def root():
    configured = os.environ.get("TRANKY_ASSET_ROOT")
    local = ROOT / "Resources/Baseline"
    # Match Scripts/Common.ps1 even when called from another working directory.
    path = Path(configured or (local if local.is_dir() else SOURCES["assetRoot"]))
    if os.name != "nt" and re.match(r"^[A-Za-z]:[/\\]", str(path)):
        path = Path("/mnt") / str(path)[0].lower() / str(path)[3:].replace("\\", "/")
    return (ROOT / path).resolve()


def require(ok, text):
    if not ok:
        raise ValueError(text)


def canonical(value):
    return json.dumps(value, ensure_ascii=False, allow_nan=False, sort_keys=True, separators=(",", ":"))


def unique(pairs):
    result = dict(pairs)
    require(len(pairs) == len(result), "duplicate JSON property")
    return result


# Names in the reviewed gameplay document and their heads in active_config.
RULE_HEADS = {
    "defaultFashion":"default_fashion", "wardrobe":"wardrobe", "fashionStrength":"fashion_strength", "brightBook":"bright_book", "bags":"bags", "campaign":"campaign", "campaignOpponents":"campaign_opponents",
    "battleSkills":"battle_skills", "directUse":"direct_use", "itemSales":"item_sales",
    "growth":"growth", "evolution":"evolution", "attributes":"attributes",
    "equipment":"equipment", "reinforcement":"reinforcement", "refinement":"refinement",
    "levels":"hero_exp", "fragments":"fragments", "recruitment":"recruitment"
}
RULE_DEPENDENCIES = {"fashionStrength":"wardrobe", "brightBook":"wardrobe", "battleBuffs":"battleSkills", "battleDamage":"battleSkills", "battleGrid":"battleDamage",
                     "battleHeroes":"battleSkills",
                     "oneClickBoxes":"directUse", "fragmentGroups":"fragments"}


def bright_book(index,number,outfits):
    """Use reader IDs and ordered numeric effects, never display text or packed columns."""
    tabs=index("bright_book_tab")
    maps=index("bright_book_map")
    attrs=index("bright_book_attr")
    dress=index("bright_book_gift")
    gifts=index("herogift")
    def pairs(text):
        values=[]
        for encoded in text.split(",") if text else []:
            fields=encoded.split("|")
            require(len(fields)==2, "invalid book pair")
            values.append(list(map(number,fields)))
        return values
    def effect(record,key):
        values=pairs(record.get(key))
        require(values,"missing book effect")
        return values
    pages=[]
    require(sorted(tabs)==list(range(1,len(tabs)+1)), "book tab sequence")
    for key,row in sorted(tabs.items()):
        minimum=row.get("gift2_num","")
        required=0 if minimum=="0" else number(minimum)
        talents=[]
        for need,ref in pairs(row.get("gift_id")):
            gift=gifts.get(ref)
            require(gift and gift.get("gift_type") and "attri_ids" in gift,"missing book talent")
            talents.append(dict(affixes=pairs(gift["attri_ids"]),id=ref,lines=need))
        special=[]
        for need,ref in pairs(row.get("dresshero_gift")):
            require(ref in dress,"missing book skill")
            special.append(dict(anger=effect(dress[ref],"anger_init"),attack=effect(dress[ref],"attack_init"),
                                id=ref,lines=need))
        require(len(special) in (0,2) and talents,"incomplete book talents")
        pages.append(dict(gifts=talents,id=key,minimumQuality=number(row.get("low_quality")),
                          requiredGifts=required,special=special))
    cells=[]
    for key,row in sorted(maps.items()):
        page=number(row.get("book_id"))
        attr=number(row.get("attr"))
        require(page in tabs and attr in attrs and number(attrs[attr].get("book_id"))==page,
                "book affix owner mismatch")
        require(row.get("type") in ("1","2"),"unknown book cell kind")
        line=row["type"]=="2"
        links=list(map(number,row.get("line_link_square","").split(","))) if line else []
        if line:
            require(len(links)==2 and len(set(links))==2 and
                    all(maps.get(i,{}).get("type")=="1" and maps[i]["book_id"]==str(page) for i in links),
                    "invalid book line endpoints")
        cells.append(dict(affixes=effect(attrs[attr],"attr"),attrId=attr,bookId=page,id=key,
                          links=links,quality=0 if line else number(row.get("quality"))))
    return dict(cells=cells,outfits=[dict(id=i,quality=number(x.get("quality"))) for i,x in sorted(outfits.items())],
                pages=pages)


def execution_items(direct, witnesses):
    """Project the reviewed flat execution consumables, never a shop price or a grant."""
    # Shop and HUD refer to 22102. The growth reader independently sees that
    # item's gate, not the reward amount or any other consumable's level.
    require(isinstance(witnesses,list),"missing execution item witness")
    matches=[w for w in witnesses if isinstance(w,dict) and w.get("templateId")==22102]
    require(len(matches)==1 and matches[0].get("kind")=="item_direct" and matches[0].get("choice") is False,
            "missing or ambiguous execution item witness")
    allowed={"id","type","level","bag_type","top_limit","bind_type","item_baseprice","quality",
             "name","des","function_des","large_pic","small_pic","reward","count"}
    rules=[]
    # IDs 20003 and 22109 also display an execution reward but lack the count
    # cross-check. New or gated families need separate review.
    for tid in (22101,22102,22103,22104):
        row=direct.get(tid)
        require(isinstance(row,dict) and set(row)<=allowed and row.get("type")=="1"
                and row.get("bag_type")=="1|0","unsupported execution item or gate")
        for field in ("level","count"):
            raw=row.get(field)
            require(isinstance(raw,str) and re.fullmatch(r"[1-9][0-9]{0,9}",raw)
                    and int(raw)<=2147483647,"invalid execution item number")
        level,amount=int(row["level"]),int(row["count"])
        require(row.get("reward")==f"14|0|{amount}","execution reward mismatch")
        if tid==22102:
            gates=matches[0].get("gates")
            require(gates=={"level":level} and type(gates["level"]) is int,"execution item gate mismatch")
        rules.append(dict(templateId=tid,minimumLevel=level,mode="fixedUnrestricted",limitUse=False,
                          rewards=[dict(type=14,templateId=0,amount=amount)]))
    return rules


def fashion_direct_use(path, expected_hash, direct, wardrobe, *, include_execution=False):
    """Bind ordered item_direct choices to the limit from a second, pinned Dev reader."""
    raw=path.read_bytes()
    require(expected_hash and hashlib.sha256(raw).hexdigest()==expected_hash.lower(), "choice reader hash mismatch")
    doc=json.loads(raw.decode("utf8"),object_pairs_hook=unique)
    require(isinstance(doc,dict) and doc.get("version")==SOURCES["baselineVersion"] and
            "error" not in doc and not doc.get("missing"),"incomplete choice reader")
    anchors=doc.get("choiceCandidates")
    require(isinstance(anchors,list) and anchors,"missing choice candidates")
    seen,limits=set(),set()
    # The gameplay reader observes current_config.bag_inputLimit once per candidate.
    # Cross-check the ordered tuples against the other export before sharing that limit.
    for entry in anchors:
        require(isinstance(entry,dict),"invalid choice candidate")
        tid,limit,prizes=(entry.get(k) for k in ("templateId","bagInputLimit","rewards"))
        require(type(tid) is int and tid in direct and tid not in seen and type(limit) is int and
                0<limit<=2147483647 and isinstance(prizes,list) and prizes,"invalid choice candidate")
        tuples=[]
        for prize in prizes:
            require(isinstance(prize,dict) and all(type(prize.get(k)) is int for k in
                    ("type","templateId","amount")),"invalid choice witness")
            tuples.append("{type}|{templateId}|{amount}".format(**prize))
        require(direct[tid].get("choose")==",".join(tuples),"choice readers disagree")
        seen.add(tid)
        limits.add(limit)
    require(len(limits)==1,"conflicting bag input limits")
    input_limit=limits.pop()
    usable={r["id"] for r in wardrobe["outfits"] if not r["builtIn"] and r["seconds"]==0}
    common={"id","type","level","bag_type","top_limit","bind_type","item_baseprice","quality",
            "name","des","function_des","large_pic","small_pic"}
    one_click=doc.get("oneClickObservations")
    observed=one_click.get("templateIds") if isinstance(one_click,dict) else None
    rules=[]
    for tid,row in sorted(direct.items()):
        if row.get("level")!="1" or not 20000<tid<=30000:
            continue
        if row.get("type")=="3" and row.get("choose_type")=="1":
            source=row.get("choose")
            allowed=common|{"choose","choose_type","count","is_able_preview"}
            policy=dict(mode="choice",bagInputLimit=input_limit)
        elif row.get("type")=="1" and isinstance(observed,list) and tid in observed:
            source=row.get("reward")
            allowed=common|{"reward","compose_ids"}
            # BagItemCell:128 checks absence of limit_use. A one-click observation
            # corroborates this item, but does not authorize automatic batch payout.
            policy=dict(mode="fixedUnrestricted",limitUse=False)
        else:
            continue
        if not isinstance(source,str) or not source.startswith("26|") or not set(row)<=allowed:
            continue
        pieces=source.split(",")
        # Never truncate mixed, timed or malformed offers: their index is positional.
        if any(not re.fullmatch(r"26\|[1-9][0-9]{0,9}\|1",p) for p in pieces):
            continue
        ids=[int(p.split("|")[1]) for p in pieces]
        if len(set(ids))!=len(ids) or not set(ids)<=usable or (row["type"]=="1" and len(ids)!=1):
            continue
        rules.append(dict(templateId=tid,minimumLevel=1,**policy,
                          rewards=[dict(type=26,templateId=i,amount=1) for i in ids]))
    require(rules,"no verified fashion boxes")
    if include_execution:
        rules.extend(execution_items(direct,doc.get("directObservations")))
        rules.sort(key=lambda row:row["templateId"])
    return rules


def default_fashion(path, expected_hash, *, choice_reader=None, choice_sha256=None, include_execution=False):
    """Project reviewed reader rows into an isolated policy, never a player grant."""
    raw=path.read_bytes()
    require(expected_hash and hashlib.sha256(raw).hexdigest()==expected_hash.lower(), "appearance hash mismatch")
    doc=json.loads(raw.decode("utf8"),object_pairs_hook=unique)
    require(isinstance(doc,dict) and doc.get("version")==SOURCES["baselineVersion"]
            and doc.get("missing") in ([],{}) and "error" not in doc, "incomplete appearance reader")
    tables=doc.get("tables")
    require(isinstance(tables,dict), "missing appearance tables")

    def index(name):
        records=tables.get(name)
        require(isinstance(records,list) and records, "missing "+name)
        result={}
        for row in records:
            require(isinstance(row,dict) and type(row.get("id")) is int and row["id"]>0
                    and row["id"] not in result, "invalid or duplicate "+name+" ID")
            result[row["id"]]=row
        return result

    def number(text):
        require(isinstance(text,str) and re.fullmatch(r"[1-9][0-9]{0,9}",text)
                and int(text)<=2147483647, "invalid appearance number")
        return int(text)

    cfg=index("current_config").get(1)
    require(cfg is not None,"missing appearance defaults")
    heroes,outfits=index("hero"),index("fashion")
    def values(key):
        raw=cfg.get(key)
        require(isinstance(raw,str) and raw,"missing "+key)
        return raw.split(",")
    heads=[list(map(number,values(sex+"_hero_protagonist"))) for sex in ("male","female")]
    male,female=heads
    require(len(male)==len(female) and len(set(male+female))==2*len(male), "ambiguous protagonist pair")
    by_quality={}
    for item in values("default_fashion_map"):
        pair=item.split("|")
        require(len(pair)==2,"invalid appearance mapping")
        quality,key=map(number,pair)
        require(quality not in by_quality and key in outfits,"unknown or duplicate fashion mapping")
        by_quality[quality]=key
    defaults=list(map(number,values("default_fashion_ids")))
    require(len(set(defaults))==len(defaults) and set(defaults)==set(by_quality.values()),"default fashion set mismatch")
    rows=[]
    for m,f in zip(male,female):
        left,right=heroes.get(m,{}),heroes.get(f,{})
        require(left.get("sex")=="1" and right.get("sex")=="2","protagonist sex mismatch")
        q=number(left.get("init_quality"))
        require(number(right.get("init_quality"))==q and q in by_quality,"protagonist quality mismatch")
        item=outfits[by_quality[q]]
        for field,pattern in (("model",r"[A-Za-z0-9_-]+"),("head_pic",r"[A-Za-z0-9_-]+/[A-Za-z0-9_-]+")):
            value=item.get(field)
            require(isinstance(value,str) and len(value.split(","))==2 and
                    all(re.fullmatch(pattern,v) for v in value.split(",")), "invalid paired "+field)
        rows.append(dict(maleTemplateId=m,femaleTemplateId=f,initialQuality=q,fashionId=by_quality[q]))
    result=dict(version=doc["version"],origin="baseline",defaultFashion=rows)
    # Older reader snapshots can still project the default appearance alone.
    if "level_limit" in tables:
        factor=index("level_limit").get(1,{}).get("fashion_enhance_lv_factor","")
        require(re.fullmatch(r"[1-9][0-9]*,-?[0-9]+,[1-9][0-9]*",factor),"invalid wardrobe level factor")
        entries=[]
        for key,item in sorted(outfits.items()):
            permanent=item.get("is_infinite")
            require(permanent in ("1","0"), "missing wardrobe lifetime")
            seconds=number(item.get("time")) if permanent=="0" else 0
            require(permanent=="0" or not item.get("time"),"conflicting wardrobe lifetime")
            builtin=key in defaults
            require(not builtin or not seconds,"timed protagonist default")
            require(builtin or item.get("is_strength") in ("0","1"),"missing strength flag")
            entries.append(dict(id=key,builtIn=builtin,seconds=seconds,canStrengthen=item.get("is_strength")=="1"))
        result["wardrobe"]=dict(defaults=rows,levelFactor=list(map(int,factor.split(","))),outfits=entries)
        enabled=[row for row in entries if row["canStrengthen"]]
        if enabled:
            # FashionStrengthPanel indexes the current level. A second payment
            # slot, timed outfit or differing curve needs a separately reviewed policy.
            cap=result["wardrobe"]["levelFactor"][2]
            require(1<cap<=10000,"invalid strength cap")
            items=index("item_normal")
            curve=None
            for entry in enabled:
                row=outfits[entry["id"]]
                require(not entry["builtIn"] and not entry["seconds"],"invalid strength entitlement")
                raw=[row.get(k) for k in ("strength_item_use","strength_item_num","strength_copper_num")]
                require(all(isinstance(value,str) and value for value in raw),"missing strength costs")
                columns=[value.split(",") for value in raw]
                require(len({len(c) for c in columns})==1 and len(columns[0])>=cap-1,"incomplete strength costs")
                payment=[]
                for i in range(cap-1):
                    item,count=(col[i].split("|") for col in columns[:2])
                    require(len(item)==len(count)==2 and item[1]==count[1]=="0","unsupported second payment")
                    tid=number(item[0])
                    require(tid in items,"unknown strength material")
                    payment.append([tid,number(count[0]),number(columns[2][i])])
                require(curve is None or curve==payment,"nonuniform strength costs")
                curve=payment
            result["fashionStrength"]=dict(steps=curve,templates=[e["id"] for e in enabled])
        # Readers before r15 export the map but omit gift_type on every talent.
        # Never treat a partially populated new reader as an old one.
        if any(k.startswith("bright_book_") for k in tables) and any(
                isinstance(row,dict) and "gift_type" in row for row in tables.get("herogift",[])):
            result["brightBook"]=bright_book(index,number,outfits)
    if choice_reader is not None or choice_sha256 is not None or include_execution:
        require(choice_reader is not None and choice_sha256 and "wardrobe" in result,
                "choice projection requires a pinned reader and wardrobe")
        result["directUse"]=fashion_direct_use(choice_reader,choice_sha256,index("item_direct"),result["wardrobe"],
                                               include_execution=include_execution)
    return result


def release_rules(path, expected_hash):
    """Preflight only. The transaction in AssetCatalog validates all gameplay values."""
    raw = path.read_bytes()
    digest = hashlib.sha256(raw).hexdigest()
    require(expected_hash and digest == expected_hash.lower(), "reviewed gameplay hash mismatch")
    doc = json.loads(raw.decode("utf8"), object_pairs_hook=unique)
    require(isinstance(doc, dict) and doc.get("version") == SOURCES["baselineVersion"],
            "gameplay baseline mismatch")
    require(doc.get("origin") in ("baseline", "authored"), "unreviewed or fixture gameplay input")
    def checked(value):
        if isinstance(value, dict):
            require(len({k.casefold() for k in value}) == len(value), "ambiguous gameplay property")
            for key, child in value.items():
                require(key.casefold() not in ("fixture", "synthetic", "testonly") and
                        not (key.casefold()=="origin" and child not in ("baseline","authored")),
                        "test data in gameplay rules")
                checked(child)
        elif isinstance(value, list):
            for child in value:
                checked(child)
        elif isinstance(value, float):
            require(math.isfinite(value), "non-finite gameplay number")
    checked(doc)
    groups = set(doc) - {"version","origin"}
    require(groups and not groups.difference(RULE_HEADS, RULE_DEPENDENCIES), "unknown gameplay group")
    for child, parent in RULE_DEPENDENCIES.items():
        require(child not in groups or parent in groups, "missing gameplay dependency " + parent)
    if "wardrobe" in groups:
        require("defaultFashion" in groups and isinstance(doc["wardrobe"],dict)
                and doc["wardrobe"].get("defaults")==doc["defaultFashion"],"wardrobe default mismatch")
    if "battleGrid" in groups:
        grid=doc["battleGrid"]
        require(isinstance(grid,list) and len(grid)==6 and all(type(p) is int and 0<=p<=24 for p in grid)
                and len(set(grid))==6, "invalid battleGrid positions")
    heads={RULE_HEADS[key] for key in groups if key in RULE_HEADS}
    if "campaign" in groups:
        campaign=doc["campaign"]
        require(isinstance(campaign,dict),"invalid campaign")
        for key,value in campaign.items():
            if key.casefold()=="sweepitemid" and value is not None:
                require(type(value) is int and 0<value<=2147483647,"invalid sweepItemId")
        heads.add("campaign_sweep")
    return {"sha256":digest, "origin":doc["origin"], "groups":sorted(groups),"heads":sorted(heads)}


def read_source(path):
    raw = path.read_text(encoding="utf-8-sig")
    if path.suffix == ".json":
        return json.loads(raw, object_pairs_hook=unique)
    if path.suffix == ".csv":
        with path.open(encoding="utf-8-sig", newline="") as stream:
            reader = csv.DictReader(stream)
            require(reader.fieldnames in (COLUMNS,COLUMNS[:-2]), "unexpected CSV columns")
            rows = []
            for line in reader:
                require(None not in line and None not in line.values(), "malformed CSV")
                rows.append({k: json.loads(v, object_pairs_hook=unique) if k in
                    ("templateId","quality","prototypeId","bagType","equipType","display","modelDisplay") else v
                    for k,v in line.items() if v != ""})
    else:
        require(path.suffix == ".sql", "expected JSON, CSV or SQL")
        rows = []
        for line in raw.splitlines():
            if not line.strip():
                continue
            m = re.fullmatch(r"INSERT INTO content_input\(payload\) VALUES\('((?:[^']|'')*)'\);", line)
            require(m, "only literal content_input rows allowed")
            rows.append(json.loads(m[1].replace("''","'"), object_pairs_hook=unique))
    require(rows and len({(r["origin"],r["version"]) for r in rows}) == 1, "mixed revisions or origins")
    return {"origin":rows[0]["origin"],"version":rows[0]["version"],
            "templates":[{k:v for k,v in row.items() if k not in ("origin","version")} for row in rows]}


def export(data, target, module=None):
    rows = [{k:v for k,v in row.items() if k in COLUMNS} for row in data["templates"]
            if not module or row["kind"] == module]
    require(rows, "empty module")
    require(target.suffix in (".csv",".sql",".json"), "unsupported export")
    with target.open("x", encoding="utf8", newline="") as out:
        if target.suffix == ".json":
            out.write(canonical(dict(data,templates=rows))+"\n")
            return
        writer = csv.DictWriter(out, fieldnames=COLUMNS)
        if target.suffix == ".csv":
            writer.writeheader()
        for row in rows:
            row.update(version=data["version"],origin=data["origin"])
            if target.suffix == ".sql":
                out.write("INSERT INTO content_input(payload) VALUES('" + canonical(row).replace("'","''") + "');\n")
            else:
                for field in ("display","modelDisplay"):
                    if field in row:
                        row[field] = canonical(row[field])
                writer.writerow(row)


def png(raw):
    require(raw.startswith(b"\x89PNG\r\n\x1a\n"), "expected PNG")
    offset, chunks = 8, []
    while offset < len(raw):
        size, kind = struct.unpack_from(">I4s", raw, offset)
        stop = offset + 8 + size
        require(stop+4 <= len(raw) and zlib.crc32(raw[offset+4:stop]) ==
                struct.unpack_from(">I",raw,stop)[0], "invalid PNG CRC")
        chunks.append((kind,raw[offset+8:stop]))
        offset = stop + 4
    require(chunks and chunks[0][0]==b"IHDR" and chunks[-1]==(b"IEND",b""), "invalid PNG structure")
    w,h,bits,mode,codec,filters,interlace = struct.unpack(">IIBBBBB", chunks[0][1])
    valid={0:(1,2,4,8,16),2:(8,16),3:(1,2,4,8),4:(8,16),6:(8,16)}
    require(0<w<=4096 and 0<h<=4096 and not (codec or filters or interlace)
            and bits in valid.get(mode,()), "unsupported icon encoding")
    if mode == 3:
        require(any(k==b"PLTE" for k,_ in chunks), "palette missing")
    stride = 1 + (w * bits * {0:1,2:3,3:1,4:2,6:4}[mode]+7)//8
    dec = zlib.decompressobj()
    pixels = dec.decompress(b"".join(d for k,d in chunks if k==b"IDAT"), stride*h+1)
    require(dec.eof and not dec.unused_data and len(pixels)==stride*h and
            all(v<=4 for v in pixels[::stride]), "invalid PNG scanlines")
    return w,h


def image_path(relative):
    for base in (ROOT/"Resources/Local",root()/SOURCES["processedResources"]):
        path = (base/relative).resolve()
        require(path.is_relative_to(base.resolve()), "outside resource root")
        if path.is_file():
            # Android resource lookup is case-sensitive even on Windows.
            for part in reversed(Path(relative).parts):
                require(part in os.listdir(path.parent), "case mismatch: "+relative)
                path = path.parent
            return base/relative
    raise ValueError("missing resource: "+relative)


def display_rules(views,w,h,model=False):
    contexts={"lobby","formation","detail"} if model else {"bag","roster","equipment","formation","battle","lobby","reward"}
    require(type(views) is dict and set(views)<=contexts, "unknown view")
    for rule in views.values():
        require(type(rule) is dict and set(rule)<= {"scale","offset","anchor","crop","size","aspect"}, "unknown transform")
        require(not model or "crop" not in rule,"cannot crop an armature")
        require(rule.get("aspect","fit") in ("fit","fill","stretch"), "unknown aspect")
        for key,count,low,high in (("scale",1,0.001,100),("offset",2,-8192,8192),
                                   ("anchor",2,0,1),("size",2,1,8192),("crop",4,0,4096)):
            if key not in rule:
                continue
            v = [rule[key]] if key=="scale" else rule[key]
            require(type(v) is list and len(v)==count and all(type(x) in (float,int) and
                    math.isfinite(x) and low<=x<=high for x in v), "invalid "+key)
            if key=="crop":
                x,y,a,b=v
                require(a>0 and b>0 and x+a<=w and y+b<=h,"crop outside texture")


def compile_pack(data, source, check_ids=True):
    require(set(data)=={"version","origin","templates"} and data["version"]==SOURCES["baselineVersion"]
            and data["origin"] in ("authored","fixture") and type(data["templates"]) is list
            and 0<len(data["templates"])<=10000, "invalid catalog header")
    seen, keys, compiled, motions = set(), set(), [], {}
    for row in data["templates"]:
        kind, tid = row["kind"], row["templateId"]
        db,table,field,maximum,folders=SPECS[kind]
        required={"kind","templateId","key","path","name","quality",field}
        require(required<=set(row)<=required|{"display","motionKey","modelDisplay"}, "unexpected fields")
        if "modelDisplay" in row:
            require("motionKey" in row,"model display requires motion")
            display_rules(row["modelDisplay"],None,None,model=True)
        if "motionKey" in row:
            from resource_index import motion_paths
            require(kind=="hero","motion requires hero")
            motion_paths(row["motionKey"])
            motions[row["motionKey"]]=None
        require(type(tid) is int and 0<tid<=2147483647 and (kind,tid) not in seen and
                (kind!="item" or 10000<tid<=20000) and (kind!="equipment" or 100000<tid<=180000),
                f"invalid or duplicate template {tid}")
        require(type(row[field]) is int and 1<=row[field]<=maximum and type(row["quality"]) is int
                and 1<=row["quality"]<=6 and isinstance(row["name"],str) and 0<len(row["name"].strip())<=80
                and row["name"].isprintable() and row["name"][0] not in "=+-@", "invalid metadata")
        require(re.fullmatch(r"[a-z][a-z0-9_.-]{0,95}",row["key"]) and row["key"] not in keys, "duplicate or invalid key")
        relative=row["path"]
        require(re.fullmatch(r"gameImage/icon/[A-Za-z]+/[A-Za-z0-9_-]+\.png",relative)
                and relative.split("/")[2] in folders, "invalid icon path")
        if check_ids:
            path=source/SOURCES["referenceResources"]/"database"/(db+".db")
            con=sqlite3.connect(path.resolve().as_uri()+"?mode=ro",uri=True)
            try:
                require(not con.execute(f"SELECT 1 FROM {table} WHERE id=?", (tid,)).fetchone(), "baseline ID collision")
            finally:
                con.close()
        raw=image_path(relative).read_bytes()
        w,h=png(raw)
        display_rules(row.get("display",{}),w,h)
        seen.add((kind,tid))
        keys.add(row["key"])
        compiled.append(dict(row,width=w,height=h,sha256=hashlib.sha256(raw).hexdigest()))
    if motions:
        from resource_index import hero_models,motion_digest
        raw=source/SOURCES["referenceResources"]
        valid,pending=hero_models(raw,source/SOURCES["processedMetadata"],motions)
        for key in motions:
            require(key in valid,"unavailable hero motion "+key+": "+pending.get(key,{}).get("reason","missing"))
            motions[key]=motion_digest(key,lambda path:(raw/path).read_bytes())
        for row in compiled:
            if "motionKey" in row:
                row["motionSha256"]=motions[row["motionKey"]]
    return dict(data,templates=sorted(compiled,key=lambda r:(r["kind"],r["templateId"])))


def verified(path):
    raw=path.read_bytes()
    pack=json.loads(raw,object_pairs_hook=unique)
    plain=[{k:v for k,v in row.items() if k not in ("sha256","height","width","motionSha256")} for row in pack["templates"]]
    expected=compile_pack(dict(pack,templates=plain),root())
    require(raw==canonical(expected).encode(),"noncanonical pack or changed resource")
    return pack,hashlib.sha256(raw).hexdigest()


def lua_manifest(pack,revision,unlock_revision=''):
    def literal(v):
        if isinstance(v,dict):
            return "{"+",".join("["+literal(k)+"]="+literal(x) for k,x in sorted(v.items()))+"}"
        if isinstance(v,list):
            return "{"+",".join(map(literal,v))+"}"
        return canonical(v)
    return "return "+literal({"revision":revision,"unlockRevision":unlock_revision,"templates":(pack or {}).get("templates",[])})+"\n"


def category(path):
    lower=path.lower()
    if lower.endswith((".ttf",".otf",".fnt")):
        return "Fonts"
    if lower.startswith("sound/"):
        if lower.startswith("sound/bgm"):
            return "Audio/BGM"
        if lower.startswith(("sound/voice","sound/audio_")):
            return "Audio/Voice" if lower.startswith("sound/voice") else "Audio/Unclassified"
        return "Audio/SFX" if lower.startswith(("sound/ui_","sound/hit","sound/buff","sound/tx_")) else "Audio/Unclassified"
    for prefix,group in (
        ("gameimage/icon/skill/","Icons/Skills"),("gameimage/icon/jobskill/","Icons/Skills"),
        ("gameimage/icon/petskill/","Icons/Skills"),("gameimage/icon/buff/","Icons/Buffs"),
        ("gameimage/icon/armbig/","Icons/Equipment"),("gameimage/icon/equipbig/","Icons/Equipment"),
        ("gameimage/frame/","UI/Frames"),("jsonui/publicsource/avatar_box/","UI/Frames"),
        ("jsonui/publicsource/button/","UI/Buttons"),("jsonui/publicsource/main_button/","UI/Buttons"),
        ("gameimage/body/","Characters/FullBody"),("gameimage/lihui","Characters/Portraits"),
        ("spineres/lihui/","Characters/Portraits"),("armatureres/hero/","Characters/Models"),
        ("spineres/hero/","Characters/Models"),("spineres/effect/","Effects"),
        ("gameimage/icon/fashion/","Characters/Skins"),("gameimage/scenebg/","Maps"),
        ("gameimage/icon/monster/","Monsters"),("gameimage/icon/npc/","NPCs"),
        ("armatureres/npc/","NPCs"),("spineres/npc/","NPCs")):
        if lower.startswith(prefix):
            return group
    if lower.startswith("jsonui/") and lower.endswith("panel.pb"):
        return "UI/Panels"
    for prefix,group in (
        ("gameImage/icon/item/","Icons/Items"),("gameImage/icon/hero/","Icons/Heroes"),
        ("gameImage/icon/ArmSmall/","Icons/Equipment"),("gameImage/icon/EquipSmall/","Icons/Equipment"),
        ("gameImage/icon/","Icons/Other"),
        ("ArmatureRes/monster/","Monsters"),("spineRes/monster/","Monsters"),
        ("gameImage/copy","Maps"),("gameImage/map/","Maps"),("ArmatureRes/main/","UI/HUD"),
        ("jsonUI/UI_main_","UI/HUD"),("jsonUI/","UI/Layouts" if path.endswith(".pb") else "UI/Textures"),
        ("ArmatureRes/","Effects"),("spineRes/","Animations"),
        ("font","Fonts"),("database/","Config")):
        if path.startswith(prefix):
            return group
    return "Other"


def checked_plist(path,raw):
    parsed=plistlib.loads(raw)
    meta,frames=parsed["metadata"],parsed["frames"]
    texture=meta["textureFileName"]
    require(re.fullmatch(r"[\w.-]+\.(?:png|pvr\.ccz)",texture),"invalid atlas texture")
    dependency=path.rpartition("/")[0]+"/"+texture
    def coords(text,count):
        values=list(map(float,re.findall(r"-?\d+(?:\.\d+)?",text)))
        require(len(values)==count and all(math.isfinite(v) for v in values),"bad atlas coordinates")
        return values
    width,height=coords(meta["size"],2)
    require(0<width and 0<height and frames,"empty atlas")
    for key,frame in frames.items():
        x,y,w,h=coords(frame["frame"],4)
        ax,ay,aw,ah=coords(frame["sourceColorRect"],4)
        sw,sh=coords(frame["sourceSize"],2)
        coords(frame["offset"],2)
        require(type(frame["rotated"]) is bool and min(x,y,ax,ay)>=0 and
                min(w,h,aw,ah)>0 and ax+aw<=sw and ay+ah<=sh,"invalid source rectangle "+key)
        if frame["rotated"]:
            w,h=h,w
        require(x+w<=width and y+h<=height,"atlas bounds "+key)
    return dependency,dict(size=[width,height],frames=frames)


def link_layout_frames(rows,links):
    by_path={row["path"]:row for row in rows}
    for layout,refs in links.items():
        require(layout.endswith(".pb") and layout in by_path,"missing linked layout")
        owner=by_path[layout]
        owner["atlasFrames"]={}
        for relative,link in refs.items():
            plist,texture,frame=(link[k] for k in ("plist","texture","frame"))
            atlas=by_path.get(plist,{})
            folder=Path(plist).stem.removeprefix("UI_")
            require(relative=="jsonUI/uiSource/"+folder+"/"+frame and
                    ".." not in relative.split("/") and "\\" not in relative
                    and atlas.get("status")=="frame_bounds_checked" and frame in atlas["frames"]
                    and atlas["dependencies"]==[texture] and texture in by_path,
                    "invalid layout frame binding: "+relative)
            status=by_path[texture]["status"]
            owner["atlasFrames"][relative]=dict(link,textureStatus=status)
            owner["dependencies"]=sorted(set(owner["dependencies"])|{plist,texture})


def packaged_layout_states(archive):
    """Recheck layout bindings without trusting the package's own status flags."""
    if "assets/layout-frames.json" not in archive.namelist():
        return {}
    links=json.loads(archive.read("assets/layout-frames.json"),object_pairs_hook=unique)
    rows={}
    for layout,refs in links.items():
        require(refs and archive.read("assets/res/"+layout),"empty linked layout")
        rows[layout]=dict(path=layout,dependencies=[])
        for link in refs.values():
            plist=link["plist"]
            if plist in rows:
                continue
            texture,info=checked_plist(plist,archive.read("assets/res/"+plist))
            image=archive.read("assets/res/"+texture)
            require(image,"empty atlas texture")
            status="opaque" if image.startswith(b"\xfe"*4) else "unverified"
            if texture.endswith(".png") and status!="opaque":
                require(list(png(image))==info["size"],"atlas size mismatch "+plist)
                status="png_checked"
            rows[texture]=dict(path=texture,status=status)
            rows[plist]=dict(path=plist,dependencies=[texture],status="frame_bounds_checked",**info)
    link_layout_frames(rows.values(),links)
    return {Path(path).stem:{v["textureStatus"] for v in rows[path]["atlasFrames"].values()} for path in links}


def manifest(apk,target):
    rows,hashes,issues=[],{},[]
    with zipfile.ZipFile(apk) as z:
        files=[p[len("assets/res/"):] for p in z.namelist() if p.startswith("assets/res/")]
        names=set(files)
        require(len(set(p.casefold() for p in files))==len(files),"duplicate APK resource path")
        require(z.testzip() is None,"APK CRC mismatch")
        from resource_index import packaged_hud,motion_digest
        hud,hud_states=packaged_hud(z,png)
        visuals=json.loads(z.read("assets/hero-models.json")) if "assets/hero-models.json" in z.namelist() else None
        if visuals:
            require(not set(visuals["models"]).intersection(visuals["pending"]),"ambiguous hero visual")
            expected={"ArmatureRes/hero/"+key+"."+ext for key in visuals["models"]
                      for ext in ("xmlb","plistb","pvr.ccz")}
            require(expected=={p for p in names if p.startswith("ArmatureRes/hero/")},"hero motion set mismatch")
            for badge in visuals["badges"]:
                require("gameImage/"+badge.split("_")[0]+"/"+badge+".png" in names,"missing hero badge")
        raw=z.read("assets/content.json") if "assets/content.json" in z.namelist() else b""
        templates=json.loads(raw)["templates"] if raw else []
        for t in templates:
            if "motionKey" in t or "motionSha256" in t:
                key=t.get("motionKey")
                require(t["kind"]=="hero" and visuals and key in visuals["models"] and
                        motion_digest(key,lambda path:z.read("assets/res/"+path))==t.get("motionSha256"),
                        "missing or changed hero motion: "+t["key"])
            if t["path"] not in names or hashlib.sha256(z.read("assets/res/"+t["path"])).hexdigest()!=t["sha256"]:
                issues.append([t["key"],"template resource missing or changed"])
        for path in sorted(names):
            data=z.read("assets/res/"+path)
            digest=hashlib.sha256(data).hexdigest()
            deps=[]
            extra={}
            status="opaque" if data.startswith(b"\xfe"*4) else "crc_only"
            if path.endswith(".xmlb"):
                deps=[path[:-5]+s for s in (".pvr.ccz",".plistb")]
            if path.endswith(".plist") and status!="opaque":
                dep,extra=checked_plist(path,data)
                deps.append(dep)
                if dep in names and dep.endswith(".png"):
                    require(list(png(z.read("assets/res/"+dep)))==extra["size"],"atlas size mismatch "+path)
                status="frame_bounds_checked"
            if path.endswith(".pvr.ccz") and status!="opaque":
                magic,compression,version,_,length=struct.unpack(">4sHHII",data[:16])
                require(magic==b"CCZ!" and compression==0 and version<=2 and 52<=length<=134217728,
                        "unsupported CCZ "+path)
                dec=zlib.decompressobj()
                pvr=dec.decompress(data[16:],length+1)
                require(dec.eof and not dec.unused_data and len(pvr)==length,"CCZ length mismatch "+path)
                require(pvr[44:48]==b"PVR!" or pvr[:4]==b"PVR\x03","unexpected PVR signature "+path)
                status="ccz_stream_checked"
            if path.endswith(".atlas"):
                # Opaque animation data cannot be validated as a text atlas.
                if data.startswith(b"\xfe"*4):
                    issues.append([path,"opaque atlas dependencies"])
                else:
                    deps=[path.rpartition("/")[0]+"/"+s.strip() for s in data.decode("utf8").splitlines()
                          if s.strip().lower().endswith((".png",".pvr.ccz",".jpg"))]
            missing=sorted(set(deps)-names)
            if missing:
                issues.append([path,"dependencies missing",missing])
            if not data or "\\" in path or ".." in path.split("/"):
                issues.append([path,"empty or unsafe path"])
            if path.endswith(".png"):
                try:
                    png(data)
                    status="png_checked"
                except (ValueError,zlib.error,struct.error) as error:
                    issues.append([path,str(error)])
                    status="png_unverified"
            rows.append(dict(path=path,group=category(path),bytes=len(data),sha256=digest,
                             duplicateOf=hashes.get(digest),dependencies=deps,status=status,**extra))
            hashes.setdefault(digest,path)
        if "assets/layout-frames.json" in z.namelist():
            link_layout_frames(rows,json.loads(z.read("assets/layout-frames.json"),object_pairs_hook=unique))
    with target.open("x",encoding="utf8") as out:
        json.dump(dict(revision=hashlib.sha256(raw).hexdigest() if raw else None,
                       templates=templates,resources=rows,issues=issues,hud=hud,hudStatus=hud_states,heroVisuals=visuals),out,ensure_ascii=False)
    print(f"{len(rows)} resources, {len(rows)-len(hashes)} duplicate byte streams, {len(issues)} issues")
    require(all(issue[1]=="opaque atlas dependencies" for issue in issues),
            "missing or invalid resources, inspect "+str(target))


def main():
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument("action",choices=["import","export","validate","manifest","library","lookup","rules","default-fashion"])
    cli.add_argument("--sha256",help="Previously reviewed SHA-256 of gameplay rules")
    cli.add_argument("--choice-reader",type=Path,help="Opt in to reviewed wardrobe boxes with a paired gameplay reader")
    cli.add_argument("--choice-sha256",help="Reviewed SHA-256 of --choice-reader")
    cli.add_argument("--execution-items",action="store_true",help="Include reviewed execution consumables from paired readers")
    cli.add_argument("source",type=Path)
    cli.add_argument("target",type=Path,nargs="?")
    cli.add_argument("--module",choices=list(SPECS))
    cli.add_argument("--pack",type=Path)
    cli.add_argument("--template",type=int)
    cli.add_argument("--key")
    cli.add_argument("--hud",action="store_true",help="Resolve baseline HUD references instead of templates")
    cli.add_argument("--atlas-gaps",action="store_true",help="Recheck unresolved widget frames, optionally for one layout")
    cli.add_argument("--path")
    cli.add_argument("--category")
    cli.add_argument("--name")
    cli.add_argument("--limit",type=int,default=20)
    args=cli.parse_args()
    if args.choice_reader is not None or args.choice_sha256 is not None or args.execution_items:
        if args.action!="default-fashion" or not args.choice_reader or not args.choice_sha256:
            cli.error("--choice-reader and --choice-sha256 require each other and default-fashion")
    if args.atlas_gaps:
        if args.action!="lookup" or args.target or any(v is not None for v in (
                args.template,args.key,args.category,args.name,args.module)) or args.hud:
            cli.error("--atlas-gaps requires lookup and only accepts --path as a filter")
        from resource_index import atlas_gaps
        result=atlas_gaps(args.source,root()/SOURCES["referenceResources"],SOURCES["baselineVersion"],checked_plist,args.path)
        print(json.dumps(result,ensure_ascii=True))
        return
    if args.action=="default-fashion":
        if not args.target:
            cli.error("target required")
        raw=canonical(default_fashion(args.source,args.sha256,choice_reader=args.choice_reader,
                                      choice_sha256=args.choice_sha256,include_execution=args.execution_items)).encode()
        with args.target.open("xb") as output:
            output.write(raw)
        print(hashlib.sha256(raw).hexdigest())
        return
    if args.action=="rules":
        print(canonical(release_rules(args.source,args.sha256)))
        return
    if args.action=="library":
        from resource_index import build_index
        pack,revision=verified(args.pack) if args.pack else (None,None)
        build_index(args.source,root(),ROOT/"Resources/Local",SOURCES,pack,revision,category,png,checked_plist)
        return
    if args.action=="lookup":
        from resource_index import lookup,hud_mapping
        hud=hud_mapping(root()/SOURCES["runtimeUnlockExport"],SOURCES["baselineVersion"]) if args.hud else None
        print(json.dumps(lookup(args.source,args.template,args.key,args.path,args.category,args.name,
                                args.module,args.limit,hud),ensure_ascii=True))
        return
    if args.action=="validate":
        print(verified(args.source)[1])
        return
    if not args.target:
        cli.error("target required")
    if args.action=="export":
        export(verified(args.source)[0],args.target,args.module)
    elif args.action=="manifest":
        manifest(args.source,args.target)
    else:
        raw=canonical(compile_pack(read_source(args.source),root())).encode()
        with args.target.open("xb") as out:
            out.write(raw)
        print(hashlib.sha256(raw).hexdigest())


if __name__=="__main__":
    main()
