"""Compare two static inventories. Never infer game behavior from file presence."""

import hashlib
import json
import os
import re
import stat
from collections import Counter, defaultdict
from pathlib import Path


_ROOTS = {
    "Client/src": ("client", {".lua", ".java", ".kt", ".xml", ".proto"}),
    "Server/src": ("server", {".cs", ".csproj", ".proto"}),
    "Config/Gameplay": ("gameplay", {".csv", ".json", ".lua", ".yaml", ".yml"}),
    "Config/Localization": ("localization", {".lua", ".csv", ".json"}),
    "Database/Schema": ("schema", {".sql"}),
    "Database/Migrations": ("migration", {".sql"}),
}
_FILES = {
    "FEATURE_MATRIX.csv": "matrix",
    "Resources/sources.json": "resources",
    "Client/Config/network_security.xml": "client",
}
_EXCLUDED = {
    "bin", "obj", "build", "generated", "runtime", "test", "tests", "fixtures",
    "examples", "backup", "backups", "logs", "private", "secrets", "local",
    "cache", "credentials", "players", "userdata", "sessions", "saves",
}
_PRIVATE = re.compile(
    r"(?:^|[._-])(?:credentials?|secrets?|tokens?|passwords?|keystore|private|"
    r"players?|user_?data|sessions?|appsettings|fixture|local|generated|g)(?:$|[._-])", re.I
)
_STATES = ("added", "modified", "removed", "unchanged", "unknown")
_SYMBOLS = ("messages", "dependencies")
_FIELDS = ("records", "version", "tables", "format", "functions", "network_calls",
           "unlock_calls", "columns", "message_definitions")


def _ordinary(path: Path) -> bool:
    """Skip links, Windows junctions and other reparse points, including parent dirs."""
    info = path.lstat()
    return not (stat.S_ISLNK(info.st_mode) or
                getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT)


def _allowed_root(project: Path, relative: str) -> bool:
    for part in Path(relative).parts:
        project = project / part
        try:
            if not _ordinary(project):
                return False
        except FileNotFoundError:
            return False
    return True


def _fingerprint(path: Path, kind: str) -> dict:
    with path.open("rb") as stream:
        before = os.fstat(stream.fileno())
        sha = hashlib.file_digest(stream, "sha256").hexdigest()
    after = path.stat()
    if (before.st_size, before.st_mtime_ns, before.st_ino) != (
            after.st_size, after.st_mtime_ns, after.st_ino):
        raise OSError(f"Tệp thay đổi trong khi lập danh mục: {path.name}")
    return {"kind": kind, "sha256": sha, "size": before.st_size}


def _raise(error: OSError):
    raise error


def source_inventory(project: Path) -> dict:
    """Hash selected source definitions only. Do not read live databases or deployments."""
    project = Path(project).resolve(strict=True)
    result = {}
    for name, kind in _FILES.items():
        if _allowed_root(project, name) and (project / name).is_file():
            result[name] = _fingerprint(project / name, kind)
    for folder, (kind, suffixes) in _ROOTS.items():
        if not _allowed_root(project, folder):
            continue
        for root, dirs, files in os.walk(project / folder, onerror=_raise):
            here = Path(root)
            dirs[:] = [d for d in dirs if not d.startswith(".") and
                       d.lower() not in _EXCLUDED and _ordinary(here / d)]
            for name in files:
                path = here / name
                if (name.startswith(".") or path.suffix.lower() not in suffixes or
                        _PRIVATE.search(name) or not _ordinary(path) or not path.is_file()):
                    continue
                result[path.relative_to(project).as_posix()] = _fingerprint(path, kind)
    return dict(sorted(result.items()))


def _digest(item):
    sha = item.get("sha256") if item else None
    return sha.lower() if isinstance(sha, str) and re.fullmatch(r"[a-fA-F0-9]{64}", sha) else None


def _index(entries):
    by_hash = {}
    duplicates = 0
    for path, info in entries.items():
        key = _digest(info)
        if key:
            if key in by_hash:
                duplicates += 1
                by_hash[key] = min(path, by_hash[key])
            else:
                by_hash[key] = path
    return by_hash, duplicates


def _delta(left, right):
    result = {}
    for attr in _FIELDS + _SYMBOLS:
        a, b = left.get(attr), right.get(attr)
        if a == b:
            continue
        if attr in _SYMBOLS and isinstance(a, list) and isinstance(b, list):
            if set(a) != set(b):
                result[attr] = {"only_old": sorted(set(a) - set(b)),
                                "only_new": sorted(set(b) - set(a))}
        else:
            result[attr] = {"old": a, "new": b}
    return result


def _md(value):
    return "`" + " ".join(str(value).split()).replace("`", "'").replace("|", "¦") + "`"


def _group(path):
    """Keep APK and split prefixes, then at most two levels of resource directories."""
    parts = path.split("/")[:-1]
    start = 2 if path.startswith("split/") else 1 if path.startswith("hot/") else 0
    depth = 3 if parts[start:start + 2] == ["assets", "res"] else 2
    return "/".join(parts[:start + depth]) or "."


def _report(summary, examples):
    s = summary
    lines = [
        "# So sánh danh mục tệp", "",
        f"**Trái** {_md(s['old_label'])} ({s['old_files']:,} tệp) → "
        f"**Phải** {_md(s['new_label'])} ({s['new_files']:,} tệp).", "",
        f"**{s['added']:,}** chỉ có bên phải · **{s['modified']:,}** khác nội dung · "
        f"**{s['removed']:,}** chỉ có bên trái · **{s['unchanged']:,}** giống nhau · "
        f"**{s['unknown']:,}** chưa kết luận.", "",
        "So sánh đúng đường dẫn, có phân biệt chữ hoa và chữ thường. Nội dung được "
        "đối chiếu bằng SHA-256. Khi so Dev với bản gốc, chênh lệch hai gói "
        "không chứng minh một tính năng được thêm hay xóa theo thời gian.", "",
        "| Loại | Chỉ phải | Khác | Chỉ trái | Giống | Chưa rõ |",
        "|---|---:|---:|---:|---:|---:|",
    ]
    for kind, counts in sorted(s["by_kind"].items()):
        lines.append(f"| {_md(kind)} | " + " | ".join(f"{counts[k]:,}" for k in _STATES) + " |")
    if s["top_directories"]:
        lines.extend(["", "## Thư mục có nhiều khác biệt nhất", "",
                      "| Thư mục | Chỉ phải | Khác | Chỉ trái |",
                      "|---|---:|---:|---:|"])
        for entry in s["top_directories"]:
            lines.append(f"| {_md(entry['directory'])} | {entry['added']:,} | "
                         f"{entry['modified']:,} | {entry['removed']:,} |")
    lines.extend([
        "", "## Phạm vi và bằng chứng", "",
        f"- Có {s['old_duplicates']:,} tệp trùng nội dung ở bên trái và "
        f"{s['new_duplicates']:,} ở bên phải, tính từ bản thứ hai của mỗi SHA-256.",
        f"- {s['reused_paths']:,} đường dẫn chỉ có bên phải dùng nội dung đã thấy bên trái. "
        "Trùng nội dung có thể do sao chép hoặc đổi tên.",
        f"- {s['metadata_changes']:,} tệp thay đổi có chênh lệch chỉ dấu tĩnh. "
        "Giá trị null là thiếu quan sát. Số hàm hay tên thông điệp không xác nhận hành vi máy chủ.",
        "- Tệp không có SHA-256 hợp lệ được xếp vào nhóm chưa rõ.",
    ])
    if not s["hot_complete"]:
        lines.append("- Chưa xác nhận phạm vi Hot Update đầy đủ ở cả hai phía. Tệp hot/ chỉ thấy ở "
                     "một phía được xếp vào nhóm chưa rõ.")
    if s["metadata_fields"]:
        lines.extend(["", "## Số tệp có chỉ dấu tĩnh thay đổi", "",
                      " · ".join(f"{_md(field)} {count:,}"
                                 for field, count in sorted(s["metadata_fields"].items()))])
    lines.extend(["", "Xem từng thay đổi ở [changes.jsonl](changes.jsonl) và số liệu "
                  "tổng hợp ở [summary.json](summary.json)."])
    for title, paths in examples.items():
        if paths:
            lines.extend(["", "## " + title, ""])
            lines.extend("- " + _md(path) for path in paths)
    return "\n".join(lines) + "\n"


def compare(old: dict, new: dict, output: Path, *, old_label: str, new_label: str,
            hot_complete: bool = False) -> dict:
    """Compare left → right, using both-side coverage for hot additions/removals."""
    output = Path(output)
    output.mkdir(parents=True, exist_ok=True)
    left, old_dupes = _index(old)
    right, new_dupes = _index(new)
    counts = Counter()
    kinds = defaultdict(Counter)
    groups = defaultdict(Counter)
    metadata = Counter()
    examples = {"Ví dụ tệp khác nội dung": [], "Ví dụ chỉ có bên phải": [],
                "Ví dụ chỉ có bên trái": [], "Ví dụ chưa đủ dữ liệu": []}
    labels = dict(zip(("modified", "added", "removed", "unknown"), examples))
    reused = affected = 0
    with (output / "changes.jsonl").open("x", encoding="utf-8") as stream:
        for path in sorted(old.keys() | new.keys()):
            a, b = old.get(path), new.get(path)
            da, db = _digest(a), _digest(b)
            kind = (b or a or {}).get("kind") or "other"
            reason = None
            if (a is not None and not da) or (b is not None and not db):
                state, reason = "unknown", "missing_sha256"
            elif path.startswith("hot/") and not hot_complete and (a is None or b is None):
                state, reason = "unknown", "partial_hot_coverage"
            elif a is None:
                state = "added"
            elif b is None:
                state = "removed"
            else:
                state = "unchanged" if da == db else "modified"
            counts[state] += 1
            kinds[kind][state] += 1
            if state == "unchanged":
                continue
            if state != "unknown":
                groups[_group(path)][state] += 1
            row = {"path": path, "kind": kind, "status": state, "old_sha256": da,
                   "new_sha256": db, "old_size": (a or {}).get("size"),
                   "new_size": (b or {}).get("size")}
            if reason:
                row["reason"] = reason
            if db in left:
                row["same_content_in_old"] = left[db]
                reused += state == "added"
            if da in right:
                row["same_content_in_new"] = right[da]
            if state == "modified" and (delta := _delta(a, b)):
                row["metadata_delta"] = delta
                metadata.update(delta.keys())
                affected += 1
            sample = examples[labels[state]]
            if len(sample) < 5:
                sample.append(path)
            stream.write(json.dumps(row, ensure_ascii=False, separators=(",", ":")) + "\n")
    summary = {
        "old_label": old_label, "new_label": new_label,
        "old_files": len(old), "new_files": len(new), "hot_complete": hot_complete,
        **{key: counts[key] for key in _STATES},
        "old_duplicates": old_dupes, "new_duplicates": new_dupes,
        "metadata_changes": affected, "metadata_fields": dict(metadata),
        "reused_paths": reused,
        "top_directories": [
            {"directory": folder, **{key: group[key] for key in _STATES[:3]}}
            for folder, group in sorted(groups.items(), key=lambda item: (-sum(item[1].values()),
                                                                         item[0]))[:5]
        ],
        "by_kind": {k: {key: c[key] for key in _STATES} for k, c in kinds.items()},
    }
    with (output / "summary.json").open("x", encoding="utf-8") as stream:
        json.dump(summary, stream, ensure_ascii=False, indent=2, sort_keys=True)
    with (output / "diff.md").open("x", encoding="utf-8") as stream:
        stream.write(_report(summary, examples))
    return summary
