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
            matches = [layout for key in sorted(names) for layout in by_name[key]]
            axes = mapped_state(row, matches)
            for axis in counts:
                counts[axis][axes[axis]] += 1
            writer.writerow(row | axes)
    print(json.dumps({"records":len(features),"status_counts":counts}))


if __name__ == "__main__":
    main()
