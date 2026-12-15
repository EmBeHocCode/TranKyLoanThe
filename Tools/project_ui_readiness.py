"""Join the existing feature matrix to the preview build without claiming Cocos runtime parity."""
import argparse
import csv
import json
import re
from collections import Counter, defaultdict
from pathlib import Path


UI_SLICES = {
    "operation:login", "operation:enter", "operation:formation-read", "operation:formation-place",
    "scope:base/formation", "scope:base/hero",
}
INTEGRATED_SLICES = UI_SLICES
LOGIC_SLICES = INTEGRATED_SLICES | {
    "operation:create", "operation:prelogin", "operation:rename", "operation:formation-swap",
    "scope:base/bag",
}
AXES = ("UI_READY", "LOGIC_READY", "INTEGRATED", "UI_LAYOUTS", "UI_PACKAGEABLE", "UI_DEPENDENCY_PENDING")
FORMATION_LAYOUTS = (
    "UI_heroFormation_main", "UI_heroFormation_mainItem", "UI_heroFormation_choose",
    "UI_heroFormation_chooseItem", "UI_heroFormation_armChooseItem_title", "UI_heroFormation_unionLock",
)
GAMEPLAY_FORMATION = {
    "operation:formation-read": "Six slots and the roster share a checked profile revision on read.",
    "operation:formation-place": "Main slot, vacant slot and guarded replacement tested against SQLite.",
    "operation:formation-swap": "Selector dispatches the swap; local HTTP and SQLite restart checks passed.",
    "panel:formationHeroChoose": "Baseline panel and item layout, Lua callback fixture, authenticated API.",
    "module:main/heroFormation": "Formation selector slice; detail, animations and auxiliary positions remain pending.",
}


def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        return list(reader.fieldnames or []), list(reader)


def mapped_state(row, matches):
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

    if key in GAMEPLAY_FORMATION:
        ui = "GAMEPLAY_PACKAGED_RUNTIME_UNVERIFIED"
        logic = "VERIFIED_API_SLICE"
        integrated = "GAMEPLAY_BUILD_LUA_HTTP_VERIFIED_UI_NOT_RUN"

    return {
        "UI_READY": ui, "LOGIC_READY": logic, "INTEGRATED": integrated,
        "UI_LAYOUTS": "|".join(item["layout"] for item in matches),
        "UI_PACKAGEABLE": ready, "UI_DEPENDENCY_PENDING": len(matches) - ready,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("feature_matrix", type=Path)
    parser.add_argument("preview_layouts", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()

    fields, features = read_csv(args.feature_matrix)
    _, layouts = read_csv(args.preview_layouts)
    by_name = defaultdict(list)
    for item in layouts:
        by_name[Path(item["layout"]).stem.casefold()].append(item)

    counts = {key: Counter() for key in AXES[:3]}
    with args.output.open("x", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=[f for f in fields if f not in AXES] + list(AXES))
        writer.writeheader()
        for row in features:
            names = {item.casefold() for item in re.findall(r"(?i)\bui_[\w-]+", row.get("layout", ""))}
            if row["id"] in GAMEPLAY_FORMATION:
                names = {item.casefold() for item in FORMATION_LAYOUTS}
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = GAMEPLAY_FORMATION[row["id"]]
            matches = [layout for key in sorted(names) for layout in by_name[key]]
            axes = mapped_state(row, matches)
            for axis in counts:
                counts[axis][axes[axis]] += 1
            writer.writerow(row | axes)
    print(json.dumps({"records":len(features),"status_counts":counts}))


if __name__ == "__main__":
    main()
