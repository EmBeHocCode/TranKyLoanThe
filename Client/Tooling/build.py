"""Build an isolated local APK to check the existing Cocos login layout on MSI."""

import argparse
import hashlib
import ipaddress
import json
import os
import re
import shutil
import ssl
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path, PurePosixPath
from urllib.parse import urlsplit


PROJECT = Path(__file__).resolve().parents[1]
REBUILD = PROJECT.parent
SOURCES = json.loads((REBUILD / "Resources/sources.json").read_text(encoding="utf-8"))
sys.path.insert(0, str(REBUILD / "Tools"))
import content
from resource_index import hud_mapping, hud_revision, hero_models
from ui_preview import dependencies, asset_path
WORKSPACE = content.root()
DEVELOPMENT = json.loads((REBUILD / "Config/Development.json").read_text(encoding="utf-8"))
DEFAULT_ENDPOINT = DEVELOPMENT["urls"]
ANDROID = PROJECT / "src/Android"
LUA = PROJECT / "src/Lua"
RES_RAW = WORKSPACE / SOURCES["referenceResources"]
RES_OUTPUT = WORKSPACE / SOURCES["processedResources"]
LAYOUTS_OUTPUT = WORKSPACE / SOURCES["processedLayouts"]
LUA_REFERENCE = WORKSPACE / SOURCES["referenceLua"]
LAYOUTS = (
    "UI_heroDetail_skill", "UI_main_paomadeng",
    "UI_Decompose_MainPanel", "UI_Decompose_ListCell", "UI_Decompose_RefineryPanel",
    "UI_Decompose_Slot5", "UI_Decompose_Slot10", "UI_Decompose_RefinerySelectPanel",
    "UI_Decompose_RefinerySelectCell",
    "UI_login_main", "UI_login_login", "UI_login_serverPanel_new",
    "UI_login_serverItem_new", "UI_login_serverListItem_new", "UI_login_loginedServerItem",
    "UI_login_connectHintPanel", "UI_login_download",
    "UI_story_special", "UI_createUser", "UI_main_head", "UI_main_resource", "UI_main_bottom",
    "UI_main_name","UI_main_name2", "UI_main_flex", "UI_main_more",
    "UI_head_bg", "UI_head_formation", "UI_head_settings", "UI_head_setButton", "UI_head_quicken", "UI_emptyBag_Cell",
    "UI_head_changeName", "UI_head_avatarBox", "UI_head_avatarBox_item", "UI_Shop_Buy",
    "UI_head_display_setting", "UI_head_display_setting_setButton",
    "UI_heroFormation_main", "UI_heroFormation_mainItem", "UI_heroFormation_choose", "UI_heroFormation_chooseItem",
    "UI_heroFormation_armChooseItem_title", "UI_heroFormation_unionLock", "UI_Bag_heroPanel", "UI_Bag_heroCell",
    "UI_Bag_ArmPanel", "UI_cuplicate_choose",
    "UI_cuplicate_InfoPanel_common", "UI_cuplicate_InfoPanel_elite",
    "UI_gofood_intro", "UI_gofood_chose", "UI_gofood_chosecell", "UI_login_loading", "UI_Mail",
)
ORIGINAL_SCRIPTS = (
    "version.lua",
    "game/modules/login/LoginLoginPanel.lua",
    "game/modules/createUser/CreateUserScene.lua",
    "game/modules/main/town/MainTownNpcItem.lua",
    "game/dbReader/LevelUpExpReader.lua",
    "ui/TabButtonList.lua",
    "game/modules/story/specialText/StorySpecialTextPanel.lua",
    "game/modules/smallGame/enterView/EnterViewMainPanel.lua",
    "i18n/zh_CN/Properties.lua",
    "ui/LabelTyperDecorate.lua",
    "ui/UIEffectUtil.lua",
    "ui/progressBar/CustomProgressBar.lua",
    "ui/UILang.lua",
)
GAMEPLAY_SOUNDS = (
    "sound/bgm_main01.mp3", "sound/UI_normal_click.mp3", "sound/UI_fuben.mp3", "sound/AMB_zhanchang.mp3",
    "sound/UI_shaizi.mp3", "sound/UI_tongyongdianji2.mp3", "sound/TX_nanzhujuedc.mp3", "sound/TX_nvzhujuedc.mp3",
    "sound/bgm_main02.mp3",
)
# Resolve UI event IDs through the baseline sound reader at runtime. No
# guessed mapping between a button and a similarly named audio file.
GAMEPLAY_SOUNDS = sorted(set(GAMEPLAY_SOUNDS) | {
    "sound/" + path.name for path in (RES_RAW / "sound").glob("UI_*.mp3")
    if re.fullmatch(r"UI_[A-Za-z0-9_.-]+\.mp3", path.name)
})
ATLAS_FOLDERS = {
    "UI_createUser": ("createUser", ".pvr.ccz"),
    "UI_main": ("main", ".pvr.ccz"),
    "heroFormation": ("heroFormation", ".png"),
    "UI_activity": ("activity", ".pvr.ccz"),
    "UI_cuplicate": ("cuplicate", ".pvr.ccz"),
    "shop": ("shop", ".pvr.ccz"),
}
RUNTIME_RESOURCES = {
    "jsonUI/publicSource/big/big_bg_createUser.jpg",
    "jsonUI/uiSourcePkg/UI_createUser.pvr.ccz",
    "jsonUI/uiSourcePkg/UI_main.pvr.ccz",
    "spineRes/effect/xuanjiangchangjing.atlas",
    "spineRes/effect/xuanjiangchangjing.json",
    "spineRes/effect/xuanjiangchangjing.pvr.ccz",
    "jsonUI/publicSource/big/big_bg_main_zao_1.jpg",
    "jsonUI/publicSource/big/big_bg_main_zao_2.jpg",
    "jsonUI/publicSource/big/big_bg_main_wan_1.jpg",
    "jsonUI/publicSource/big/big_bg_main_wan_2.jpg",
    "gameImage/icon/hero/nanzhuchuji.png",
    "gameImage/icon/hero/nvzhuchuji.png",
    "jsonUI/publicSource/big/big_bg_main.pvr.ccz",
    "jsonUI/publicSource/big/big_bg_main2.pvr.ccz",
    "jsonUI/uiSourcePkg/heroFormation.png",
    "gameImage/number/VIP.pvr.ccz",
    "gameImage/number/quicken.pvr.ccz",
    "gameImage/number/quicken_window.pvr.ccz",
    "gameImage/number/bigvip.pvr.ccz",
    "jsonUI/publicSource/big/public_big_dengjilibao.pvr.ccz",
    "gameImage/number/battle.pvr.ccz",
}
for stem in ("nanzhujue", "nvzhu"):
    RUNTIME_RESOURCES.update((
        f"spineRes/hero/{stem}.json", f"spineRes/hero/{stem}1.atlas",
        f"spineRes/hero/{stem}1.pvr.ccz", f"spineRes/hero/{stem}.pvr.ccz",
    ))
for effect in ("nvzhuchuchangTX_zi", "nanzhuchuchangTX_zi", "dengluxuanjueTX_01", "dengluxuanjueTX_02"):
    RUNTIME_RESOURCES.update(f"ArmatureRes/createUser/{effect}.{extension}"
                             for extension in ("pvr.ccz", "plistb", "xmlb"))
for loading_effect in ("shuaxindaiji", "chuchangyunTX", "loadingjindutiaoTX", "loadingjindutiaoTX_guangbiao"):
    RUNTIME_RESOURCES.update(f"ArmatureRes/common/{loading_effect}.{ext}" for ext in ("pvr.ccz", "plistb", "xmlb"))
# Native SpiritItemIcon consumes complete original triplets via CCArmatureDataManager.
for effect in sorted((RES_RAW / "ArmatureRes/spirit").glob("*.xmlb")):
    group = [effect.with_suffix("." + ext) for ext in ("xmlb", "plistb", "pvr.ccz")]
    if all(part.is_file() and part.stat().st_size for part in group):
        RUNTIME_RESOURCES.update(part.relative_to(RES_RAW).as_posix() for part in group)
for effect in ("baowuhecheng_languang_1", "baowuhecheng_fazhen_1"):
    RUNTIME_RESOURCES.update(f"ArmatureRes/decompose/{effect}.{ext}" for ext in ("pvr.ccz", "plistb", "xmlb"))
RUNTIME_RESOURCES.update(f"ArmatureRes/bag/hechenganniuTX.{ext}" for ext in ("pvr.ccz", "plistb", "xmlb"))
RUNTIME_RESOURCES.update(f"gameImage/copyRoad/road_bg{i}.jpg" for i in range(1,6))
RUNTIME_RESOURCES.update(p.relative_to(RES_RAW).as_posix()
                         for p in (RES_RAW / "gameImage/body").glob("*.pvr.ccz"))
RUNTIME_RESOURCES.update(p.relative_to(RES_RAW).as_posix()
                         for p in (RES_RAW / "gameImage/copyBg").glob("*.jpg"))
for source in (RES_RAW / "ArmatureRes/sceneEffect").glob("*.xmlb"):
    RUNTIME_RESOURCES.update(f"ArmatureRes/sceneEffect/{source.stem}.{ext}"
                             for ext in ("pvr.ccz", "plistb", "xmlb"))
for name in ("fubensuipianTX_1", "fubensuipianTX_2", "fubenjian",
             *(p.stem for p in (RES_RAW / "ArmatureRes/copy").glob("fubenjianzhu_*.xmlb"))):
    RUNTIME_RESOURCES.update(f"ArmatureRes/copy/{name}.{ext}" for ext in ("pvr.ccz","plistb","xmlb"))
for effect in ("effect_icon","frame_9","frame_10"):
    RUNTIME_RESOURCES.update(f"ArmatureRes/common/{effect}.{ext}" for ext in ("xmlb","plistb","pvr.ccz"))
for effect in ("jiemianTX_yinbi", "jiemianTX_yuanbao"):
    RUNTIME_RESOURCES.update(f"ArmatureRes/main/{effect}.{ext}" for ext in ("pvr.ccz", "plistb", "xmlb"))
for pattern in ("*touxiangkuang*.pvr.ccz", "*TX_touxiang*.pvr.ccz"):
    for texture in (RES_RAW / "ArmatureRes/common").glob(pattern):
        RUNTIME_RESOURCES.update(f"ArmatureRes/common/{texture.name[:-8]}.{ext}"
                                 for ext in ("pvr.ccz", "plistb", "xmlb"))
def run(*command):
    subprocess.run([str(argument) for argument in command], check=True)


def only_file(root, filename):
    (file,) = root.rglob(filename)
    return file


def layout_images(widget):
    for option in widget["options"].values():
        if not isinstance(option, dict) or not option.get("path"):
            continue
        name = option["path"].replace("\\", "/")
        if option.get("resourceType") == 2 and "/EditorDefaultRes/GUI/" in name:
            # Only accept an existing, local editor fallback, never a drive path from metadata.
            fallback = "GUI/" + PurePosixPath(name).name
            if re.fullmatch(r"GUI/[\w-]+\.png", fallback) and (RES_OUTPUT / fallback).is_file():
                yield fallback
        elif option.get("resourceType") == 0:
            if ":" in name or name.startswith("/") or ".." in PurePosixPath(name).parts:
                raise ValueError("Invalid relative resource in layout")
            yield name if name.startswith(("GUI/", "jsonUI/")) else "jsonUI/" + name
    for child in widget.get("children", ()):
        yield from layout_images(child)


# Complete, locally supplied controllers. Only register modules with reviewed
# entry points. The build never follows arbitrary network/SDK dependencies.
CONTROLLERS = (
    "ui.rotateList.BaseRotateList",
    "game.modules.main.userinfo.MainUserInfo",
    "game.modules.main.town.MainTown",
    "game.modules.fashion.FashionPanel",
    "game.modules.fashion.FashionGiftPanel",
    "game.modules.fashion.FashionStrengthPanel",
    "game.modules.uiModule.ResourcesFreeCombineUI",
    "game.modules.uiModule.resourcesUI.ResourcesCell",
    "game.modules.fashion.FashionItem",
    "game.modules.fashion.FashionProxy",
    "game.modules.uiModule.IntroductionPanel",
    "game.gamedata.FashionBrightBookData",
    "game.modules.fashionBrightBook.component.FashionBrightBookAttrInfoCell",
    "game.modules.fashionBrightBook.component.FashionBrightBookAttrTip",
    "game.modules.fashionBrightBook.component.FashionBrightBookBagCell",
    "game.modules.fashionBrightBook.component.FashionBrightBookDragSlot",
    "game.modules.fashionBrightBook.component.FashionBrightBookDragSlotItem",
    "game.modules.fashionBrightBook.component.FashionBrightBookGiftInfoCell",
    "game.modules.fashionBrightBook.component.FashionBrightBookLineCell",
    "game.modules.fashionBrightBook.component.FashionBrightBookListItem",
    "game.modules.fashionBrightBook.component.FashionBrightBookPreviewCell",
    "game.modules.fashionBrightBook.component.FashionBrightBookSlotItem",
    "game.modules.fashionBrightBook.dto.BagItemDTO",
    "game.modules.fashionBrightBook.dto.GiftDTO",
    "game.modules.fashionBrightBook.dto.LineDTO",
    "game.modules.fashionBrightBook.dto.SlotDTO",
    "game.modules.fashionBrightBook.FashionBrightBookPanel",
    "game.modules.fashionBrightBook.FashionBrightBookPreviewPanel",
    "game.modules.fashionBrightBook.FashionBrightBookProxy",
    "game.modules.fashionBrightBook.FashionBrightUnlockGiftPanel",
    "game.modules.formation.FormationPanel",
    "game.modules.formation.FormationSlot",
    "game.modules.formation.FormationSlotLock",
    "game.modules.formation.FormationItem",
    "game.modules.formation.DragFormationItem",
    "game.modules.formation.FormationProxy",
    "game.gamedata.FormationData",
    "game.manager.DragManager",
    "game.modules.heroFormation.HeroChoosePanel",
    "game.modules.heroFormation.component.HeroChooseItem",
    "game.modules.heroFormation.HeroDetailPanel",
    "game.modules.heroFormation.component.attr.HeroAttrUIAdapter",
    "game.modules.heroFormation.component.attr.AttrItemAttr",
    "game.modules.heroFormation.component.attr.AttrItemSkill",
    "game.modules.heroFormation.component.attr.AttrItemAwake",
    "game.modules.heroFormation.component.attr.AttrItemGift",
    "game.modules.heroFormation.component.attr.AttrItemUnion",
    "game.modules.heroFormation.component.attr.AttrItemDes",
    "game.consts.RichTextConst",
    "utils.RichTextUtil",
    "game.dbReader.AffixReader",
    "game.modules.heroFormation.FormationDetailView",
    "game.modules.heroFormation.FormationDetailViewTrainPanel",
    "game.modules.heroFormation.FormationDetailViewEquipPanel",
    "game.modules.heroFormation.FormationDetailViewRightCell",
    "game.modules.heroFormation.FormationDetailUnionView",
    "game.modules.heroFormation.HeroUnionPanel",
    "game.modules.heroFormation.HeroConditionUnionPanel",
    "game.modules.heroFormation.component.HeroConditionUnionCell",
    "game.modules.hero.HeroUtil",
    "game.struct.heroIcon.BaseHeroIcon",
    "game.struct.icon.BaseSkillIcon",
    "game.modules.heroFormation.component.attr.AttrItemUnionItem",
    "game.struct.hero.UnionInfo",
    "game.consts.ColorConst",
    "game.modules.heroFormation.FormationScene",
    "game.modules.heroFormation.FormationDetailViewUIEffectUtil",
    "game.modules.heroFormation.component.HeroArmSlotGroup",
    "game.consts.HeroConst",
    "game.modules.arm.ArmSelectPanel",
    "game.modules.arm.ArmSelectItem",
    "game.modules.arm.ArmExtMainPanel",
    "game.consts.ArmConst",
    "game.dbReader.EquipLvUpReader",
    "game.modules.arm.component.ArmStrengthUIAdapter",
    "game.modules.arm.component.ArmAdvanceUIAdapter",
    "game.struct.itemIcon.MaterialIcon",
    "ui.progressBar.ProgressBarAdapter",
    "game.modules.arm.component.ArmAttCell",
    "game.modules.arm.component.ArmInfoUIAdapter",
    "ui.itemsTipsUI.arm.components.ArmDetailCell",
    "ui.itemsTipsUI.arm.components.ArmDetailInfoCell",
    "game.modules.heroFormation.component.HeroLvUpUIAdapter",
    "game.modules.heroFormation.component.HeroProgressUIAdapter",
    "game.modules.heroFormation.component.HeroProgressHeroSlot",
    "game.modules.heroFormation.component.HeroProgressItemSlot",
    "game.modules.heroFormation.component.HeroLvUpItemIcon",
    "game.struct.itemIcon.BaseItemIcon",
    "game.consts.ItemQualityConst",
    "game.consts.ItemIconSizeTypeConst",
    "game.consts.PriceTypeConst",
    "game.modules.headFrame.ChangeHeadFramePanel",
    "game.modules.headFrame.item.HeadFrameNode",
    "game.consts.HeadFrameConst",
    "game.modules.main.menu.MainMenu",
    "game.modules.main.menu.MainMenuProxy",
    "game.modules.main.menu.FuncMenu",
    "game.modules.main.menu.FuncMenuProxy",
    "game.modules.main.activityMenu.ActivityMenu",
    "game.modules.main.activityMenu.SecondaryPageLayout",
    "game.modules.main.broadcast.BroadcastViewTop",
    "game.struct.itemIcon.SpiritItemIcon",
    "game.modules.activity.ActivityPanel",
    "game.modules.activity.btn.ActivityListBtnCell",
    "game.modules.activity.cell.ActivityRewardCell",
    "game.modules.activity.actGrowUp.ActivityGrowUpItem",
    "game.modules.activity.actGrowUp.ActivityGrowUpCell",
    "game.modules.activity.actGrowUp.ActivityGrowUpProxy",
    "ui.PriceIcon",
    "game.struct.fashionIcon.FashionIcon",
    "game.modules.quicken.QuickenPanel",
    "game.modules.quicken.QuickWindow",
    "game.modules.userInfo.item.UserSetItem",
    "ui.BaseNumberImage",
    "game.modules.bag.BagConst.BagConsts",
    "game.modules.bag.BaseBagPanel", "game.modules.bag.BaseBagProxy",
    "game.modules.uiModule.spendGold.SpendGoldPanel",
    "game.modules.bag.bagItem.BagItemPanel",
    "game.modules.bag.bagItem.BagItemOneClickTipsPanel",
    "game.modules.bag.bagItem.BagItemOneClickTipsCell",
    "game.modules.bag.components.bagFragmentSell.BagFragmentSellPanel",
    "game.modules.bag.components.bagFragmentSell.BagFragmentSellProxy",
    "game.modules.bag.components.bagFragmentSell.BagFragmentSellCell",
    "game.modules.bag.components.bagSellChoosePanel.BagSellChoosePanel",
    "game.modules.bag.bagItem.BagItemCell",
    "game.modules.bag.bagItem.BagItemProxy",
    "game.modules.bag.components.bagGuide.BagGuidePanel",
    "game.modules.bag.components.bagGuide.BagGuideCell",
    "ui.BaseGuideCell",
    "game.struct.link.LinkDto",
    "game.modules.copy.CopyConsts",
    "game.modules.copy.CopyProxy",
    "game.dbReader.BackgroundReader",
    "game.dbReader.PictureOffsetReader",
    "game.modules.copy.copyPanel.CopyPanel",
    "game.modules.copy.copyPanel.CopyBgSprite",
    "game.modules.copy.copyPanel.CopyBgCell",
    "game.modules.copy.copyPanel.CopyRoadSprite",
    "game.modules.copy.copyPanel.CopyPointItem",
    "game.modules.copy.copyInfo.CopyInfo",
    "game.modules.copy.copyInfo.BaseCopyInfoSprite",
    "game.modules.copy.copyInfo.NormalCopyInfoSprite",
    "game.modules.copy.copyInfo.EliteCopyInfoSprite",
    "game.modules.copy.common.DropItemCell_noName",
    "game.modules.copy.copyInfo.StarConditionCell",
    "game.dbReader.CopyStarConditionReader",
    "lib.BitArray", "lib.CircularQueue",
    "game.modules.decompose.DecomposePanel", "game.modules.decompose.buttonCell.DecomposeButtonsCell",
    "game.modules.decompose.decomposeConst.DecomposeConst",
    "game.modules.decompose.refinery.RefineryItemPanel", "game.modules.decompose.refinery.RefinerySlot",
    "game.modules.decompose.refinery.RefinerySelectPanel",
    "game.modules.decompose.DecomposeProxy", "game.modules.decompose.refinery.RefineryCollectPanel",
    "game.modules.decompose.refinery.RefineryCollectCell",
    "game.modules.main.menu.MainTipsMoreItem",
    "game.modules.bag.bagSoul.sweep.BagSoulFragmentSweepPanel",
    "game.modules.bag.bagSoul.sweep.BagSoulFragmentSweepConfirmPanel",
    "game.modules.heroFormation.component.attr.AttrItemAura",
    "game.modules.shop.BaseShopView", "game.modules.shop.soulShop.SoulShopView",
    "game.consts.ShopConst",
    "game.modules.shop.components.quick.ShopQuickPanel", "game.modules.shop.components.quick.ShopQuickChooseCell",
    "game.consts.IconTipTypeConst", "ui.PageNavigatorUI", "game.struct.itemIcon.FragmentItemIcon",
    "game.modules.bag.bagSoul.sweep.BagSoulFragmentSweepCell",
    "game.modules.heroFormation.component.HeroStarUpUIAdapter",
    "game.dbReader.HeroDestinyReader",
    "game.modules.heroFormation.component.HeroGuideUIAdapter",
    "game.modules.heroFormation.component.HeroEvaluateUIAdapter",
    "ui.itemsTipsUI.soul.components.HeroFragmentGuideCell",
    "game.struct.copy.CopyChapterDto",
    "game.dbReader.CurrentConfigReader",
    "game.modules.copy.CopyFresherRewardPanel",
    "game.struct.item.TemplateItem",
    "game.modules.copy.copySelectPanel.CopySelectPanel",
    "game.modules.copy.copySelectPanel.NormalCopySelectSprite",
    "game.modules.copy.copySelectPanel.NormalCopySelectListItem",
    "game.modules.copy.copySelectPanel.NormalCopySelectListItem_bg",
    "game.modules.copy.copySelectPanel.NormalCopySelectListItem_line",
    "game.struct.ListViewUnfixedWidthDto",
    "game.consts.LinkGuideConst",
    "game.consts.LinkTargetTypeConst",
    "game.modules.bag.bagItem.BagItemFragmentCell",
    "game.modules.bag.bagItem.BagItemQualityCell",
    "game.modules.bag.components.bagEmpty.BagEmptyPanel",
    "game.modules.bag.components.bagEmpty.BagEmptyCell",
    "game.modules.bag.bagSoul.BagSoulPanel",
    "game.modules.bag.bagSoul.BagSoulCell",
    "game.modules.bag.bagSoul.BagSoulFragmentCell",
    "game.modules.bag.bagArm.BagArmPanel",
    "game.modules.bag.bagArm.BagArmCell",
    "game.modules.bag.bagArm.BagFragmentCell",
    "game.modules.bag.components.bagFragmentCompose.BagFragmentCompose",
    "ui.BaseItemBatchUsePanel",
    "game.modules.bag.components.bagItemChoose.BagItemChoosePanel",
    "game.modules.bag.components.bagItemChoose.BagChooseCell",
    "game.consts.QualityColourConst",
    "game.consts.ItemConsts",
    "game.manager.MotionManager",
    "utils.TimeUtil",
    "utils.Util",
    "game.battle.fight.shaders",
    "ui.LessTimeLabelAdapter",
)


def stage_controllers(archive):
    layouts = set(LAYOUTS)
    modules = {}
    for name in CONTROLLERS:
        stem = name.split(".")[-1]
        if stem in modules.values():
            raise ValueError(f"Duplicate controller name {stem}")
        modules[name] = stem
        source = (LUA_REFERENCE / (name.replace(".", "/") + ".lua")).read_text(encoding="utf-8-sig")
        code = re.sub(r"--\[\[.*?\]\]", "", source, flags=re.S)
        code = re.sub(r"--[^\n]*", "", code)
        layouts.update(re.findall(r"""g\.baseJsonUI:new\(\s*["'](UI_[A-Za-z0-9_]+)["']""", code))
        archive.writestr(f"assets/scripts/controllers/{stem}.lua",
                         "return function(...)\n" + source + "\nend\n", compress_type=zipfile.ZIP_DEFLATED)
    archive.writestr("assets/scripts/controllers/index.lua", "return {\n" + "".join(
        f'    ["{name}"] = "{stem}",\n' for name, stem in modules.items()) + "}\n")
    return sorted(layouts)


def asset_files(layouts, hud_paths, layout_frames):
    yield "scripts/vi_VN.lua", REBUILD / "Config/Localization/vi_VN.lua"
    for script in LUA.glob("*.lua"):
        yield f"scripts/{script.name}", script
    for name in ORIGINAL_SCRIPTS:
        yield f"scripts/{name}", LUA_REFERENCE / name
    resources = set()
    atlas_frames = {}
    for name, (folder, extension) in ATLAS_FOLDERS.items():
        stem = f"jsonUI/uiSourcePkg/{name}"
        resources.update((stem + ".plist", stem + extension))
        plist=stem+".plist"
        texture,atlas=content.checked_plist(plist,(RES_RAW/plist).read_bytes())
        if texture!=stem+extension:
            raise ValueError("UI atlas texture mismatch: "+name)
        for frame in atlas["frames"]:
            reference=f"jsonUI/uiSource/{folder}/{frame}"
            if reference in atlas_frames:
                raise ValueError("Ambiguous UI atlas reference: "+reference)
            atlas_frames[reference]={"plist":plist,"frame":frame,"texture":texture}
    for name in layouts:
        path = f"jsonUI/{name}.pb"
        yield f"res/{path}", RES_RAW / path
        parsed = json.loads((LAYOUTS_OUTPUT / (path + ".json")).read_text(encoding="utf-8"))
        images=set(layout_images(parsed["widgetTree"]))
        # Two elite widgets reference the editor publish folder. The on-device
        # adapter binds the verified frame in the loaded UI_cuplicate atlas.
        if name=="UI_cuplicate_InfoPanel_elite":
            published="jsonUI/publish/uiSource/cuplicate/cuplicate_bg_reward.png"
            canonical=published.replace("/publish/", "/")
            if published not in images or canonical not in atlas_frames:
                raise ValueError("Unverified elite reward background")
            images.remove(published)
            layout_frames.setdefault(path,{})[canonical]=atlas_frames[canonical]
        # In the baseline these editor references are replaced by the
        # native PVR and the per-page icons in FashionBrightBookLineCell.
        if name=="UI_bright_book_bg":
            left="jsonUI/publicSource/big/public_big_mingjian_zuo"
            images.remove(left+".png")
            images.add(left+".pvr.ccz")
        if name=="UI_bright_book_line_cell":
            images.difference_update(("jsonUI/6.png","jsonUI/num_6.png"))
        resources.update(images)
        for kind,reference in dependencies(parsed):
            ref=asset_path(reference)
            if kind not in (0,1) or not ref:
                continue
            relative=ref if ref.startswith("jsonUI/") else "jsonUI/"+ref
            if relative not in atlas_frames:
                continue
            if kind==0 and any((base/relative).is_file() for base in (RES_OUTPUT,RES_RAW)):
                continue
            layout_frames.setdefault(path,{})[relative]=atlas_frames[relative]
    resources.update((
        "jsonUI/uiSource/chat/chat_inputBg.png",
        "spineRes/effect/Loading11.json",
        "spineRes/effect/Loading11.atlas",
        "spineRes/effect/Loading11.png",
        "ArmatureRes/common/Loading11_effect.pvr.ccz",
        "ArmatureRes/common/Loading11_effect.plistb",
        "ArmatureRes/common/Loading11_effect.xmlb",
        "database/sound.db",
        "database/dialog.db",
        "database/spine.db",
        "database/common.db",
        "database/current_config.db",
        "database/mission.db",
        "database/achievement.db",
        "database/main_pop.db",
        "jsonUI/publicSource/bg/public_bg_legend.png",
        "jsonUI/publicSource/icon/public_icon_zhanhunbag.png",
        "database/fashion.db",
        "database/skin.db",
        "database/hero_model.db",
        "database/dress_hero.db",
        "database/player_title.db",
        "database/brightBook.db",
        "database/activity_yuanxiao.db",
        "database/hero.db", "database/hero_destiny.db", "database/hero_aura.db",
        "database/hero_progress.db",
        "database/hero_interface.db",
        "database/affix.db",
        "database/herogift.db",
        "database/hero_union.db",
        "database/bag.db",
        "database/vip.db",
        "database/raffle.db",
        "database/item.db",
        "database/item_normal.db",
        "gameImage/heroBag/yishangzhen.png",
        "database/level_up_exp.db",
        "database/level_limit.db",
        "database/equip_lv_up.db",
        "jsonUI/publicSource/word/public_word_jichushuxing.png",
        "jsonUI/publicSource/icon/public_icon_nu.png",
        "jsonUI/publicSource/icon/public_icon_pu.png",
        "jsonUI/publicSource/word/public_word_jianjie2.png",
        "jsonUI/publicSource/word/public_word_tianfu.png",
        "jsonUI/publicSource/word/public_word_zhuanshubaowu.png",
        "jsonUI/publicSource/word/public_word_jiban.png",
        "jsonUI/publicSource/bg/public_bg_tianfudi.png",
        "jsonUI/publicSource/word/public_word_jinglianshuxing.png",
        "database/activity.db",
        "database/priceicon.db",
        "gameImage/number/bigvip.plist",
        "jsonUI/publicSource/icon/public_icon_lingqu.png",
        "database/avatar_box.db",
        "database/function_button.db",
        "database/function_node.db",
        "database/copy.db",
        "database/copy_small.db",
        "database/background.db",
        "database/picture_offset.db",
        "jsonUI/publicSource/bg/public_bg_copyName.png",
        "jsonUI/publicSource/word/public_word_title_putongfuben.png",
        "jsonUI/publicSource/word/public_word_title_jingyingfuben.png",
        "jsonUI/publicSource/word/public_word_title_richangfuben.png",
        "jsonUI/publicSource/word/public_word_cuplicate_icon_reach.png",
        "jsonUI/publicSource/word/public_word_cuplicate_icon_undone.png",
        "database/link_config.db",
        "database/heroLegend.db",
        "database/shop.db", "database/refine_menu.db",
        "database/smallGame.db",
        "spineRes/effect/xuanjiangchangjing.json",
        "spineRes/effect/xuanjiangchangjing.atlas",
        "spineRes/effect/xuanjiangchangjing.pvr.ccz",
        "jsonUI/publicSource/bg/public_bg_inputBg.png",
        "jsonUI/publicSource/word/public_word_yiyongyou.png",
        "jsonUI/publicSource/bg/public_bg_quickenwindow_bg.png",
        "gameImage/icon/item/quicken_window_off.png",
        "jsonUI/uiSource/main/main_plus2.png",
        "gameImage/number/quicken.plist",
        "gameImage/number/quicken_window.plist",
        "gameImage/number/VIP.plist",
        "gameImage/number/battle.plist",
    ))
    resources.update(RUNTIME_RESOURCES)
    # Additional quality effects are optional, but an incomplete armature
    # must never enter the native loader or replace the matching static frame.
    for name in ("frame_11","frame_12","xuanjinzhuangbeiTX_kuang"):
        group=[f"ArmatureRes/common/{name}.{ext}" for ext in ("xmlb","plistb","pvr.ccz")]
        if all((RES_RAW/key).is_file() for key in group):
            resources.update(group)
    for suffix in ("bg","cheng","hong","jin","anjin","zijin","caijin_down","panjin","liujin","xuanjin","bg_xuanjin"):
        clip="ArmatureRes/common/bright_book_"+suffix
        files=[clip+"."+ext for ext in ("xmlb","plistb","pvr.ccz")]
        if all((RES_RAW/key).is_file() for key in files):
            for key in files:
                yield "res/"+key,RES_RAW/key
    # Slots and lines are replaced by controller data. Validate all referenced
    # icons for this reader, including later pages, rather than bundling a sample.
    for image in sorted((RES_OUTPUT/"gameImage/icon/bright_book").glob("*.png")):
        content.png(image.read_bytes())
        yield "res/gameImage/icon/bright_book/"+image.name,image
    resources.update(f"gameImage/priceIcon/{key}.png" for key in ("coppericon","goldicon","execution","herosoulicon"))
    resources.update(hud_paths)
    resources.update(GAMEPLAY_SOUNDS)
    avatar_folder = RES_RAW / "jsonUI/publicSource/avatar_box"
    resources.update(f"jsonUI/publicSource/avatar_box/{icon.name}" for icon in avatar_folder.glob("*.png"))
    resources.update(f"gameImage/frame/frame_{number}.png" for number in range(1, 14))
    resources.update(f"jsonUI/uiSource/heroDetail/heroDetail_starBg{i}.png" for i in range(1,6))
    resources.add("jsonUI/publicSource/main_button/function_bianjie.png")
    resources.add("jsonUI/publicSource/word/public_word_wujianghuishou.png")
    resources.add("jsonUI/publicSource/word/public_word_aura.png")
    resources.add("jsonUI/publicSource/word/public_word_wujiangshangdian.png")
    resources.update(("gameImage/frame/item/item_fragment.png", "gameImage/priceIcon/herosoulicon_6.png"))
    resources.add("jsonUI/publicSource/button/public_button_shop_hunYu.png")
    resources.add("gameImage/frame/frame_9Accessories.png")
    resources.update(f"gameImage/frame/frame_treasure_{number}.png" for number in range(10,14))
    resources.add("jsonUI/publicSource/icon/public_icon_fazhen2.png")
    resources.add("jsonUI/publicSource/word/public_word_kongbai.png")
    resources.add("jsonUI/publicSource/icon/public_icon_loadinglogo.png")
    resources.add("jsonUI/publicSource/bg/public_bg_qipaotanchu.png")
    secondary_bg = "jsonUI/publicSource/bg/public_bg_gengduotanchu.png"
    resources.add(secondary_bg)
    for name in sorted(resources):
        # The 4199 level gift header has only a runtime PVR payload. Its controller
        # loads that exact path. Do not relabel the wrapped PVR as PNG.
        if name == "jsonUI/publicSource/big/public_big_dengjilibao.png" and not (RES_OUTPUT / name).is_file():
            continue
        exported = RES_OUTPUT / name
        original = RES_RAW / name
        if not original.is_file() and not exported.is_file() and (
                name in atlas_frames or name == "jsonUI/publicSource/public_bg4.png"):
            continue
        file = exported if exported.is_file() else original
        if name in hud_paths or name == secondary_bg:
            if name.endswith(".png"):
                content.png(file.read_bytes())
            elif not file.stat().st_size:
                raise ValueError("Empty HUD animation: "+name)
        with file.open("rb") as stream:
            if (stream.read(4) == b"\xfe" * 4 and name not in RUNTIME_RESOURCES
                    and name not in hud_paths and not name.startswith("jsonUI/")):
                raise ValueError(f"Readable resource required: {name}")
        yield f"res/{name}", file


def sound_script():
    return "return {" + ",".join(f'["{path}"]=true' for path in GAMEPLAY_SOUNDS) + "}\n"


def appearance_revisions(reader, digest):
    projection=content.default_fashion(reader,digest) if reader else {}
    source=projection.get("wardrobe")
    if not source:
        return "","",""
    strength=projection.get("fashionStrength")
    strength_hash=hashlib.sha256(content.canonical(strength).encode()).hexdigest() if strength else ""
    book=projection.get("brightBook")
    book_hash=hashlib.sha256(content.canonical(book).encode()).hexdigest() if book else ""
    # Match the server's typed property order, independent of JSON key order in the export.
    def fields(row,names):
        return {k[0].upper()+k[1:]:row[k] for k in names}
    rules=dict(Defaults=[fields(r,("maleTemplateId","femaleTemplateId","initialQuality","fashionId"))
                         for r in sorted(source["defaults"],key=lambda x:x["maleTemplateId"])],
               LevelFactor=source["levelFactor"],
               Outfits=[fields(r,("id","builtIn","seconds","canStrengthen")) for r in source["outfits"]])
    return hashlib.sha256(json.dumps(rules,separators=(",",":")).encode()).hexdigest(),book_hash,strength_hash


def appearance_resources(reader, digest):
    if not reader and not digest:
        return {}
    if not reader or not digest:
        raise ValueError("Both appearance reader and SHA-256 are required")
    raw=reader.read_bytes()
    if hashlib.sha256(raw).hexdigest()!=digest.lower():
        raise ValueError("Appearance reader SHA-256 mismatch")
    doc=json.loads(raw,object_pairs_hook=content.unique)
    if doc.get("version")!=SOURCES["baselineVersion"] or doc.get("missing") not in ([],{}) or "error" in doc:
        raise ValueError("Incomplete or incompatible appearance reader")
    result={}
    required={f"bright_book/line_num{i}" for i in range(1,8)}
    for row in doc["tables"]["bright_book_map"]+doc["tables"]["bright_book_tab"]:
        required.update(row[k] for k in ("image_bg","slot_bg","line_icon","icon") if row.get(k))
        if row.get("type")=="1":
            required.add("bright_book/bright_frame_"+row["quality"])
    for key in required:
        if not re.fullmatch("bright_book/[a-zA-Z0-9_-]+",key) or not (RES_OUTPUT/"gameImage/icon"/(key+".png")).is_file():
            raise ValueError("Missing Bright Book texture: "+key)
    metadata=WORKSPACE/SOURCES["processedMetadata"]/"ArmatureRes/common"
    names={r["name_art_effect"] for r in doc["tables"]["fashion"] if r.get("name_art_effect")}
    files={p.name for p in (RES_RAW/"ArmatureRes/common").iterdir() if p.is_file()}
    for name in sorted(names):
        if not re.fullmatch(r"[A-Za-z0-9_-]+",name):
            raise ValueError("Invalid fashion title key")
        clips=json.loads((metadata/(name+".xmlb.json")).read_bytes())["animations"]
        if not any(a["name"]==name and any(m["name"]==name and m["duration"]>0
                   for m in a["movements"]) for a in clips):
            raise ValueError("Missing fashion title clip: "+name)
        for ext in ("xmlb","plistb","pvr.ccz"):
            path=f"ArmatureRes/common/{name}.{ext}"
            source=RES_RAW/path
            if source.name not in files or not source.stat().st_size:
                raise ValueError("Missing fashion title resource: "+path)
            result["res/"+path]=source
    # Resolve each sex separately. Keep native Spine, atlas and CCZ bytes.
    tables=doc["tables"]
    portraits={r["id"]:r for r in tables.get("spine_lh",[])}
    rigs={r["id"]:r for r in tables.get("spine",[])}
    selected=set()
    def include(folder,key,ext,optional=False):
        if not re.fullmatch(r"[A-Za-z0-9_-]+",key):
            raise ValueError("Invalid standing portrait key")
        relative=f"{folder}/{key}.{ext}"
        path=RES_RAW/relative
        if optional and not path.is_file():
            print("Missing optional standing background: "+relative)
            return
        if not path.is_file() or not path.stat().st_size:
            raise ValueError("Missing standing portrait: "+relative)
        result["res/"+relative]=path
    for row in tables["fashion"]:
        ids=row["lihui_id"].split(",")
        if len(ids)!=2 or not all(v.isdecimal() for v in ids):
            raise ValueError("Missing gendered portrait references")
        selected.update(map(int,ids))
    fashion_count=len(selected)
    selected.update(int(row["lh_id"]) for row in tables["hero"]
                    if row.get("lh_id","").isdecimal() and int(row["lh_id"])>0)
    for key in sorted(selected):
        portrait=portraits[key]
        rig=rigs[int(portrait["spine_id"])]
        include("spineRes/lihui",rig["json"],"json")
        for ext in ("atlas","pvr.ccz"):
            include("spineRes/lihui",rig["atlas"],ext)
        if portrait.get("png_name"):
            include("gameImage/lihui",portrait["png_name"],"pvr.ccz",optional=True)
    print(f"Standing portraits: {len(selected)}, including {fashion_count} fashion")
    wanted={int(v) for row in doc["tables"]["fashion"] for v in row.get("default_sound","").split(",") if v}
    sound_files={p.name:p for p in (RES_RAW/"sound").glob("*.mp3")}
    for row in doc["tables"].get("sound",[]):
        key=row["resource"]
        if row["id"] not in wanted or not re.fullmatch(r"AUDIO_[A-Za-z0-9_-]+",key):
            raise ValueError("Invalid fashion voice reference")
        voice=sound_files.get(key+".mp3")
        if voice:
            with voice.open("rb") as stream:
                header=stream.read(3)
            if header!=b"ID3" and not header.startswith(bytes.fromhex("fffb")):
                raise ValueError("Unknown voice format: "+key)
            result["res/sound/"+voice.name]=voice
    print(f"Fashion title effects: {len(names)} from {digest[:12]}")
    return result


def stage_assets(archive, probe_rules=False, pack=None, revision="", skill_reader=False, opponent_reader=False,
                 appearance=None, wardrobe_hash="", book_hash="", strength_hash="", update_gate=False):
    main = Path(__file__).with_name("bootstrap.lua") if update_gate else LUA / "entry.lua"
    for name in ("main.lua", "scripts/main.lua"):
        archive.writestr(f"assets/{name}", main.read_bytes().replace(b"\r\n",b"\n"))
    archive.writestr("assets/scripts/login_sounds.lua", sound_script())
    hud = hud_mapping(WORKSPACE / SOURCES["runtimeUnlockExport"], SOURCES["baselineVersion"])
    hud_paths = {path for entry in hud["entries"].values() for path in entry["paths"]}
    layout_frames={}
    staged_files = dict(asset_files(stage_controllers(archive), hud_paths, layout_frames))
    staged_files.update(appearance or {})
    archive.writestr("assets/layout-frames.json",content.canonical(layout_frames),compress_type=zipfile.ZIP_DEFLATED)
    missing = sorted(p for p in hud_paths if "res/"+p not in staged_files)
    if missing:
        raise ValueError("Missing HUD assets: "+str(missing))
    archive.writestr("assets/hud.json", content.canonical({"revision":hud_revision(hud),"mapping":hud}),
                     compress_type=zipfile.ZIP_DEFLATED)
    models,pending=hero_models(RES_RAW,WORKSPACE/SOURCES["processedMetadata"])
    for key in models:
        for ext in ("xmlb","plistb","pvr.ccz"):
            relative="ArmatureRes/hero/"+key+"."+ext
            staged_files["res/"+relative]=RES_RAW/relative
    badges={}
    for kind in ("country","career"):
        directory=RES_OUTPUT/"gameImage"/kind
        for path in sorted(directory.glob(kind+"_*.png")):
            if re.fullmatch(kind+r"_[0-9]+",path.stem):
                content.png(path.read_bytes())
                relative=path.relative_to(RES_OUTPUT).as_posix()
                staged_files["res/"+relative]=path
                badges[path.stem]=True
    archive.writestr("assets/hero-models.json",content.canonical(
        {"models":models,"pending":pending,"badges":sorted(badges)}),compress_type=zipfile.ZIP_DEFLATED)
    archive.writestr("assets/scripts/hero_visuals.lua",'return {wardrobeRevision="'+wardrobe_hash+'",brightBookRevision="'+book_hash+'",strengthRevision="'+strength_hash+'",models={'+",".join(
        f'["{name}"]=true' for name in sorted(models))+"},badges={"+",".join(
        f'["{name}"]=true' for name in sorted(badges))+"}}\n",compress_type=zipfile.ZIP_DEFLATED)
    print(f"Hero motion groups: {len(models)} packaged, {len(pending)} pending, {len(badges)} badges")
    if opponent_reader:
        staged_files["scripts/dev/campaign_opponents.lua"] = LUA / "dev/campaign_opponents.lua"
        for db in ("team.db","monster.db"):
            staged_files["res/database/"+db] = RES_RAW / "database" / db
    staged_files["res/database/skill.db"] = RES_RAW / "database/skill.db"
    if skill_reader:
        staged_files["scripts/dev/battle_skills.lua"] = LUA / "dev/battle_skills.lua"
        staged_files["res/database/fightBaseData.db"] = RES_RAW / "database/fightBaseData.db"
    for folder in ("jsonUI/uiSource/refinery","gameImage/copyBuilding","gameImage/copyRoad","gameImage/fresherReward",
                   "gameImage/functionName","jsonUI/publicSource/copy_word"):
        for image in sorted((RES_OUTPUT / folder).glob("*.png")):
            if re.fullmatch(r"[A-Za-z0-9_.-]+",image.stem) and image.read_bytes().startswith(b"\x89PNG\r\n\x1a\n"):
                staged_files[f"res/{folder}/{image.name}"]=image
    for icon in sorted(path for folder in ("item", "ArmSmall", "EquipSmall", "activity", "lead", "shop", "achieve", "heroLegend", "fashion", "skill", "awakeArmSmall", "TreSmall", "spiritSmall")
                       for path in (RES_OUTPUT / "gameImage/icon" / folder).glob("*.png")):
        if not re.fullmatch(r"[A-Za-z0-9_.-]+", icon.stem):
            continue
        with icon.open("rb") as stream:
            if stream.read(8) == b"\x89PNG\r\n\x1a\n":
                staged_files["res/" + icon.relative_to(RES_OUTPUT).as_posix()] = icon
    portraits = {}
    for original in sorted((RES_RAW / "gameImage/icon/hero").glob("*.png")):
        if not re.fullmatch(r"[A-Za-z0-9_.-]+", original.stem):
            continue
        path = original.relative_to(RES_RAW).as_posix()
        name = "res/" + path
        processed = RES_OUTPUT / path
        candidate = staged_files.get(name, processed if processed.is_file() else original)
        with candidate.open("rb") as stream:
            if stream.read(8) != b"\x89PNG\r\n\x1a\n":
                continue
        portraits["hero/" + original.stem] = path
        staged_files[name] = candidate
    for row in (pack or {}).get("templates", []):
        relative=row["path"]
        path=content.image_path(relative)
        entry="res/"+relative
        if entry in staged_files and staged_files[entry].read_bytes()!=path.read_bytes():
            raise ValueError("Refusing to replace a baseline resource: "+relative)
        staged_files[entry]=path
        if row["kind"]=="hero":
            if "motionKey" in row and row["motionKey"] not in models:
                raise ValueError("Unverified hero motion: "+row["motionKey"])
            portraits[relative[len("gameImage/icon/"):-4]]=relative
    archive.writestr("assets/scripts/content_manifest.lua",content.lua_manifest(pack,revision,hud["unlockRevision"]))
    if pack:
        archive.writestr("assets/content.json",content.canonical(pack))
    archive.writestr("assets/scripts/hero_portraits.lua", "return {\n" + "".join(
        f"    [{json.dumps(name)}] = {json.dumps(path)},\n" for name, path in sorted(portraits.items())
    ) + "}\n")
    for name, file in sorted(staged_files.items()):
        if probe_rules and name == "scripts/character_flow.lua":
            lua = file.read_text(encoding="utf-8")
            anchor = 'local current = data.row("current_config", "current_config", 1)'
            if lua.count(anchor) != 1:
                raise ValueError("The Dev lobby config reader changed.")
            lua = lua.replace(anchor, anchor + """
        for _, key in ipairs({"name_change_cost", "battle_number_limit", "discharge_level_limit"}) do
            local value = current[key]
            if type(value) == "string" and value:match("^[%d,|]+$") then
                host.log("Phase4Policy " .. key .. "=" .. value)
            end
        end""")
            archive.writestr("assets/" + name, lua, compress_type=zipfile.ZIP_DEFLATED)
            continue
        # Only normalize the project's Lua sources. Baseline resource bytes stay intact.
        if (file.parent==LUA or name=="scripts/vi_VN.lua") and file.suffix==".lua":
            archive.writestr("assets/"+name,file.read_bytes().replace(b"\r\n",b"\n"),
                             compress_type=zipfile.ZIP_DEFLATED)
            continue
        compression = zipfile.ZIP_STORED if name.endswith(".mp3") else zipfile.ZIP_DEFLATED
        archive.write(file, f"assets/{name}", compress_type=compression)


def compile_launcher_icon(aapt, original, work, server_url, server_ca):
    resource_dir = work / "android-res"
    for density in ("ldpi", "mdpi", "hdpi", "xhdpi", "xxhdpi", "xxxhdpi"):
        qualifier = f"drawable-{density}-v4"
        icon = resource_dir / qualifier / "ic_launcher.png"
        icon.parent.mkdir(parents=True)
        icon.write_bytes(original.read(f"res/{qualifier}/{icon.name}"))
    xml = resource_dir / "xml"
    xml.mkdir()
    network_config = (PROJECT / "Config/network_security.xml").read_text(encoding="utf-8")
    if server_ca:
        if urlsplit(server_url).scheme != "https":
            raise ValueError("A Dev CA is only used by the HTTPS endpoint.")
        certificate = server_ca.read_text(encoding="ascii").strip()
        if certificate.count("-----BEGIN CERTIFICATE-----") != 1:
            raise ValueError("Provide one public PEM CA certificate.")
        ssl.PEM_cert_to_DER_cert(certificate)
        raw = resource_dir / "raw"
        raw.mkdir()
        (raw / "dev_server_ca.pem").write_text(certificate + "\n", encoding="ascii")
        host = urlsplit(server_url).hostname
        scoped = (
            '    <domain-config cleartextTrafficPermitted="false">\n'
            f'        <domain includeSubdomains="false">{host}</domain>\n'
            '        <trust-anchors><certificates src="@raw/dev_server_ca" /></trust-anchors>\n'
            '    </domain-config>\n'
        )
        network_config = network_config.replace("</network-security-config>", scoped + "</network-security-config>")
    (xml / "local_network_security.xml").write_text(network_config, encoding="utf-8")
    compiled = work / "launcher-icon.zip"
    run(aapt, "compile", "--no-crunch", "--dir", resource_dir, "-o", compiled)
    return compiled


def checked_endpoint(value):
    uri = urlsplit(value)
    try:
        address = ipaddress.IPv4Address(uri.hostname)
        port = uri.port
    except ValueError as error:
        raise ValueError("The Dev server requires an explicit IPv4 address and port.") from error
    if port is None or not port or value != f"{uri.scheme}://{address}:{port}":
        raise ValueError("The Dev URL must contain only scheme, IPv4 address and port.")
    private = any(address in ipaddress.ip_network(subnet) for subnet in
                  ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16"))
    if (uri.scheme == "http" and str(address) == "127.0.0.1") or (uri.scheme == "https" and private):
        return value
    raise ValueError("Use HTTP with IPv4 loopback, or HTTPS with a private LAN IPv4 address.")


def build(destination, abi, server_url=DEFAULT_ENDPOINT, server_ca=None, probe_rules=False,
          ui_preview_report=None, unsigned_only=False, content_pack=None, skill_reader=False, opponent_reader=False,
          appearance_reader=None, appearance_sha256=None, isolated_qa=False, update_public_key=None):
    if update_public_key and (ui_preview_report or probe_rules or content_pack):
        raise ValueError("Data updates require a gameplay build without content overrides.")
    server_url = checked_endpoint(server_url)
    if isolated_qa and (not server_url.startswith("http://127.0.0.1:") or ui_preview_report
                        or probe_rules or content_pack or server_ca):
        raise ValueError("QA requires the main local gameplay client, loopback and no content overrides.")
    appearance=appearance_resources(appearance_reader,appearance_sha256)
    wardrobe_hash,book_hash,strength_hash=appearance_revisions(appearance_reader,appearance_sha256)
    pack,revision=content.verified(content_pack) if content_pack else (None,"")
    if pack and (ui_preview_report or (pack["origin"]=="fixture" and not unsigned_only)):
        raise ValueError("Use the main client. Fixture builds must remain unsigned.")
    if destination.exists():
        raise FileExistsError(destination)
    if ui_preview_report and (server_ca or probe_rules or skill_reader or opponent_reader or appearance):
        raise ValueError("The UI preview uses the passive bootstrap only.")
    if not unsigned_only and not os.environ.get("TRANKY_DEV_KEYSTORE_PASSWORD"):
        raise RuntimeError("Set TRANKY_DEV_KEYSTORE_PASSWORD for the local signing keystore.")
    sdk = (REBUILD / os.environ["TRANKY_ANDROID_BUILD"]).resolve() if os.environ.get("TRANKY_ANDROID_BUILD") else (
        Path(os.environ["LOCALAPPDATA"]) / "TranKyLoanThe/android-build")
    platform = only_file(sdk / "platform-35", "android.jar")
    tools = only_file(sdk / "build-tools-35", "aapt2.exe").parent
    java = shutil.which("java")
    javac = shutil.which("javac")
    if not java or not javac:
        raise RuntimeError("Java and javac are required")
    with tempfile.TemporaryDirectory(prefix="tranky-login-") as scratch, \
         zipfile.ZipFile(WORKSPACE / SOURCES["referenceApk"]) as original:
        work = Path(scratch)
        stub = work / "Cocos2dxActivity.java"
        stub.write_text("package org.cocos2dx.lib; public abstract class Cocos2dxActivity"
                        " extends android.app.Activity {}\n", encoding="utf-8")
        endpoint = work / "DevEndpoint.java"
        endpoint.write_text(
            "package vn.trankyloan.the.offline.nativeui;\n"
            f'final class DevEndpoint {{ static final String URL = "{server_url}", CONTENT = "{revision}"; }}\n', encoding="utf-8")
        classes = work / "classes"
        classes.mkdir()
        dex = work / "dex"
        dex.mkdir()
        run(javac, "--release", "8", "-encoding", "UTF-8", "-classpath", platform,
            "-d", classes, stub, endpoint, *sorted(ANDROID.glob("*.java")))
        run(java, "-cp", tools / "lib/d8.jar", "com.android.tools.r8.D8", "--min-api", "26",
            "--lib", platform, "--classpath", classes, "--output", dex,
            *sorted((classes / "vn/trankyloan/the/offline/nativeui").glob("*.class")))
        unsigned = work / "unsigned.apk"
        manifest = ANDROID / "AndroidManifest.xml"
        if isolated_qa:
            source = manifest.read_text(encoding="utf-8")
            package = 'package="vn.trankyloan.the.localdev"'
            if source.count(package) != 1 or source.count("Trận Ký Loạn Thế Local Dev") != 1:
                raise ValueError("Unexpected Dev manifest. Cannot isolate QA.")
            source = source.replace(package, 'package="vn.trankyloan.the.localdev.qa"')
            manifest = work / "AndroidManifest.xml"
            manifest.write_text(source.replace("Trận Ký Loạn Thế Local Dev", "Trận Ký Loạn Thế QA"), encoding="utf-8")
        elif ui_preview_report:
            source = manifest.read_text(encoding="utf-8")
            source = source.replace('package="vn.trankyloan.the.localdev"',
                                    'package="vn.trankyloan.the.localdev.preview"')
            source = source.replace('Trận Ký Loạn Thế Local Dev', 'Trận Ký Loạn Thế UI Preview')
            source = source.replace('    <uses-permission android:name="android.permission.INTERNET" />\n', '')
            manifest = work / "AndroidManifest.xml"
            manifest.write_text(source, encoding="utf-8")
        aapt = tools / "aapt2.exe"
        launcher_icon = compile_launcher_icon(aapt, original, work, server_url, server_ca)
        run(aapt, "link", "-I", platform, "--manifest", manifest, "-o", unsigned, launcher_icon)
        with zipfile.ZipFile(unsigned, "a", compression=zipfile.ZIP_DEFLATED, strict_timestamps=False) as apk:
            apk.write(dex / "classes.dex", "classes.dex")
            apk.writestr("classes2.dex", original.read("classes.dex"))
            font = "assets/FZDHTJW--GB1-0.ttf"
            apk.writestr(font, original.read(font))
            for library in ("libnew_sdk.so", "libcocos2dlua.so"):
                name = f"lib/{abi}/{library}"
                apk.writestr(name, original.read(name))
            if ui_preview_report:
                from ui_preview import PreviewCatalog, write_archive, write_report
                catalog = PreviewCatalog(RES_RAW, RES_OUTPUT, LAYOUTS_OUTPUT, ATLAS_FOLDERS)
                entries, files = catalog.assemble()
                bootstrap = (Path(__file__).parent / "ui_preview.lua").read_bytes()
                apk.writestr("assets/main.lua", bootstrap)
                apk.writestr("assets/scripts/main.lua", bootstrap)
                write_archive(apk, entries, files)
                print(json.dumps(write_report(ui_preview_report, entries, files)))
            else:
                stage_assets(apk, probe_rules, pack, revision, skill_reader, opponent_reader, appearance, wardrobe_hash, book_hash, strength_hash, bool(update_public_key))
                if update_public_key:
                    key=update_public_key.read_bytes()
                    if len(key)!=422 or not key.startswith(bytes.fromhex("308201a2300d06092a864886f70d01010105000382018f00")):
                        raise ValueError("Expected an RSA SubjectPublicKeyInfo DER file.")
                    apk.writestr("assets/update-public.der",key)
                    fingerprint=hashlib.sha256()
                    for info in apk.infolist():
                        fingerprint.update(f"{info.filename}:{info.file_size}:{info.CRC}\n".encode())
                    apk.writestr("assets/update-base.txt",fingerprint.hexdigest())
        aligned = work / "aligned.apk"
        run(tools / "zipalign.exe", "4", unsigned, aligned)
        artifact = aligned
        if not unsigned_only:
            artifact = work / "signed.apk"
            signer = tools / "lib/apksigner.jar"
            run(java, "-jar", signer, "sign", "--ks", sdk / "preview-debug.p12",
                "--ks-pass", "env:TRANKY_DEV_KEYSTORE_PASSWORD",
                "--ks-key-alias", "preview", "--out", artifact, aligned)
            run(java, "-jar", signer, "verify", artifact)
        destination.parent.mkdir(parents=True, exist_ok=True)
        with artifact.open("rb") as source, destination.open("xb") as output:
            shutil.copyfileobj(source, output)
        print(destination)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--content-pack",type=Path)
    parser.add_argument("--appearance-reader",type=Path)
    parser.add_argument("--appearance-sha256")
    parser.add_argument("--skill-reader", action="store_true", help="Include optional local skill projection and its table in the Dev client.")
    parser.add_argument("--opponent-reader", action="store_true", help="Include local opponent projection and its tables in the Dev client.")
    parser.add_argument("--abi", choices=("arm64-v8a", "armeabi-v7a"), default="arm64-v8a")
    parser.add_argument("--server-url", default=DEFAULT_ENDPOINT)
    parser.add_argument("--server-ca", type=Path, help="Public CA PEM trusted only for this Dev LAN IP.")
    parser.add_argument("--probe-rules", action="store_true", help="Log three allow-listed numeric config fields in a fixture APK.")
    parser.add_argument("--ui-preview-report", type=Path, help="Build the isolated passive UI variant and write its dependency report.")
    parser.add_argument("--unsigned", action="store_true", help="Package an aligned APK for inspection without a signing key.")
    parser.add_argument("--isolated-qa", action="store_true", help="Use a separate loopback-only gameplay package alongside Dev.")
    parser.add_argument("--update-public-key", type=Path, help="Pin the client-data signing public key and require a verified startup manifest.")
    arguments = parser.parse_args()
    build(arguments.destination.resolve(), arguments.abi, arguments.server_url, arguments.server_ca,
          arguments.probe_rules, arguments.ui_preview_report, arguments.unsigned, arguments.content_pack,
          arguments.skill_reader, arguments.opponent_reader, arguments.appearance_reader, arguments.appearance_sha256,
          arguments.isolated_qa, arguments.update_public_key)
