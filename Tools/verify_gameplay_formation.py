"""Check the gameplay package and run its formation callbacks with LuaJIT."""

import argparse
import json
import re
from pathlib import Path
from zipfile import ZipFile

from lupa.luajit21 import LuaRuntime


LAYOUTS = (
    "UI_heroFormation_main", "UI_heroFormation_mainItem", "UI_heroFormation_choose",
    "UI_heroFormation_chooseItem", "UI_heroFormation_armChooseItem_title", "UI_heroFormation_unionLock",
)


def names(node):
    yield node["options"]["name"]
    for child in node.get("children", []):
        yield from names(child)


def verify(apk, assets):
    runtime = LuaRuntime()
    layout_names = {}
    with ZipFile(apk) as archive:
        entries = archive.namelist()
        assert len(entries) == len(set(entries)), "Duplicate APK entries"
        assert archive.testzip() is None, "An APK member failed CRC"
        assert "assets/scripts/ui_preview_index.lua" not in entries
        for name in LAYOUTS:
            path = f"jsonUI/{name}.pb"
            assert archive.read("assets/res/" + path) == (assets / "assets/res" / path).read_bytes(), path
            metadata = json.loads((assets / "exported/ui_layouts" / (path + ".json")).read_bytes())
            layout_names[name] = runtime.table_from({widget: True for widget in names(metadata["widgetTree"])})
        lua_files = ("formation_controls", "hero_view", "hero_portraits", "original_formation_choice", "lobby_controls")
        sources = {name: archive.read(f"assets/scripts/{name}.lua").decode("utf-8") for name in lua_files}
        portraits = re.findall(r'= "(gameImage/icon/hero/[^"]+\.png)"', sources["hero_portraits"])
        assert portraits, "No baseline hero portraits staged"
        for path in portraits:
            with archive.open("assets/res/" + path) as entry:
                assert entry.read(8) == b"\x89PNG\r\n\x1a\n", path
    runtime.globals().layouts = runtime.table_from(layout_names)
    for name, source in sources.items():
        runtime.execute(f'package.preload["scripts/{name}"] = assert(loadstring(...))', source)
    runtime.execute((Path(__file__).with_name("verify_gameplay_formation.lua")).read_text(encoding="utf-8"))
    print(json.dumps({"layout_byte_matches": len(LAYOUTS), "portrait_png_signatures": len(portraits),
                      "lua_implementation": runtime.lua_implementation, "apk_entries_with_crc": len(entries)}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("apk", type=Path)
    parser.add_argument("assets", type=Path)
    args = parser.parse_args()
    verify(args.apk, args.assets)
