"""Track gameplay APK membership separately from static, API and runtime evidence."""
import argparse
import csv
import json
import re
from collections import Counter, defaultdict
from pathlib import Path
from zipfile import ZipFile


UI_SLICES = {
    "operation:login", "operation:enter", "operation:formation-read", "operation:formation-place",
    "scope:base/formation", "scope:base/hero",
}
INTEGRATED_SLICES = UI_SLICES
LOGIC_SLICES = INTEGRATED_SLICES | {
    "operation:create", "operation:prelogin", "operation:rename", "operation:formation-swap",
    "scope:base/bag",
}
AXES = ("UI_PACKAGED", "UI_READY", "LOGIC_READY", "INTEGRATED", "UI_LAYOUTS", "UI_PACKAGEABLE",
        "UI_DEPENDENCY_PENDING", "GAMEPLAY_LAYOUT_COUNT", "LINKED_LAYOUT_COUNT")
FORMATION_LAYOUTS = (
    "UI_heroFormation_main", "UI_heroFormation_mainItem", "UI_heroFormation_choose",
    "UI_heroFormation_chooseItem", "UI_heroFormation_armChooseItem_title", "UI_heroFormation_unionLock",
)
GAMEPLAY_FORMATION = {
    "operation:formation-read": "One SQLite snapshot for profile, six slots and roster plus formation policy revision.",
    "operation:formation-place": "Main slot, vacant slot and guarded replacement tested against SQLite.",
    "operation:formation-swap": "Selector dispatches the swap; local HTTP and SQLite restart checks passed.",
    "panel:formationHeroChoose": "Baseline panel and item layout, Lua callback fixture, authenticated API.",
    "module:main/heroFormation": "Formation selector slice; detail, animations and auxiliary positions remain pending.",
}
GAMEPLAY_SLICES = {
    **GAMEPLAY_FORMATION,
    "operation:avatar-frame": "Owned frames only. Selection and reset tested. No unlock grants.",
    "panel:changeHeadFramePanel": "Server entitlement and Lua callback tests. Cocos rendering pending.",
    "panel:bagItemPanel": "Read stacks and filter category and quality. No use, craft or sale.",
    "panel:bagSoulPanel": "Two-column roster and tab callbacks tested. Fragments and hero grants pending.",
    "scope:base/bag": "Item stacks and roster reads only. No item consumption.",
}
LINKS = {
    "panel:changeHeadFramePanel": ("UI_head_avatarBox", "UI_head_avatarBox_item"),
    "panel:bagItemPanel": ("UI_Bag_ItemPanel", "UI_Bag_ItemCell", "UI_Bag_ItemPanel_quality",
                           "UI_Bag_ArmFragmentCell", "UI_emptyBag_Bg"),
    "panel:bagSoulPanel": ("UI_Bag_heroPanel", "UI_Bag_heroCell"),
}
PUBLIC_FIELDS = ("id", "record_type", "scope", "milestone2_status", "UI_PACKAGED", "UI_READY",
                 "LOGIC_READY", "INTEGRATED", "GAMEPLAY_LAYOUT_COUNT", "LINKED_LAYOUT_COUNT",
                 "UI_PACKAGEABLE", "UI_DEPENDENCY_PENDING")


def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        return list(reader.fieldnames or []), list(reader)


def mapped_state(row, matches, names, packaged):
    key = row["id"]
    ready = sum(item["preview_state"] == "STATIC_PACKAGEABLE" for item in matches)
    if key in UI_SLICES:
        ui = "VERIFIED_BASELINE_SLICE"
    elif ready:
        ui = "PREVIEW_STAGED_RUNTIME_UNVERIFIED"
    elif matches:
        ui = "DEPENDENCY_PENDING"
    else:
        ui = "NO_STATIC_LAYOUT_LINKED"

    if key in LOGIC_SLICES:
        logic = "VERIFIED_API_SLICE"
    elif key == "unlock:106":
        logic = "CONFIG_VERIFIED"
    else:
        logic = "NOT_VERIFIED"

    if key in INTEGRATED_SLICES:
        integrated = "VERIFIED_BASELINE_SLICE"
    elif key == "operation:rename":
        integrated = "DEV_BUILD_HTTP_VERIFIED_UI_NOT_RUN"
    elif key in LOGIC_SLICES:
        integrated = "SERVER_ONLY"
    else:
        integrated = "NOT_VERIFIED"

    count = len(names & packaged) if packaged is not None else 0
    membership = "NOT_CHECKED" if packaged is None else (
        "NO_LINK" if not names else "ALL_LINKED" if count == len(names) else "SOME_LINKED" if count else "NONE")
    if key in GAMEPLAY_SLICES:
        ui = "RUNTIME_UNVERIFIED"
        logic = "VERIFIED_API_SLICE"
        integrated = "CLIENT_AND_API_TESTED_SEPARATELY" if count else "SERVER_ONLY"

    return {
        "UI_PACKAGED": membership, "UI_READY": ui, "LOGIC_READY": logic, "INTEGRATED": integrated,
        "GAMEPLAY_LAYOUT_COUNT": count if packaged is not None else "", "LINKED_LAYOUT_COUNT": len(names),
        "UI_LAYOUTS": "|".join(item["layout"] for item in matches),
        "UI_PACKAGEABLE": ready, "UI_DEPENDENCY_PENDING": len(names) - ready,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("feature_matrix", type=Path)
    parser.add_argument("preview_layouts", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--gameplay-apk", type=Path)
    parser.add_argument("--summary", type=Path, help="Publish only identifiers and readiness metrics")
    args = parser.parse_args()

    fields, features = read_csv(args.feature_matrix)
    ids = {row["id"] for row in features}
    if not features or len(ids) != len(features) or "layout" not in fields:
        raise ValueError("Expected the local evidence matrix with unique feature IDs and layout column")
    packaged = None
    if args.gameplay_apk:
        with ZipFile(args.gameplay_apk) as apk:
            if "assets/scripts/ui_preview_index.lua" in apk.namelist() or "assets/scripts/lobby_controls.lua" not in apk.namelist():
                raise ValueError("Use the gameplay APK, not UI Preview")
            packaged = {Path(path).stem for path in apk.namelist()
                        if path.startswith("assets/res/jsonUI/") and path.endswith(".pb")}
    _, layouts = read_csv(args.preview_layouts)
    by_name = defaultdict(list)
    for item in layouts:
        by_name[Path(item["layout"]).stem].append(item)

    counts = {key: Counter() for key in AXES[:4]}
    public = []
    with args.output.open("x", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=[f for f in fields if f not in AXES] + list(AXES))
        writer.writeheader()
        for row in features:
            names = set(re.findall(r"(?i)\bui_[\w-]+", row.get("layout", "")))
            if row["id"] in GAMEPLAY_FORMATION:
                names = set(FORMATION_LAYOUTS)
            names.update(LINKS.get(row["id"], ()))
            if row["id"] in GAMEPLAY_SLICES:
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = GAMEPLAY_SLICES[row["id"]]
            matches = [layout for key in sorted(names) for layout in by_name[key]]
            axes = mapped_state(row, matches, names, packaged)
            for axis in counts:
                counts[axis][axes[axis]] += 1
            writer.writerow(row | axes)
            if args.summary:
                record = {key: (row | axes)[key] for key in PUBLIC_FIELDS}
                record["milestone2_status"] = record["milestone2_status"] or "NOT_ASSESSED"
                if any(not re.fullmatch(r"[A-Za-z0-9_./:|-]*", str(value)) or str(value).startswith("-")
                       for value in record.values()):
                    raise ValueError("Unexpected character in public projection")
                public.append(record)
    if args.summary:
        with args.summary.open("x", encoding="utf-8-sig", newline="") as stream:
            writer = csv.DictWriter(stream, fieldnames=PUBLIC_FIELDS, lineterminator="\n")
            writer.writeheader()
            writer.writerows(public)
    print(json.dumps({"records":len(features),"status_counts":counts}))


if __name__ == "__main__":
    main()
