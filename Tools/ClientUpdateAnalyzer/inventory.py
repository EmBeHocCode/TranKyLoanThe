"""Read APKs in place. No code execution, unpacking to disk or access to app-private data.

The caller supplies verified SHA-256 digests of immutable inputs. Only static,
allowlisted Hot Update files staged by the collector are eligible for analysis.
"""
from __future__ import annotations

import hashlib
import json
import re
import sqlite3
import stat
import zipfile
import zlib
from collections import Counter
from contextlib import closing
from pathlib import Path

_SCHEMA = "inventory-1"
_MIB = 1024 * 1024
_MAX_MEMBER = 2 * 1024 * _MIB
_MAX_ARCHIVE = 32 * 1024 * _MIB
_HASH = re.compile(r"[a-f0-9]{64}")
_IDENTIFIER = re.compile(r"[A-Za-z_][\w]{0,100}", re.ASCII)
_VERSION = re.compile(r"[0-9]{1,12}(?:\.[0-9]{1,12}){0,4}")
_VERSION_KEYS = ("version", "versionName", "versionCode", "package", "script",
                 "svn", "csvSvn", "resourceVersion", "resVersion", "hotVersion")
_CALL = re.compile(r"\bg\.network\s*:\s*(?:sendMsg|regPushCallback)\s*\(\s*"
                   r"(?:(?:g\.netConst\.)?((?:CS|SC|RE)_\w{1,100})\b|"
                   r"""["']([a-zA-Z_]\w{0,60}\.[a-zA-Z_]\w{0,60})["'])?""", re.ASCII)
_DEFINITION = re.compile(r"""\b((?:CS|SC|RE)_\w{1,100})\s*=\s*["']"""
                         r"""([a-zA-Z_]\w{0,60}\.[a-zA-Z_]\w{0,60})["']""", re.ASCII)


def _classify(path):
    """Return a path category and the parser to use, independent of the cache."""
    p = "/" + path.lower()
    name = p.rsplit("/", 1)[1]
    ext = name.rpartition(".")[2]
    language = any(s in p for s in ("/i18n/", "/localization/", "/locale/", "/lang/"))
    if name == "androidmanifest.xml":
        return "manifest", "android"
    if ext in ("manifest", "mf") or name in ("manifest.json", "version.json", "version.txt"):
        return "manifest", "metadata"
    if ext in ("lua", "luac"):
        if name == "version.lua":
            return "lua", "version"
        if name == "netconst.lua":
            return "protocol", "constants"
        if language:
            return "localization", "lua"
        if "/config/" in p or "/dbreader" in p:
            return "config", "lua"
        return ("protocol" if name in ("network.lua", "responsereader.lua") else "lua"), "lua"
    if ext in ("proto", "fbs"):
        return "protocol", "protocol"
    if ext in ("db", "sqlite", "sqlite3"):
        return "config", "sqlite"
    if ext in ("mp3", "m4a", "aac", "wav", "ogg", "flac"):
        return "audio", ""
    if ext in ("mp4", "webm", "mov"):
        return "video", ""
    if ext in ("ttf", "otf", "fnt"):
        return "font", ""
    if ext in ("so", "dex", "arsc"):
        return "runtime", ""
    if any(x in p for x in ("/armatureres/", "/spineres/", "/effect/", "/animation/")) \
            or ext in ("skel", "atlas", "xmlb"):
        return "animation", "json" if ext == "json" else ""
    if "/hud/" in p or name.startswith(("ui_hud", "hud_")):
        return "hud", ""
    if "/jsonui/" in p or "/gui/" in p or "/ui/" in p:
        return "ui", "json" if ext == "json" else ""
    if ext in ("png", "jpg", "jpeg", "webp", "ccz", "pvr", "ktx", "plist", "plistb"):
        return "image", ""
    if ext in ("json", "csv", "tsv", "xml", "ini"):
        return ("localization" if language else "config"), ext if ext in ("json", "csv", "tsv") else ""
    return ("localization" if language else "other"), ""


def _lua(text, mode):
    # These are lexical observations only. Never import or execute packaged Lua.
    code = re.sub(r"--\[(=*)\[.*?\]\1\]|--[^\n]*", " ", text, flags=re.S)
    calls = _CALL.findall(code)
    result = {"format": "lua-text", "functions": len(re.findall(r"\bfunction\b", code))}
    if calls:
        result["network_calls"] = len(calls)
        result["messages"] = sorted({a or b for a, b in calls if a or b})
    dependencies = set(re.findall(
        r"""\brequire\s*\(?\s*["']([A-Za-z_][A-Za-z0-9_./]{0,119})["']""", code))
    if dependencies:
        result["dependencies"] = sorted(dependencies)[:100]
    opens = re.findall(r"\b(?:isFunctionOpen|isFuncOpen|isSystemOpen|isModuleOpen)\s*\(", code)
    if opens:
        result["unlock_calls"] = len(opens)
    if mode == "constants":
        result["message_definitions"] = [
            {"symbol": key, "method": name} for key, name in _DEFINITION.findall(code)]
    if mode == "version":
        pairs = re.findall(r"""\b(\w+)\s*=\s*["']?([\d.]+)["']?\s*(?=[,;}\n]|$)""", code)
        known = {k: v for k, v in pairs if k in _VERSION_KEYS and _VERSION.fullmatch(v)}
        if known:
            result["version"] = known
    return result


def _sqlite(data):
    # Schema and row counts only. No column values, deserialization of application
    # payloads, extensions, views, triggers, user DBs or files on disk.
    if not data.startswith(b"SQLite format 3\x00"):
        return {"format": "opaque"}
    if not hasattr(sqlite3.Connection, "deserialize"):
        return {"format": "sqlite", "limited": "deserialize_unavailable"}
    tables = []
    try:
        with closing(sqlite3.connect(":memory:")) as db:
            db.deserialize(data)
            db.execute("PRAGMA trusted_schema=OFF")
            db.execute("PRAGMA query_only=ON")
            db.execute("PRAGMA temp_store=MEMORY")
            db.set_progress_handler(lambda: 1, 2_000_000)
            rows = db.execute(
                "SELECT name FROM pragma_table_list WHERE schema='main' AND type='table' "
                "AND name NOT LIKE 'sqlite_%' ORDER BY name LIMIT 257").fetchall()
            for (name,) in rows[:256]:
                if not _IDENTIFIER.fullmatch(name):
                    continue
                fields = [c for c, in db.execute("SELECT name FROM pragma_table_info(?)", (name,))
                          if _IDENTIFIER.fullmatch(c)]
                count = db.execute(f'SELECT count(*) FROM "{name}"').fetchone()[0]
                tables.append({"name": name, "rows": count, "columns": fields})
    except sqlite3.Error:
        return {"format": "sqlite", "limited": "schema_unavailable"}
    result = {"format": "sqlite", "tables": tables}
    if len(tables) < len(rows):
        result["limited"] = "partial_schema"
    return result


def _inspect(data, mode):
    if mode == "sqlite":
        return _sqlite(data)
    if mode == "android":
        return {"format": "android-binary-xml" if data.startswith(b"\x03\x00\x08\x00") else "xml-or-unknown"}
    if data.startswith((b"\x1bLua", b"\x1bLJ")):
        return {"format": "lua-bytecode"}
    if b"\0" in data:
        return {"format": "opaque"}
    try:
        text = data.decode("utf-8-sig")
    except UnicodeError:
        return {"format": "opaque"}
    if mode in ("version", "lua", "constants"):
        return _lua(text, mode)
    if mode == "protocol":
        return {"format": "schema-text", "messages": sorted(set(re.findall(
            r"^\s*(?:message|table|struct)\s+([a-zA-Z_]\w{0,99})\b", text, re.M | re.ASCII)))}
    if mode in ("csv", "tsv"):
        import csv
        import io
        try:
            reader = csv.reader(io.StringIO(text), delimiter="," if mode == "csv" else "\t", strict=True)
            return {"format": mode, "records": sum(1 for row in reader if row)}
        except csv.Error:
            return {"format": "text", "limited": "invalid_delimited_data"}
    if mode == "metadata" and _VERSION.fullmatch(text.strip()):
        return {"format": "text", "version": {"version": text.strip()}}
    try:
        obj = json.loads(text)
    except (ValueError, RecursionError):
        return {"format": "text" if mode == "metadata" else "unparsed-json"}
    result = {"format": "json"}
    if isinstance(obj, (list, dict)):
        result["records"] = len(obj)
    if mode == "metadata" and isinstance(obj, dict):
        known = {k: str(v) for k, v in obj.items() if k in _VERSION_KEYS and
                 isinstance(v, (int, str)) and _VERSION.fullmatch(str(v))}
        if known:
            result["version"] = known
    return result


def _cached(db, key):
    row = db.execute("SELECT digest,payload FROM results WHERE key=?", (key,)).fetchone()
    if row and hashlib.sha256(row[1]).hexdigest() == row[0]:
        try:
            return json.loads(zlib.decompress(row[1]))
        except (ValueError, zlib.error):
            pass
    return None


def _store(db, key, obj):
    data = zlib.compress(json.dumps(obj, separators=(",", ":"), ensure_ascii=False).encode(), 1)
    db.execute("INSERT OR REPLACE INTO results VALUES(?,?,?)", (key, hashlib.sha256(data).hexdigest(), data))


def _entry(db, stream, name, size, stats, expected=None):
    kind, mode = _classify(name)
    limit = (64 if mode == "sqlite" else 4) * _MIB
    inspect = mode and size <= limit
    digest = hashlib.sha256()
    sample = bytearray()
    total = 0
    while chunk := stream.read(_MIB):
        digest.update(chunk)
        total += len(chunk)
        if inspect:
            sample.extend(chunk)
    sha = digest.hexdigest()
    if total != size or (expected and expected != sha):
        raise ValueError("File changed during inventory or failed SHA-256 verification")
    record = {"sha256": sha, "size": size, "kind": kind}
    if inspect:
        key = f"{mode}:{sha}"
        meta = _cached(db, key)
        if meta is None:
            meta = _inspect(sample, mode)
            _store(db, key, meta)
        else:
            stats["reused_entries"] += 1
        record.update(meta)
    elif mode:
        record["limited"] = "analysis_size_limit"
    stats["scanned_entries"] += 1
    return record


def _safe(name):
    return (name and "\\" not in name and ":" not in name and
            all(c.isprintable() for c in name) and
            not any(piece in ("", ".", "..") for piece in name.split("/")))


def _archive(db, apk, sha, stats):
    key = "apk:" + sha
    cached = _cached(db, key)
    if cached is not None:
        stats["reused_archives"] += 1
        stats["reused_entries"] += len(cached["entries"])
        stats["unsafe_paths"] += cached["unsafe"]
        return cached["entries"]
    entries = {}
    unsafe = 0
    with zipfile.ZipFile(apk) as source:
        if sum(i.file_size for i in source.infolist()) > _MAX_ARCHIVE:
            raise ValueError("APK exceeds 32 GiB uncompressed limit")
        for info in source.infolist():
            if info.is_dir():
                continue
            name = info.filename
            if (not _safe(name) or info.orig_filename != name or
                    stat.S_ISLNK(info.external_attr >> 16)):
                unsafe += 1
                continue
            if name in entries:
                raise ValueError("Ambiguous duplicate APK entry")
            error = None
            if info.flag_bits & 1:
                error = "encrypted"
            elif info.file_size > _MAX_MEMBER:
                error = "size_limit"
            elif info.compress_type not in (zipfile.ZIP_STORED, zipfile.ZIP_DEFLATED):
                error = "unsupported_compression"
            if error:
                entries[name] = {"kind": _classify(name)[0], "sha256": None,
                                 "size": info.file_size, "error": error}
            else:
                with source.open(info) as stream:
                    entries[name] = _entry(db, stream, name, info.file_size, stats)
    stats["unsafe_paths"] += unsafe
    _store(db, key, {"entries": entries, "unsafe": unsafe})
    return entries


def _add(target, name, item):
    if name in target:
        raise ValueError("Ambiguous inventory path across base, splits and hot files")
    target[name] = item


def scan(apks: list[Path], hot: Path | None, cache: Path, hashes: dict[str, str]) -> tuple[dict, dict]:
    """Index the first APK as base, other APKs as splits and only staged hot files.

    Input keys are APK filenames and hot/<relative POSIX path>. Caller calculates
    hashes before scanning, including the archive digest on cache hits.
    """
    stats = dict(reused_archives=0, reused_entries=0, scanned_entries=0,
                 unsafe_paths=0, unreadable=0, limited=0, versions={}, warnings=[])
    if not apks:
        raise ValueError("No base APK")
    cache.mkdir(parents=True, exist_ok=True)
    inventory = {}
    with closing(sqlite3.connect(cache / f"{_SCHEMA}.sqlite3", timeout=90)) as db, db:
        db.execute("CREATE TABLE IF NOT EXISTS results (key TEXT PRIMARY KEY, digest TEXT, payload BLOB)")
        for index, apk in enumerate(apks):
            sha = hashes[apk.name]
            if not _HASH.fullmatch(sha) or not _safe(apk.name):
                raise ValueError("Invalid archive name or SHA-256")
            prefix = f"split/{apk.name}/" if index else ""
            for path, info in _archive(db, apk, sha, stats).items():
                _add(inventory, prefix + path, info)
        if hot is not None:
            root = hot.resolve(strict=True)
            for name, sha in sorted(hashes.items()):
                if not name.startswith("hot/"):
                    continue
                if not _safe(name) or not _HASH.fullmatch(sha):
                    raise ValueError("Invalid staged resource path or SHA-256")
                path = root / name[4:]
                if path.resolve(strict=True) != path or not path.is_file():
                    raise ValueError("Hot file must be a regular staged file")
                size = path.stat().st_size
                key = f"hot:{_classify(name)}:{sha}"
                item = _cached(db, key)
                if item is None or item["size"] != size:
                    with path.open("rb") as stream:
                        item = _entry(db, stream, name, size, stats, expected=sha)
                    _store(db, key, item)
                else:
                    stats["reused_entries"] += 1
                _add(inventory, name, item)
    for path, info in inventory.items():
        if info.get("version"):
            stats["versions"][path] = info["version"]
        if "error" in info:
            stats["unreadable"] += 1
        if "limited" in info or info.get("format") in ("opaque", "unparsed-json", "lua-bytecode"):
            stats["limited"] += 1
    for key, message in (("unsafe_paths", "Đã bỏ qua đường dẫn không an toàn"),
                         ("unreadable", "Không đọc được nội dung để tính SHA-256"),
                         ("limited", "Tệp chỉ kiểm kê được một phần nội dung")):
        if stats[key]:
            stats["warnings"].append(f"{message} ({stats[key]})")
    return inventory, stats


def summarize(inventory: dict) -> dict:
    kinds, formats = Counter(), Counter()
    byte_count = network_calls = sqlite_tables = 0
    for info in inventory.values():
        kinds[info["kind"]] += 1
        if "format" in info:
            formats[info["format"]] += 1
        byte_count += info["size"]
        network_calls += info.get("network_calls", 0)
        sqlite_tables += len(info.get("tables", ()))
    return {"files": len(inventory), "bytes": byte_count, "kinds": dict(sorted(kinds.items())),
            "formats": dict(sorted(formats.items())), "network_calls": network_calls,
            "sqlite_tables": sqlite_tables}
