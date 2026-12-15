"""Project the authorized Cocos layouts into a passive, network-free Dev preview."""
import argparse
import csv
import json
import plistlib
from collections import Counter
from functools import lru_cache
from pathlib import Path, PurePosixPath
from zipfile import ZIP_DEFLATED


def asset_path(value):
    if not isinstance(value, str) or not value:
        return None
    clean = value.replace("\\", "/")
    path = PurePosixPath(clean)
    if path.is_absolute() or any(part == ".." or ":" in part for part in path.parts):
        return None
    return path.as_posix() if path.parts else None


def dependencies(layout):
    pending = [layout["widgetTree"]]
    refs = set()
    while pending:
        node = pending.pop()
        for option in node.get("options", {}).values():
            if isinstance(option, dict) and option.get("path") and "resourceType" in option:
                refs.add((option["resourceType"], option["path"]))
        pending.extend(node.get("children", []))
    return sorted(refs)


class PreviewCatalog:
    def __init__(self, raw, processed, layouts, atlas_folders):
        self.raw = raw
        self.processed = processed
        self.layouts = layouts
        self.frame_packages = {}
        for package, (folder, ext) in atlas_folders.items():
            plist = f"jsonUI/uiSourcePkg/{package}.plist"
            texture = f"jsonUI/uiSourcePkg/{package}{ext}"
            if not (raw / plist).is_file() or not self.texture(texture):
                continue
            with (raw / plist).open("rb") as stream:
                frames = plistlib.load(stream)["frames"]
            for frame in frames:
                if asset_path(frame):
                    self.frame_packages[f"uiSource/{folder}/{frame}"] = (plist, texture)

    @lru_cache(maxsize=None)
    def texture(self, name):
        for path in (self.processed / name, self.raw / name):
            if not path.is_file():
                continue
            with path.open("rb") as file:
                sig = file.read(12)
            if sig.startswith((b"\x89PNG\r\n\x1a\n", b"\xff\xd8\xff", b"CCZ!", b"PVR\x03")):
                return path
            if sig.startswith(b"RIFF") and sig[8:12] == b"WEBP":
                return path
        return None

    def resolve(self, kind, raw_ref):
        if kind == 2:
            normalized = raw_ref.replace("\\", "/")
            basename = normalized.rsplit("/", 1)[-1]
            if "/EditorDefaultRes/GUI/" in normalized and asset_path(basename) == basename:
                gui = "GUI/" + basename
                path = self.texture(gui)
                if path:
                    return {gui: path}, "editor_fallback_requires_runtime"
            return {}, "editor_placeholder"
        ref = asset_path(raw_ref)
        if ref is None:
            return {}, "editor_or_absolute_reference"
        if kind not in (0, 1):
            return {}, "unsupported_resource_type"
        if kind == 0:
            candidates = (ref,) if ref.startswith("jsonUI/") else ("jsonUI/" + ref, ref)
            for name in candidates:
                path = self.texture(name)
                if path:
                    return {name: path}, None
        atlas = self.frame_packages.get(ref.removeprefix("jsonUI/"))
        if atlas:
            plist, texture = atlas
            return {plist: self.raw / plist, texture: self.texture(texture)}, None
        if kind == 0:
            for name in candidates:
                path = self.raw / name
                if path.is_file():
                    with path.open("rb") as file:
                        if file.read(4) == b"\xfe" * 4:
                            return {}, "wrapped_original_needs_authorized_export"
        return {}, "unresolved_file_or_frame"

    def assemble(self):
        chrome = "jsonUI/publicSource/bg/public_bg_inputBg.png"
        chrome_path = self.texture(chrome)
        if chrome_path is None:
            raise FileNotFoundError(chrome)
        package_files = {chrome: chrome_path}
        entries = []
        raw_layouts = self.raw / "jsonUI"
        for original in sorted(raw_layouts.rglob("*.pb")):
            path = original.relative_to(self.raw).as_posix()
            meta = self.layouts / (path + ".json")
            files = {}
            reasons = []
            if meta.is_file():
                try:
                    refs = dependencies(json.loads(meta.read_bytes()))
                except (ValueError, KeyError, TypeError):
                    refs = []
                    reasons.append("invalid_layout_metadata")
            else:
                refs = []
                reasons.append("missing_layout_metadata")
            for kind, ref in refs:
                matched, issue = self.resolve(kind, ref)
                if issue:
                    reasons.append(f"{issue}:{ref}")
                files.update(matched)
            renderable = not reasons
            package_files[path] = original
            package_files.update(files)
            entries.append({
                "layout": path, "preview_state": "STATIC_PACKAGEABLE" if renderable else "DEPENDENCY_PENDING",
                "resource_references": len(refs), "resolved_files": len(files), "gaps": reasons,
                "animation_runtime_verified": False,
            })
        return entries, package_files


def write_archive(archive, entries, package_files):
    for name, path in sorted(package_files.items()):
        archive.write(path, f"assets/res/{name}", compress_type=ZIP_DEFLATED)
    archive.writestr("assets/scripts/ui_preview_index.lua", lua_index(entries))
    atlases = [name for name in sorted(package_files) if name.endswith(".plist")]
    archive.writestr("assets/scripts/ui_preview_atlases.lua",
                     "return {" + ",".join(json.dumps(name) for name in atlases) + "}\n")


def lua_index(entries):
    lines = ["return {"]
    for row in entries:
        path = row["layout"]
        # UI filenames come from the filesystem. Decimal escapes keep every byte literal in Lua 5.1.
        literal = "".join(chr(byte) if 32 <= byte < 127 and byte not in (34, 92) else
                          f"\\{byte:03d}" for byte in path.encode("utf-8"))
        ready = "true" if row["preview_state"] == "STATIC_PACKAGEABLE" else "false"
        lines.append(f'    {{"{literal}", {ready}, {len(row["gaps"])}}},')
    return "\n".join(lines + ["}\n"])


def write_report(destination, entries, package_files):
    destination.mkdir(parents=True, exist_ok=False)
    with (destination / "layouts.csv").open("x", encoding="utf-8-sig", newline="") as stream:
        fields = list(entries[0])
        writer = csv.DictWriter(stream, fieldnames=fields)
        writer.writeheader()
        for row in entries:
            writer.writerow(row | {"gaps": json.dumps(row["gaps"], ensure_ascii=False)})
    summary = {
        "layout_count": len(entries), "layout_states": dict(Counter(row["preview_state"] for row in entries)),
        "packaged_resources": len(package_files),
        "verified_on_device": 0,
        "scope": "baseline .pb plus statically matched dependencies; no scene logic or runtime coverage claim",
    }
    (destination / "summary.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
    return summary


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("report", type=Path)
    args = parser.parse_args()
    from build import ATLAS_FOLDERS, LAYOUTS_OUTPUT, RES_OUTPUT, RES_RAW
    catalog = PreviewCatalog(RES_RAW, RES_OUTPUT, LAYOUTS_OUTPUT, ATLAS_FOLDERS)
    rows, resources = catalog.assemble()
    print(json.dumps(write_report(args.report, rows, resources)))
