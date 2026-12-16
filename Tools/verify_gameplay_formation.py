"""Check the gameplay APK and execute its controller adapters using synthetic widgets."""

import argparse
import json
import re
from pathlib import Path
from zipfile import ZipFile

from lupa.luajit21 import LuaRuntime


LAYOUTS = (
    "UI_heroFormation_main", "UI_heroFormation_mainItem", "UI_heroFormation_choose",
    "UI_heroFormation_chooseItem", "UI_heroFormation_armChooseItem_title", "UI_heroFormation_unionLock",
    "UI_Bag_ItemPanel", "UI_Bag_ItemCell", "UI_Bag_ItemPanel_quality", "UI_Bag_ArmFragmentCell",
    "UI_emptyBag_Bg", "UI_head_avatarBox", "UI_head_avatarBox_item", "UI_Bag_heroPanel", "UI_Bag_heroCell",
    "UI_main_bottom", "UI_main_flex", "UI_main_more",
    "UI_Bag_ArmPanel", "UI_Bag_ArmCell", "UI_Bag_heroFragmentCell", "UI_Bag_hecheng",
    "UI_heroDetail_main", "UI_heroDetail_levelUpBg", "UI_heroDetail_progress",
    "UI_heroFormation_hero3", "UI_heroFormation_armChoose", "UI_heroFormation_armChooseItem",
    "UI_armAndTreasure_main", "UI_current_buy",
    "UI_activity_commonMenu", "UI_activity_activityCell", "UI_activity_levelGift", "UI_activity_levelGiftCell",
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
        packaged_layouts = [n for n in entries if n.startswith("assets/res/jsonUI/") and n.endswith(".pb")]
        for path in packaged_layouts:
            assert archive.read(path) == (assets / path).read_bytes(), path
        for relative in ("database/activity.db", "database/level_limit.db", "database/priceicon.db", "database/hero_progress.db",
                         "jsonUI/publicSource/big/public_big_dengjilibao.pvr.ccz",
                         "jsonUI/uiSourcePkg/UI_activity.plist", "jsonUI/uiSourcePkg/UI_activity.pvr.ccz",
                         "gameImage/number/bigvip.plist", "gameImage/number/bigvip.pvr.ccz"):
            source = assets / "exported/res" / relative
            if not source.exists():
                source = assets / "assets/res" / relative
            assert archive.read("assets/res/" + relative) == source.read_bytes(), relative
        for relative in ("gameImage/priceIcon/coppericon.png", "gameImage/priceIcon/goldicon.png",
                         "gameImage/priceIcon/execution.png", "jsonUI/publicSource/main_button/activity_activity.png"):
            assert archive.read("assets/res/" + relative).startswith(b"\x89PNG\r\n\x1a\n"), relative
        for extension in ("xmlb", "plistb", "pvr.ccz"):
            path = f"res/ArmatureRes/bag/hechenganniuTX.{extension}"
            source = assets / "exported" / path
            if not source.exists():
                source = assets / "assets" / path
            assert archive.read("assets/" + path) == source.read_bytes(), path
        for fallback in ("image", "button"):
            assert archive.read(f"assets/res/GUI/{fallback}.png") == (assets / f"exported/res/GUI/{fallback}.png").read_bytes()
        for name in LAYOUTS:
            path = f"jsonUI/{name}.pb"
            assert "assets/res/" + path in entries
            metadata = json.loads((assets / "exported/ui_layouts" / (path + ".json")).read_bytes())
            layout_names[name] = runtime.table_from({widget: True for widget in names(metadata["widgetTree"])})
        lua_files = ["formation_controls", "hero_view", "hero_portraits", "controller", "lobby_controls",
                     "item_bag", "profile_frames", "ui/TabButtonList", "client_data",
                     "owned_assets", "feature_catalog_export", "version", "growth_rewards", "hud_status",
                     "game/dbReader/LevelUpExpReader", "hero_evolution"]
        lua_files.extend(path[len("assets/scripts/"):-4] for path in entries
                         if path.startswith("assets/scripts/controllers/") and path.endswith(".lua"))
        sources = {name: archive.read(f"assets/scripts/{name}.lua").decode("utf-8") for name in lua_files}
        modules = runtime.execute(sources["controllers/index"])
        for name, stem in modules.items():
            original = (assets / "assets/scripts" / (name.replace(".", "/") + ".lua")).read_text(encoding="utf-8-sig")
            assert sources["controllers/" + stem] == "return function(...)\n" + original + "\nend\n", name
        icons = [path for path in entries if path.startswith("assets/res/gameImage/icon/item/")]
        assert icons and all(archive.read(path).startswith(b"\x89PNG\r\n\x1a\n") for path in icons)
        gear = [path for path in entries if path.startswith(("assets/res/gameImage/icon/ArmSmall/",
                                                             "assets/res/gameImage/icon/EquipSmall/"))]
        assert gear and all(archive.read(path).startswith(b"\x89PNG\r\n\x1a\n") for path in gear)
        portraits = re.findall(r'= "(gameImage/icon/hero/[^"]+\.png)"', sources["hero_portraits"])
        assert portraits, "No baseline hero portraits staged"
        for path in portraits:
            with archive.open("assets/res/" + path) as entry:
                assert entry.read(8) == b"\x89PNG\r\n\x1a\n", path
    runtime.globals().layouts = runtime.table_from(layout_names)
    for name, source in sources.items():
        runtime.execute(f'package.preload["scripts/{name}"] = assert(loadstring(...))', source)
    runtime.execute((Path(__file__).with_name("verify_gameplay_formation.lua")).read_text(encoding="utf-8"))
    print(json.dumps({"layout_byte_matches": len(packaged_layouts), "widget_contracts": len(LAYOUTS),
                      "portrait_png_signatures": len(portraits), "equipment_png_signatures": len(gear),
                      "complete_modules": len(list(modules.keys())), "item_png_signatures": len(icons),
                      "lua_implementation": runtime.lua_implementation, "apk_entries_with_crc": len(entries)}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("apk", type=Path)
    parser.add_argument("assets", type=Path)
    args = parser.parse_args()
    verify(args.apk, args.assets)
