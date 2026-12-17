"""Track gameplay APK membership separately from static, API and runtime evidence."""
import argparse
import csv
import hashlib
import json
import re
from collections import Counter, defaultdict
from pathlib import Path
from zipfile import ZipFile

from content import png,packaged_layout_states
from resource_index import packaged_hud


# Observations are tied to an installed binary. Packaging another APK cannot
# transfer acceptance to a different build, even when layout names match.
DEV_BOOK = "bf3c3a926f2729d4ceb775802e44f858d14ac111260349b1a5c6feac4a8fbefd"
DEV_DISPLAY = "51a36741eb21a1ac56d270e8124aca428fb37cac47453228f98204761403b343"
DEV_TALENTS = "97ac158e8209247307dade605376ec57fb2b997ab30b8963eddfc85904cd25dd"
DEV_WALLET = "b54e840b00de9af12fa0ce92e1286345419d1da5fcb883a7075c736f80ac36d8"
WARDROBE_READ_APKS = {
    DEV_WALLET,
    DEV_BOOK, DEV_DISPLAY, DEV_TALENTS,
    "0676c575ae5e7dc74dc09e750d754468e779c6cb49bd238f069ec4e07b48797d",
    "da9d1a569a95185a98e26ae39d62ab967425ef77c964dc341938e61e4dab602c",
}
DEV_GROWTH = "7d8f416e151392fb55ac043f8141a5c5b1f745b958b7cb7b79c2cad954d3d57a"
DEV_HERO_41 = "69131f1f0b642906f7161f6bcbb4ae268900f166bb63a5e41e279568841c7425"
DEV_HERO_42 = "9b1afb06f273c740493cff6e6815415ef6dd20431a912723e967069a2857eed6"
DEV_HERO_46 = "2f8d65d31c77d853a2bc6bc0d48bd0a0ebefa5f3bc25b3143b1f9c7ffbc7323f"
DEV_HERO_47 = "15fc0c4744445b4e5cdf66f4d44d57249bab26231957f45b9092f4323a09a281"
DEV_HERO_48 = "4819ca209a0cf9b40c3916d462e245d60c250f37b67df0146d1ace65c758dde3"
DEV_HERO_49 = "ca59dae9f3549c8cbf7a4a8c2759a9ab303d3e6be22e0770454968eefee382ce"
QA_SESSION_52 = "b31e537222b1b7aa8288c47c80d93f56394ddb454b7b8bf123db355e41be62f2"
MSI_OBSERVATIONS = {
    QA_SESSION_52: {
        "panel:loginLoginPanel": "QA device login, process restart, server-confirmed resume and switch account. No password persisted.",
        "scene:loginBackgroundScene": "Cold restart returned to the local server selector without another password prompt.",
        "scene:mainScene": "Level 1 server profile reached the lobby after device session restoration.",
    },
    DEV_HERO_49: {
        "scene:mainScene": "Login, warm launcher reuse, roster, refinery, return to lobby.",
        "panel:bagSoulPanel": "List 1/200. Refinery and return.",
        "panel:bagSoulPanel/list": "One deployed protagonist at level 230.",
        "panel:bagSoulPanel/list/capacity": "1/200 only.",
        "panel:bagSoulPanel/list/refinery": "Ten slots. Menu, empty guard, shop and Back.",
        "panel:bagSoulPanel/list/refinery/recycleMore": "21 entries, open and select hero. Two embedded Chinese labels.",
        "panel:bagSoulPanel/list/refinery/recycleShop": "Entered shop 3 from refinery. No offers.",
        "panel:bagSoulPanel/list/refinery/recycleBack": "Returned to the roster.",
        "panel:decomposePanel": "Hero tab only. Node 51 not proven, kept hidden.",
        "panel:refineryCollectPanel": "21 entries. No other destinations accepted.",
        "panel:soulShopPanel": "Refinery route, local maximum toggle and quick selector. No offer or charge.",
        "panel:shopQuickPanel": "All three tabs read. 77/77 heroes, 89/89 fragments, 5/27 items. No purchase.",
    },
    DEV_HERO_48: {
        "scene:mainScene": "Login and roster entry from lobby.",
        "panel:bagSoulPanel": "Roster 1/200 and fragments tab.",
        "panel:bagSoulPanel/list": "One deployed protagonist, no reserve.",
        "panel:bagSoulPanel/fragments": "Opened from roster, no owned hero fragments.",
        "panel:bagSoulPanel/fragments/empty": "Visible links 1 and 9. Only 9 opened.",
        "panel:soulShopPanel": "Shop 3 via bag link 9. Stock unavailable. Help and quick selection.",
        "panel:shopQuickPanel": "77 heroes, 89 fragments, 27 items. Verified counts 77/89/5 respectively. No purchase.",
        "panel:introductionPanel": "Local help 45, open and dismiss.",
        "panel:bagSoulPanel/fragments/empty/soulShop": "Bag 5 link 9 and return. No live stock.",
        "panel:bagSoulPanel/fragments/empty/soulShop/help": "Page 45 above the shop and Back.",
        "panel:bagSoulPanel/fragments/empty/soulShop/quickBuy": "All three tabs, dismiss and reopen.",
        "panel:bagSoulPanel/fragments/empty/soulShop/quickBuy/heroes": "77 counts from materials and roster.",
        "panel:bagSoulPanel/fragments/empty/soulShop/quickBuy/fragments": "89 counts with recipe denominators.",
        "panel:bagSoulPanel/fragments/empty/soulShop/quickBuy/items": "16 new shard templates. Only 5 of 27 balances verified.",
    },
    DEV_HERO_47: {
        "scene:mainScene": "Login, two launcher intents including return from Home. One Cocos activity in task 61.",
    },
    DEV_HERO_46: {
        "scene:mainScene": "Server profile and back from the hero list.",
        "panel:bagSoulPanel": "Roster opened, detail and return. One deployed character.",
        "panel:bagSoulPanel/list": "Displayed one deployed protagonist in the roster.",
        "panel:bagSoulPanel/list/detail": "Opened from roster and returned.",
        "panel:bagSoulPanel/list/detail/info/heroTreasure": "Opened treasure section for the protagonist.",
        "panel:bagSoulPanel/list/detail/info/heroTreasure/heroTreasureSource": "Guide with three icons and unknown balance after roster resync.",
        "panel:bagGuidePanel": "Treasure sources 18, 22, 23 after resync. No destination claims.",
    },
    DEV_HERO_42: {
        "scene:mainScene": "Login and return from roster. Second process after a black launch. No stability acceptance.",
        "panel:bagSoulPanel": "Roster 1/200, level 230 and fragment sources from bag 5.",
        "panel:formationHeroDetail": "Skills 103/104 from literal fields. Preview stars. No paid actions.",
        "panel:bagGuidePanel": "Progression material count zero, three source rows visible.",
        "panel:bagSoulPanel/list": "One deployed protagonist. No reserve in this test account.",
        "panel:bagSoulPanel/list/status": "Deployed artwork. No partner or buddy evidence.",
        "panel:bagSoulPanel/list/capacity": "Green 1/200. Full bag not observed.",
        "panel:bagSoulPanel/fragments": "Switched tabs in both directions.",
        "panel:bagSoulPanel/fragments/empty": "Links 1 and 9. Both labels fit, destinations not accepted.",
        "panel:bagSoulPanel/list/detail": "Roster to details and back on a single owned protagonist.",
        "panel:bagSoulPanel/list/detail/info": "Read main stats and template descriptions.",
        "panel:bagSoulPanel/list/detail/info/skill": "Two template values resolved. No active combat bonus.",
        "panel:bagSoulPanel/list/detail/stars": "Static preview of eight positions. No owned star state.",
        "panel:bagSoulPanel/list/detail/progression": "First step preview and one material with 0/50.",
        "panel:bagSoulPanel/list/detail/progression/progressSource": "Open and dismiss source overlay.",
        "panel:bagSoulPanel/list/detail/back": "Returned via roster to lobby.",
    },
    DEV_HERO_41: {
        "scene:mainScene": "Testing login and relogin. Town and closing the local tutorial.",
        "panel:bagSoulPanel": "One deployed protagonist, capacity and both tabs.",
        "panel:formationHeroDetail": "Hero info, stars preview, progression, awake item source. One instance.",
        "panel:bagGuidePanel": "Evolution pill and awake item source, count zero.",
        "panel:decomposePanel": "Ten slots and no idle candidates. Other recycling tabs not accepted.",
        "panel:bagSoulFragmentSweepPanel": "Zero stacks. Outside close and reopen of the empty bag.",
    },
    DEV_GROWTH: {
        "scene:mainScene": "Lobby after login and return from level rewards. No event state inferred.",
        "panel:activityPanel": "Level gift page, scroll through 56. Both spirit icons visible. No claim.",
        "panel:bagSoulPanel": "List of one deployed protagonist, capacity and detail open.",
        "panel:formationHeroDetail": "Read basic stats, skills, awakened weapon and bonds. No progression.",
    },
    DEV_WALLET: {
        "scene:mainScene": "Testing level 230. Vietnamese deploy artwork, currency read and tap on main hero.",
        "scene:formationScene": "Main hero, additional slots, attribute view and return from wardrobe.",
        "module:main/heroFormation": "Only protagonist equipped with default appearance. No multi-hero or gear write.",
        "panel:formationHeroDetail": "Roster and formation both showed 7270, 727, 244, 244. No team score.",
        "panel:bagItemPanel": "Vietnamese empty item bag and source link 11 to shop 8. No spend.",
        "module:main/fashion": "Default appearance. Opened first empty book page.",
        "panel:fashionPanel": "Default outfit from Formation and return. No purchase or change of rights.",
        "module:main/fashionBrightBook": "Opened first page without an owned outfit.",
        "panel:fashionBrightBookPanel": "First page, eight empty slots. No placement.",
        "panel:userInfoPanel": "Level 230 and server stamina timer. Returned to the profile after cancelling.",
        "module:main/userInfo": "Profile, settings and retained speed preference after restarting Dev.",
        "panel:quickenPanel": "Opened via settings at level 230. Gear 10 persisted across Dev update.",
        "module:main/quicken": "Native speed helper on a level 230 Testing character. No combat acceptance.",
        "panel:buyItemPopupPanel": "Two entry points. Stock read from bag, base price only, baked cancel caption. No payment.",
    },
    DEV_TALENTS: {
        "scene:mainScene": "Standing to compact, restored standing via formation. One protagonist only.",
        "scene:formationScene": "Compact to standing, then wardrobe and return.",
        "module:main/heroFormation": "Shared display preference, level 1 protagonist and wardrobe.",
        "panel:formationHeroDetail": "Opened from Heroes in both modes. No independent toggle.",
        "module:main/fashion": "Confirmed default 1/1. Outfit 122 preview stayed local. No extra grant.",
        "panel:fashionPanel": "Both preview modes, talent popup, book and default strength refusal.",
        "panel:fashionGiftPanel": "Outfit 122 preview with 15 talents, scrolling and dismissal. Mixed language.",
        "module:main/fashionBrightBook": "All 12 pages opened empty. Server revision 62151811 matched. No device write.",
        "panel:fashionBrightBookPanel": "12 pages, tooltip, long text, bag, filter and reopen. No owned drag.",
        "panel:fashionBrightBookPreviewPanel": "Empty activated gift list. Interior tap retained panel, outside tap dismissed.",
        "panel:introductionPanel": "Book help 92 opened and dismissed.",
        "panel:activityPanel": "Unverified level reward configuration rejected. No claim.",
    },
    DEV_DISPLAY: {
        "scene:mainScene": "Restored standing view, switched both ways, reflected the formation choice. One hero only.",
        "scene:formationScene": "Main character standing and small model, wardrobe entry and lobby restore.",
        "module:main/heroFormation": "Level 1 protagonist, shared display choice and return from wardrobe.",
        "panel:formationHeroDetail": "Opened from Heroes in both modes. No independent switch in this panel.",
        "module:main/fashion": "Default 1/1, verified empty book from revision 62151811. No earned outfit.",
        "panel:fashionPanel": "Local standing and small previews. Opened book twice, no ownership change.",
        "module:main/fashionBrightBook": "Lua and server agreed on twelve empty pages. Placement writes tested with isolated fixtures only.",
        "panel:fashionBrightBookPanel": "Pages 1 and 2, empty slot tip, tabs and filter after reopening. No native owned drag.",
        "panel:introductionPanel": "Help 92 opened over the book and dismissed by an outside tap.",
        "panel:activityPanel": "Growth tab still reports missing reward configuration. No claim.",
    },
    DEV_BOOK: {
        "scene:mainScene": "Level 1 login, nine More icons expanded then collapsed. Returned from Formation and Activity.",
        "scene:formationScene": "Protagonist, slot locks and return from wardrobe. No multi-hero or skill icon acceptance.",
        "module:main/heroFormation": "Level 1 protagonist, stats and reaching the book through Wardrobe.",
        "module:main/fashion": "Default selection and restored first-visit dot. No earned outfit or attribute settlement.",
        "panel:fashionPanel": "Both badges, opened book twice, returned to the same protagonist. No change of ownership.",
        "module:main/fashionBrightBook": "Read empty book, opened 12 pages, 93 slots and 81 lines. No equip or battle acceptance.",
        "panel:fashionBrightBookPanel": "Tabs, filter, tooltip, empty talent notice, help, Back and reopen. Four effects absent.",
        "panel:introductionPanel": "Read-only help 92, scrolling and outside close. Other IDs not confirmed.",
        "panel:activityPanel": "Growth tab, header and retry after missing catalog. No rewards offered or claimed.",
    },
    "da9d1a569a95185a98e26ae39d62ab967425ef77c964dc341938e61e4dab602c": {
        "scene:mainScene": "Level 1 sign-in, More expanded to nine icons and collapsed on second tap.",
        "scene:formationScene": "Level 1 main hero, slot locks, wardrobe and return. Skill icons still missing.",
        "module:main/heroFormation": "Main hero restored after preview 122. No multi-hero acceptance.",
        "module:main/fashion": "Read slots 1/1. Original strength and rebirth guards shown. No earned visual or paid operation.",
        "panel:fashionPanel": "Both default badges, two guard messages, preview 122 and hidden rebirth hit area checked.",
    },
    "0676c575ae5e7dc74dc09e750d754468e779c6cb49bd238f069ec4e07b48797d": {
        "scene:mainScene": "Level 1 sign-in, default protagonist and slot locks. Returned after preview.",
        "scene:formationScene": "Default model, original stats and wardrobe navigation observed again after test host restart.",
        "module:main/heroFormation": "Level 1 protagonist and slot locks. No multi-hero acceptance.",
        "module:main/fashion": "Read visual 1, attribute 1 and no additional rights. HTTP rejected unowned 122. Writes fixture-only.",
        "panel:fashionPanel": "Both default badges, preview 122, source notice and reopen at 1. No earned outfit or attribute transaction.",
    },
    "a39ad735c47badaeca95e4e96e52610dd80b609dd6397675281d5a7c84bf863a": {
        "scene:mainScene": "Signed in at level 1 and returned to the lobby with the same protagonist.",
        "scene:formationScene": "Opened the wardrobe from the main hero. Returned with the same model and stats.",
        "module:main/heroFormation": "Formation, default model, wardrobe navigation and return observed. No hero switch.",
        "module:main/fashion": "Level 1 built-in look, list scrolling, three previews, title animations and return. No grant.",
        "panel:fashionPanel": "Default look, three previews and source notice. No purchase, attribute equip or persistence.",
    },
    "be95a9c474bd5b61b03449d4a26a83df96241193a54b427de0fdf0c3b67b11f9": {
        "scene:mainScene": "Level 1 sign-in, default female avatar, hero and slot locks. No claim for other qualities.",
        "scene:formationScene": "Level 1 main model, slots, equipment controls and return. Multiple heroes pending.",
        "module:main/heroFormation": "Hero, stats and locked slots. Fashion explains missing ownership sync.",
        "panel:formationHeroDetail": "Level 1 model, stats and Back. No progression or premium appearance tested.",
        "panel:formationDetailViewEquipPanel": "Expanded three actions and dismissed by outside tap. No equip transaction.",
        "panel:formationPanel": "Battle 6 to 5, revision 5 to 6 on Back and reopened. Main slot stayed 1.",
        "panel:changeHeadFramePanel": "Default, VIP3 locked preview, ranking and event tabs. No entitlement granted.",
    },
    "b986ffa1dd4ec36a92a6ad388537d8aa4b1000fc4c55c94014d82abdf2b5ff87": {
        "scene:mainScene": "Level 1 lobby and hero restored after Dev process restart. Higher levels pending.",
        "panel:copySelectPanel": "Normal chapter 1001 selected. Other tabs unverified.",
        "panel:copyPanel": "Opened chapter 1001 and selected the first opponent.",
        "panel:copyInfo": "After saving a changed deployment, the original stage remained open at 99/99. No battle.",
        "panel:formationPanel": "Dragged cell 6 to 5. SQLite revision 3 to 4 on Back only. Restored after login. Main slot 1 unchanged.",
        "scene:formationScene": "Level 1 model, slot locks, equipment menu, hero detail and return to lobby.",
        "module:main/heroFormation": "Base attributes and hero menus at level 1. No ownership or high-level verification.",
        "panel:formationHeroDetail": "Level 1 main hero portrait, attribute columns and hidden rank group. No upgrade.",
        "panel:formationDetailViewTrainPanel": "All six actions hidden at level 1. Empty overlay suppressed. Visible actions untested.",
        "panel:formationDetailViewEquipPanel": "Three native buttons. Quick equip displayed the level 7 gate. No transaction.",
    },
    "4fef57441c7383c093e81393af26107788b818cea09f154ac55889cf66a6a6cd": {
        "scene:mainScene": "Level 1 lobby, music and saved hero after sign-in. Power and other level gates pending.",
        "panel:copySelectPanel": "Opened normal chapter 1001 from the selector. Other chapter types pending.",
        "panel:copyPanel": "Rendered chapter 1001 and selected its first opponent. No battle or chest verified.",
        "panel:copyInfo": "First stage showed 99/99, cost 5 and 20 EXP. Opened formation. No actual drops or victory.",
        "panel:formationPanel": "Level 1 locks shown. Back persisted battle cell 6, main slot 1 unchanged after server restart. No multi-hero acceptance.",
    }
}


APPEARANCE_RESEARCH = {
    "module:main/fashion", "module:main/fashionBrightBook", "module:main/heroDress",
    "module:main/heroSkin", "module:main/playerTitle", "module:main/headFrame",
}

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
        "UI_DEPENDENCY_PENDING", "GAMEPLAY_LAYOUT_COUNT", "LINKED_LAYOUT_COUNT", "HUD_ASSET")
FORMATION_LAYOUTS = (
    "UI_heroFormation_main", "UI_heroFormation_mainItem", "UI_heroFormation_choose",
    "UI_heroFormation_chooseItem", "UI_heroFormation_armChooseItem_title", "UI_heroFormation_unionLock",
)
BOND_LAYOUTS = ("UI_heroFormation_hero3_list_cell","UI_heroFormation_hero_union",
                "UI_heroFormation_unionPop","UI_heroFormation_unionItem","UI_heroFormation_union_group")
GAMEPLAY_FORMATION = {
    "panel:formationPanel": "FormationPanel and FormationSlot drag, swap, vacancy, locks, back, and re-open tested in LuaJIT. JVM stored battle cells separately on fixture policy. Original arrangement, book logic and native rendering pending.",
    "module:main/formation": "Separate main roster and deployment. Server checks all six cells, ownership, schedule, revision and receipt. Synthetic deployment schedule only.",
    "scene:formationScene": "FormationScene list scrolling and FormationDetailView gesture handlers tested with LuaJIT. Empty slot uses the packed sketch. Verified 14 effect calls and frame 55 touch gate with a test scheduler. No team mutation on swipe. Native playback pending.",
    "operation:formation-read": "One SQLite snapshot for profile, six slots and roster. JVM verified a prototype and a conditional union on placement and restart using fixture rows. Standalone V4-017 restored the same six slots, wallet and roster over HTTP. Isolated upgrade preserved all rows of 35 player and 25 config tables. Both target and rollback packages started. DDL drift rejected before migration. Verified 36 player and 26 config tables on restore. Backup rejected a changed unlock row despite unchanged revisions.",
    "operation:formation-place": "JVM checked owner and schedule revision, placement and restart. SQLite rejected different previous hero on retry, rolled back gear on receipt failure and serialized four concurrent replacement calls.",
    "operation:formation-swap": "Lua selector, JVM locked slot, HTTP stale schedule, SQLite exact command retry, gear and restart. Native display pending.",
    "panel:formationHeroChoose": "LuaJIT HeroUtil membership and threshold ranking by projected slot, original detail info-only tabs, stale callbacks and double tap. Authenticated place and swap tested separately. Partners and native display pending.",
    "module:main/heroFormation": "Occupied town slot opens details and vacant slot opens selection. Template motion and display settings tested with LuaJIT widgets. Native animation and auxiliary positions pending.",
}
GROWTH_SLICES = {
    "button:2/3": "Original top menu group 2. Activity entry and node 4 checked with LuaJIT widgets.",
    "panel:activityPanel": "Activity 2 only. Baseline common menu and growth tab, no claim without a verified catalog.",
    "module:main/activity": "Growth only. Synthetic cutoff, gates, type 35 frame grants, duplicate conversion and atomic settlement tested.",
    "scope:base/activity/actGrowUp": "24 indexed tiers. Synthetic claim, frame reuse and mixed rewards. LuaJIT verified PriceIcon offsets leave the quality frame and quantity unchanged. Native render pending.",
}
CAMPAIGN_SLICES = {
    "panel:copyInfo": "Owner-specific cost, normal EXP, formation and quota. LuaJIT exercised show_loops order, elite rewards, BitArray markers, nine paired sweep checks and in-place counter refresh on day change. No live drops, battle, sweep or native acceptance.",
    "panel:copyPanel": "Original background, stage and navigation callbacks exercised with fixture snapshots. No native rendering, first-entry persistence, chest receipts or battle launch verified.",
    "module:main/copy": "Synthetic trusted victory settled once, then JVM, HTTP and SQLite verified milestone, roster, gear and level carry. No runtime combat or verified live drops.",
    "scope:base/copy": "Normal and elite selector, 68 LuaJIT star transitions, gate 62 and fixed box fixture. No daily dungeon, combat, sweep, reset or star chest. Native UI pending.",
    "panel:copySelectPanel": "Original star, completion and sword callbacks tested with synthetic scores. Unavailable or mismatched totals hidden. Native scroll and animation pending.",
    "panel:copyFresherRewardPanel": "Original claim callback, duplicate tap and bag full tested in LuaJIT. JVM verified one grant and auto-use under reviewed fixture policy. Native UI pending.",
}
CAMPAIGN_MAP = ("UI_cuplicate_choose", "UI_cuplicate_chooseBg", "UI_cuplicate_chooseItem")
CAMPAIGN_DETAIL = ("UI_cuplicate_main", "UI_cuplicate_judian")
CAMPAIGN_INFO = ("UI_cuplicate_InfoPanel", "UI_cuplicate_InfoPanel_common", "UI_cuplicate_InfoPanel_elite",
                 "UI_cuplicate_starReward")
CAMPAIGN_REWARD = ("UI_cuplicate_fresherReward",)
GAMEPLAY_SLICES = {
    "scene:mainScene": "MainMenuProxy and MainMenu.initRightBtn verified against 281 baseline gates at fixture levels 1, 79 and 80 with authenticated HTTP snapshots. Node 133 changes the bottom entry. Deployed template IDs survive HTTP restart. Town markers, replacement and disposal tested on mock widgets. Native playback and cross-guild state pending.",
    **CAMPAIGN_SLICES,
    **GAMEPLAY_FORMATION,
    **GROWTH_SLICES,
    "operation:avatar-frame": "Type 35 activity grants, equip, reset and recycle_item on duplicates. Synthetic tiers only. VIP and Top King pending.",
    "panel:changeHeadFramePanel": "Entitlement, selection and Lua callbacks tested. JVM verified frame after reward. Native render pending.",
    "panel:bagItemPanel": "Fixed, batch, choice, box preview, timer, fragment guide and whole-stack sale callbacks tested. Reviewed fixtures only. MSI-01 pending.",
    "panel:bagItemOneClickTipsPanel": "LuaJIT box flags, icons, cancel, confirmation, suppression and stale response. JVM and SQLite verified reviewed fixed stacks and restart replay on synthetic rewards. Native UI pending.",
    "panel:bagFragmentSellPanel": "LuaJIT selection, total, cancel and confirmation. JVM and SQLite verified whole-stack copper sale and replay across restart. Real prices and native UI pending.",
    "panel:bagSellChoosePanel": "LuaJIT quality selection for ordinary stack sales. No native render verification.",
    "panel:baseItemBatchUsePanel": "Original batch callbacks and edit box wired. Cancel, bounds, replay, overflow and restart tested with synthetic rules. Native keyboard pending.",
    "panel:bagItemChoosePanel": "Original panel and cell selection, quantity input and zero-based callback tested in LuaJIT. Mismatched options are view only. Real choices and native render pending.",
    "operation:item-use": "Fixture JVM and HTTP verified one fixed box with hero, equipment, fragments, gold and a delayed child. Loop and missing target rejected. Choice order, daily single use and expiry tested. Daily batch and random drops unknown.",
    "panel:bagSoulPanel": "Formation marker, soul guide, bag expansion and roster-specific portrait transforms tested. JVM verified one hero from fragments and receipt replay on fixtures.",
    "scope:base/bag": "Three recipe families, VIP 0 expansion, single, batch, choice, timed lots, stack sales and atomic fixed box opening tested with fixtures. Actual prices, quantities and drops unavailable.",
    "panel:bagArmPanel": "Equipment-specific icon transform, fragment guide, expansion and shared arm detail. Read-only source without a server recipe. Native render pending.",
    "panel:spendGoldPanel": "Bag expansion only. Confirm, cancel, insufficient gold and idempotent debit tested separately in Lua and HTTP.",
    "panel:bagFragmentCompose": "Baseline quantity callbacks, denied request and synthetic success.",
    "panel:formationHeroDetail": "Original country and career callbacks tested with numeric fixture records and unknown IDs. Seven component values, EXP, evolution and material guides. Native render pending.",
    "panel:formationHeroUnion": "LuaJIT right cell, 14 labels, conditional portraits, hero guide and group navigation. SQLite tests for all, threshold and ordinary equipment unions. Arm guide, partners, actual definitions and native render pending.",
    "panel:heroConditionUnionPanel": "LuaJIT group title, two members, possession opacity, nested return and stale callback. Actual definitions and native render pending.",
    "panel:bagGuidePanel": "EXP, evolution and three fragment bags use chapter gates and unexpired attempt counts. Unknown and mismatched counters stay unknown. Sweep, shop and native UI pending.",
    "operation:hero-evolve": "One step on fixture. Separate owned and eligible counts, guide-only fallback, replay and relogin tested. Extra candidate order, wash and reserve persistence unverified.",
    "panel:armSelect": "ArmSelectItem displays reviewed base affixes in client order for known levels. Checkbox, equip and transfer tested with fixtures. Union pending.",
    "module:main/arm": "Shared detail and ordinary strength and refinement tabs. Growth and gifts validated across inventory, roster and formation. Original costs and native render pending.",
    "panel:armExtMain": "Baseline tab dispatch, class, quality, refinement EXP, hold and cancel, single and ten callbacks tested in LuaJIT. Equipment transactions tested via JVM. Wash and runes pending.",
    "operation:formation-remove": "Level 30, receipt, automatic standard gear return and full-bag rollback.",
    "operation:item-craft": "Exact set count, owner bag space, stale requests, replay and delayed outputs tested with synthetic recipes. Original quantities pending.",
    "operation:equipment": "Grant and recipe levels, transfers, reinforcement, refinement and rollback. Config-defined fixture gear equipped on slot 2 through JVM and HTTP. CONFIG-01 and MSI-01 pending.",
    "operation:hero-level": "Exact payments and explicit EXP carry below cap. New template via manifest, JVM, HTTP and SQLite verified 22 + 14, retry and restart. Alternative costs verified on JVM and SQLite, including stale choice rejection and retry. CONFIG-01 and MSI-01 pending.",
}
ARM_DETAIL = ("UI_armAndTreasure_main", "UI_armAndTreasure_mainItem", "UI_Tips_ArmStrengthCell",
              "UI_Tips_ArmDesCell", "UI_armAndTreasure_strength", "UI_armAtt_cell", "UI_armAndTreasure_strength_0")
LINKS = {
    "panel:bagSoulPanel/list/detail/progression/progressAuto": ("UI_heroDetail_progress", "UI_current_buy"),
    "panel:bagSoulPanel/fragments/empty/chapter": ("UI_cuplicate_main",),
    "panel:soulShopPanel": ("UI_Shop_Panel",),
    "panel:shopQuickPanel": ("UI_Shop_shortcutBuy_choose", "UI_Shop_shortcutBuy_choose_cell"),
    "panel:refineryCollectPanel": ("UI_Decompose_more", "UI_Decompose_more_cell"),
    "module:main/fashion": ("UI_fashion_main","UI_fashion_item"),
    "panel:fashionPanel": ("UI_fashion_main","UI_fashion_item"),
    "panel:formationPanel": ("UI_lineUp_main","UI_lineUp_lock"),
    "module:main/formation": ("UI_lineUp_main","UI_lineUp_lock"),
    "scene:formationScene": ("UI_heroFormation_hero3","UI_heroDetail_main",*BOND_LAYOUTS),
    "panel:formationHeroUnion": BOND_LAYOUTS,
    "panel:heroConditionUnionPanel": ("UI_heroFormation_union_group",),
    "scene:mainScene": ("UI_main_name2", "UI_main_head", "UI_main_resource", "UI_main_bottom", "UI_main_flex", "UI_main_more"),
    "module:main/copy": CAMPAIGN_MAP + CAMPAIGN_REWARD + CAMPAIGN_DETAIL + CAMPAIGN_INFO,
    "scope:base/copy": CAMPAIGN_MAP + CAMPAIGN_REWARD + CAMPAIGN_DETAIL + CAMPAIGN_INFO,
    "panel:copyInfo": CAMPAIGN_INFO,
    "panel:copyPanel": CAMPAIGN_DETAIL,
    "panel:copySelectPanel": CAMPAIGN_MAP,
    "panel:copyFresherRewardPanel": CAMPAIGN_REWARD,
    "module:main/arm": ARM_DETAIL,
    **{key: ("UI_activity_commonMenu", "UI_activity_activityCell", "UI_activity_levelGift",
             "UI_activity_levelGiftCell") for key in GROWTH_SLICES},
    "panel:changeHeadFramePanel": ("UI_head_avatarBox", "UI_head_avatarBox_item"),
    "panel:bagGuidePanel": ("UI_guide_panel", "UI_Guide_Cell"),
    "panel:bagItemPanel": ("UI_guide_panel", "UI_Guide_Cell", "UI_Bag_ItemPanel", "UI_Bag_ItemCell", "UI_Bag_ItemPanel_quality",
                           "UI_Bag_ArmFragmentCell", "UI_emptyBag_Bg", "UI_Bag_ItemUsePanel", "UI_Bag_ItemChoose", "UI_Bag_ItemChooseCell",
                           "UI_Bag_fragmentSellPanel", "UI_Bag_SellCell", "UI_Bag_ChoosePanel", "UI_current_buy",
                           "UI_Bag_ItemPanel_oneClick_Tips", "UI_Bag_ItemPanel_oneClick_Tips_item"),
    "panel:bagItemOneClickTipsPanel": ("UI_Bag_ItemPanel_oneClick_Tips", "UI_Bag_ItemPanel_oneClick_Tips_item"),
    "panel:bagFragmentSellPanel": ("UI_Bag_fragmentSellPanel", "UI_Bag_SellCell", "UI_Bag_ChoosePanel", "UI_current_buy"),
    "panel:bagSellChoosePanel": ("UI_Bag_ChoosePanel",),
    "panel:bagItemChoosePanel": ("UI_Bag_ItemChoose", "UI_Bag_ItemChooseCell"),
    "panel:baseItemBatchUsePanel": ("UI_Bag_ItemUsePanel",),
    "panel:bagSoulPanel": ("UI_guide_panel", "UI_Guide_Cell", "UI_Bag_heroPanel", "UI_Bag_heroCell", "UI_Bag_heroFragmentCell", "UI_Bag_hecheng", "UI_current_buy"),
    "panel:bagArmPanel": ("UI_guide_panel", "UI_Guide_Cell", "UI_Bag_ArmPanel", "UI_Bag_ArmCell", "UI_Bag_ArmFragmentCell", "UI_Bag_hecheng", "UI_current_buy", *ARM_DETAIL),
    "panel:spendGoldPanel": ("UI_current_buy",),
    "panel:bagFragmentCompose": ("UI_Bag_hecheng",),
    "panel:formationHeroDetail": ("UI_heroDetail_main", "UI_heroDetail_levelUpBg", "UI_heroDetail_progress",
                                  "UI_heroDetail_detailBg", "UI_heroDetail_attr", "UI_guide_panel", "UI_Guide_Cell"),
    "operation:hero-evolve": ("UI_heroDetail_main", "UI_heroDetail_progress", "UI_guide_panel", "UI_Guide_Cell"),
    "panel:armSelect": ("UI_heroFormation_armChoose", "UI_heroFormation_armChooseItem", "UI_heroFormation_armChooseItem_title"),
    "panel:armExtMain": (*ARM_DETAIL, "UI_heroFormation_armChoose",
                         "UI_heroFormation_armChooseItem", "UI_heroFormation_armChooseItem_title"),
    "operation:formation-remove": ("UI_heroFormation_hero3", "UI_heroDetail_main"),
    "operation:hero-level": ("UI_heroDetail_main", "UI_heroDetail_levelUpBg", "UI_guide_panel", "UI_Guide_Cell"),
    "operation:item-craft": ("UI_guide_panel", "UI_Guide_Cell", "UI_Bag_hecheng", "UI_Bag_heroFragmentCell", "UI_Bag_ArmFragmentCell"),
    "operation:equipment": ("UI_heroFormation_hero3", "UI_heroFormation_armChoose",
                            "UI_heroFormation_armChooseItem", "UI_heroFormation_armChooseItem_title", *ARM_DETAIL),
    "module:main/heroFormation": ("UI_heroFormation_hero3", "UI_heroDetail_main", "UI_heroDetail_levelUpBg", *BOND_LAYOUTS,
                                  "UI_heroDetail_progress", "UI_heroDetail_detailBg", "UI_heroDetail_attr"),
}
TRACKER = Path(__file__).resolve().parents[1] / "FEATURE_MATRIX.csv"
REVIEW_FIELDS = ("g02_delta", "g02_evidence", "g02_confidence")
OWNER_FIELDS = ("goal_id", "goal_basis", *REVIEW_FIELDS)
PUBLIC_FIELDS = ("id", "record_type", "scope", "milestone2_status", "UI_PACKAGED", "UI_READY",
                 "LOGIC_READY", "INTEGRATED", "GAMEPLAY_LAYOUT_COUNT", "LINKED_LAYOUT_COUNT",
                 "UI_PACKAGEABLE", "UI_DEPENDENCY_PENDING", "HUD_ASSET", *OWNER_FIELDS)


def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        return list(reader.fieldnames or []), list(reader)


def bind_goal_owners(features, tracker):
    """Ownership comes from the reviewed root matrix, never from an older report.

    Keep projection evidence specific to the inspected APK. Do not copy native
    acceptance across builds or invent evidence for IDs missing in the report.
    G02 reviews newly discovered routes before the owner is fixed in the tracker.
    """
    _, tracked = read_csv(tracker)
    owners = {}
    for row in tracked:
        key = row.get("id")
        if (not key or key in owners
                or not re.fullmatch(r"G(?:0[1-9]|1[0-5])", row.get("goal_id") or "")
                or not re.fullmatch(r"[A-Z][A-Z0-9_]*", row.get("goal_basis") or "")):
            raise ValueError(f"Missing, duplicate or invalid Goal assignment: {key}")
        owners[key] = row
    if not owners:
        raise ValueError("Empty project feature matrix")
    for row in features:
        review = owners.get(row["id"], {})
        row["goal_id"] = review.get("goal_id", "G02")
        row["goal_basis"] = review.get("goal_basis", "BACKLOG_NEW")
        for field in REVIEW_FIELDS:
            if field in tracked[0]:
                row[field] = review.get(field, "")
    ids = {row["id"] for row in features}
    return {"missing_from_report": sorted(owners.keys() - ids),
            "new_in_report": sorted(ids - owners.keys())}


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
        if key in GROWTH_SLICES or key in CAMPAIGN_SLICES or key in {"scene:mainScene", "scene:formationScene", "operation:hero-level", "operation:hero-evolve",
                   "panel:formationHeroDetail", "panel:bagGuidePanel", "operation:item-craft", "operation:equipment", "module:main/arm",
                   "panel:bagFragmentCompose", "panel:armSelect", "panel:armExtMain", "panel:spendGoldPanel",
                   "panel:bagSoulPanel", "panel:bagArmPanel", "scope:base/bag", "panel:bagItemPanel",
                   "panel:bagFragmentSellPanel", "panel:bagSellChoosePanel", "panel:bagItemOneClickTipsPanel", "panel:formationHeroUnion",
                   "panel:heroConditionUnionPanel", "panel:formationHeroChoose", "panel:formationPanel", "module:main/formation",
                   "panel:baseItemBatchUsePanel", "panel:bagItemChoosePanel", "panel:changeHeadFramePanel", "operation:avatar-frame", "operation:item-use"}:
            logic = "FIXTURE_VERIFIED_PARTIAL"
        integrated = "CLIENT_AND_API_TESTED_SEPARATELY" if count else "SERVER_ONLY"
    if key in {"operation:recruit", "operation:recruit-multi", "operation:copy-pass", "scope:shared/game/battle/skill", "scope:shared/game/battle/fight",
               "scope:shared/game/battle/unit", "scope:shared/game/battle/buffs", "scope:shared/lib",
               "scope:shared/game/manager", "scope:shared/game/struct/copy"}:
        logic = "FIXTURE_VERIFIED_PARTIAL"
        integrated = "SERVER_ONLY"
    if key in {"button:4/1","button:10/1"}:
        logic = "FIXTURE_VERIFIED_PARTIAL"
        integrated = "CLIENT_AND_API_TESTED_SEPARATELY"
    if key == "scope:shared/game/dbReader":
        logic = "FIXTURE_VERIFIED_PARTIAL"
        integrated = "NOT_VERIFIED"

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
    parser.add_argument("--summary", type=Path, help="Export identifiers, ownership and build-specific readiness for review")
    args = parser.parse_args()

    if any(path and path.resolve() == TRACKER.resolve() for path in (args.output, args.summary)):
        parser.error("Write projections under Build and review deltas. The project matrix keeps historical evidence.")
    fields, features = read_csv(args.feature_matrix)
    # Preserve branch-level evidence in the existing matrix. The scope is
    # the parent ID and the route is the destination, never an acceptance alias.
    for row in features:
        if row["record_type"] == "ui_branch":
            row["milestone2_status"] = row["implementation_state"]
            row["milestone2_evidence"] = row["evidence"]
    ids = {row["id"] for row in features}
    if not features or len(ids) != len(features) or "layout" not in fields:
        raise ValueError("Expected the local evidence matrix with unique feature IDs and layout column")
    delta = bind_goal_owners(features, TRACKER)
    fields.extend(field for field in OWNER_FIELDS if field not in fields)
    for row in features:
        if row["record_type"] == "ui_branch" and (row["scope"] not in ids
                or not row["id"].startswith(row["scope"] + "/")):
            raise ValueError("Orphan UI branch " + row["id"])
    packaged = None
    observed = {}
    hud = {}
    atlas_states = {}
    if args.gameplay_apk:
        with args.gameplay_apk.open("rb") as binary:
            apk_hash = hashlib.file_digest(binary, "sha256").hexdigest()
            observed = MSI_OBSERVATIONS.get(apk_hash, {})
        with ZipFile(args.gameplay_apk) as apk:
            if "assets/scripts/ui_preview_index.lua" in apk.namelist() or "assets/scripts/lobby_controls.lua" not in apk.namelist():
                raise ValueError("Use the gameplay APK, not UI Preview")
            _,hud = packaged_hud(apk,png)
            atlas_states=packaged_layout_states(apk)
            if hud.keys()-ids:
                raise ValueError("HUD keys missing from feature matrix")
            packaged = {Path(path).stem for path in apk.namelist()
                        if path.startswith("assets/res/jsonUI/") and path.endswith(".pb")}
    # Match only a baseline directory and its own indexed Lua sources. A
    # panel-specific slice is not the complete layout set for its module.
    scopes = {row["scope"]: row for row in features if row["record_type"] == "source_scope"
              and row["id"] == "scope:" + row["scope"] and row["scope"].startswith("base/")}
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
            if row["id"] in GAMEPLAY_FORMATION and row["id"] not in {"panel:formationPanel","module:main/formation"}:
                names = set(FORMATION_LAYOUTS)
            names.update(LINKS.get(row["id"], ()))
            scope = scopes.get(row["scope"])
            if scope and row["record_type"] == "module":
                name = row["scope"].removeprefix("base/")
                directory = "assets/scripts/game/modules/" + name
                if (row["id"] == "module:main/" + name and row["source"] == directory
                        and all(path.startswith(directory + "/") for path in scope["source"].split("|"))):
                    names.update(re.findall(r"(?i)\bui_[\w-]+", scope["layout"]))
            if row["id"] in GAMEPLAY_SLICES:
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = GAMEPLAY_SLICES[row["id"]]
            if row["id"] in {"operation:recruit", "operation:recruit-multi"}:
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "Read-only primary and senior counters and material hints. Ten timer and six cost cases using "
                    "LuaJIT and synthetic VIP 0 rules. Owner stock and conditional first multi price over HTTP after restart. "
                    "SHA-256 drift rejected over HTTP, recovery verified after restoring fixture bytes. "
                    "No production counters, draw, payment, reward or native UI.")
            if row["id"] in {"button:4/1","button:10/1","button:10/2","unlock:83"}:
                row["milestone2_status"]="PARTIAL"
                row["milestone2_evidence"]=(
                    "Gameplay APK uses FuncMenu and FuncMenuProxy. Verified group 4 and 10 selectors with "
                    "loopback unlock snapshots. LuaJIT widgets cover direct entry at 49, submenu at 50, "
                    "node 83 refresh, stale taps, outside dismissal and Back. No draw or native acceptance.")
            if row["id"] in {"button:4/1","button:10/1"}:
                row["milestone2_evidence"]+=(
                    " Route 42 displays read-only counter status via an existing notice. Java to HTTP to SQLite "
                    "fixture verified across restart, one-shot response, busy guard, refresh and logout. "
                    "LuaJIT tested separately. No payment, draw or grant.")
            if row["id"]=="panel:raffleMainPanel":
                row["milestone2_status"]="PARTIAL"
                row["milestone2_evidence"]=(
                    "HUD group 4 chouka opens group 10 in FuncMenu. Three UI_recruit_main frames have checked "
                    "geometry in recuit.plist. The PVR texture and background remain opaque. No native or UI acceptance.")
            if row["id"] in {"button:1/6","button:1/7","unlock:133"}:
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "Level-only transition verified against loopback snapshots in LuaJIT. No gameplay grant, "
                    "native display, VIP or campaign gate acceptance.")
            if row["id"] == "scope:shared/game/dbReader":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "Opt-in Dev numeric skill projection tested on LuaJIT with synthetic native rows. "
                    "Sale and box observations tested separately. SHA-256 pinned rules exercised on isolated SQLite "
                    "through the Java bridge. Native reader, production rules and actual prices not verified.")
            if row["id"] == "scope:shared/game/battle/skill":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "Numeric catalog, direct children, buffer levels and attributes verified with 16 LuaJIT cases "
                    "on synthetic inputs. Numeric triggers checked across 11 events. Optional rage cost and channel "
                    "and direct selectors checked in the Dev reader and SQLite. Numeric attack flags and battle_config "
                    "row 1 tested with synthetic data. Common and angry selection match 1024 HeroInfo LuaJIT combinations. "
                    "Dev reader projects linked templates. Server checks attack type, prototype and state before charging. "
                    "Dispatch validates both sides before RNG, including unsupported children, buffs and revival. "
                    "No live definitions, player override sources or script evaluation.")
            if row["id"] == "scope:shared/game/battle/fight":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "LuaJIT sendTriggerEvent on synthetic teams, 11 consecutive events. Roll and buff order, "
                    "round limits, owner break and motion queues checked. 98 selector cases, 56 PvE dispatch traces "
                    "and 72 cast and power changes. 158 HP traces and 42 server versus client phase cases. "
                    "128 two-round traces for energy effects 139/141. 48 ordinary waves with synthetic targets and "
                    "HP deltas. 46 further waves select targets from current HP, rage, mirrored grid and wave RNG. "
                    "36 further waves use UnitCalculator, getSkillData, endAttck and handleFinalBuffer to check "
                    "ordered hits, ability bonuses, deaths, HP, drain, rage, result and RNG. Direct replay checks seed, "
                    "turns and archived rules. Two owned allies dispatched from a saved lineup in a fixture. "
                    "Verified the first actor after swapping positions. No live teams or substitutes.")
            if row["id"] == "scope:shared/game/battle/buffs":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "LuaJIT verified 21 synthetic transitions for attack restrictions, force dodge charges, "
                    "skip and removal. Weighted duration rules tested. No live expressions or priority resolution.")
            if row["id"] == "scope:shared/game/struct/copy":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "First team projection only. Synthetic LuaJIT slots checked against the SQLite import fixture. "
                    "Server validates stage access and campaign revision. Dev reader exported 11 opponents for five "
                    "stages in chapter 1001. No complete combat wave or battle result verified.")
            if row["id"] == "scope:shared/game/manager":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "BuffManager immediate numeric effects. Verified R_3 and R_4 with 25 synthetic cases, "
                    "23 sequential attempts covering immunity snapshots and policies 1-5. No finite immunity or script evaluation.")
            if row["id"] == "scope:shared/lib":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "RandomSeed only: 7168 LuaJIT draws checked with seven synthetic wave seeds. "
                    "Target, trigger and hit share a stream. Direct wave playback verifies all draws against the recorded seed.")
            if row["id"] == "scope:shared/game/battle/unit":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "SkillSetup and per-wave trigger range binding use role identity. Synthetic Dev projection tested "
                    "through SQLite and C#. 384 determineAttack reactions across six channels verified with synthetic "
                    "LuaJIT inputs. No native verification.")
            if row["id"] == "operation:copy-pass":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "Server terminal wave appraisal verified on 70 LuaJIT cases. Atomic attempts, stamina, stars and owner history. "
                    "42 fixture cases plus 2754 LuaJIT comparisons on the exported player curve, including 240 beyond Int32. "
                    "Level revision checked before dispatch and settlement. One direct synthetic wave persisted with the receipt, "
                    "recomputed using its historical skill catalog and read by the owner over HTTP. Saved formation cells "
                    "and gates checked before charging. Deployment reads progress, balance, worn gear and formation "
                    "together and pins both schedules. Missing entry fee or level blocks dispatch and simulated wins. "
                    "Historical positions survive lineup and grid changes in fixtures. Ticket changes and rollback "
                    "preserved campaign progress, attempts and opponent revisions across HTTP restarts. "
                    "New characters with catalog use daily counters. Eight LuaJIT boundary cases, rollover, expiry, rollback and retry tested. "
                    "No verified baseline grid, live wave inputs, "
                    "client verdict endpoint, native playback, drops or loss settlement.")
            matches = [layout for key in sorted(names) for layout in by_name[key]]
            axes = mapped_state(row, matches, names, packaged)
            if row["record_type"] == "ui_branch":
                axes["UI_READY"] = "RUNTIME_UNVERIFIED" if axes["GAMEPLAY_LAYOUT_COUNT"] else "NOT_VERIFIED"
            if row["id"] == "panel:bagSoulPanel/list/detail/progression/progressAuto":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "Ordinary steps only. QA level 1 rejected a missing payment. Synthetic level 15 paid "
                    "50 then 150 from 200, retried both receipts and reloaded +2. LuaJIT tested separately. "
                    "No native acceptance, sacrifice, template conversion or parity claim.")
                axes["LOGIC_READY"] = "FIXTURE_VERIFIED_PARTIAL"
                axes["INTEGRATED"] = "CLIENT_AND_API_TESTED_SEPARATELY" if axes["GAMEPLAY_LAYOUT_COUNT"] else "SERVER_ONLY"
            if row["id"] == "panel:bagSoulPanel/fragments/empty/chapter":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = (
                    "Bag 5 link 1 opens the latest normal chapter over the bag. LuaJIT covers Back, "
                    "stale reads, locked and malformed chapters. Native navigation and battle not verified.")
                axes["LOGIC_READY"] = "FIXTURE_VERIFIED_PARTIAL"
            if row["record_type"] == "module" and axes["UI_DEPENDENCY_PENDING"]:
                axes["UI_READY"] = "DEPENDENCY_PENDING"
            if row["id"] in APPEARANCE_RESEARCH:
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = "Baseline reader and Lua references checked. Ownership, effects and persistence not accepted."
                if row["id"] == "module:main/fashion":
                    row["milestone2_evidence"] = ("Default protagonist visual by template, sex and initial quality. "
                        "Server projection verified separately from wardrobe ownership and attribute assignment.")
            if row["id"] in {"module:main/fashionBrightBook", "scope:base/fashionBrightBook"}:
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = ("Reader r15. LuaJIT slot, line, gift and stat checks on 10240 masks. "
                    "C# placement writes and retries tested in isolation. No earned outfit or battle acceptance.")
                axes["LOGIC_READY"] = "FIXTURE_VERIFIED_PARTIAL"
            if row["id"] == "panel:fashionStrengthPanel":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = ("123 eligible templates. 299 transitions. C# single step, rollback, "
                    "retry and LuaJIT widget checks with fixtures. Default blocked on Dev 30. No native paid flow.")
                axes["LOGIC_READY"] = "FIXTURE_VERIFIED_PARTIAL"
            if row["id"] == "panel:fashionBrightUnlockGiftPanel":
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = "LuaJIT line gain and gift callback only. No native activation."
                axes["LOGIC_READY"] = "FIXTURE_VERIFIED_PARTIAL"
            if row["id"] in {"operation:shop", "module:main/shop"}:
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = "Shop 8 price bands and quota projection only. No live shop state or charge."
                axes["LOGIC_READY"] = "FIXTURE_VERIFIED_PARTIAL"
            if row["id"] in observed and axes["GAMEPLAY_LAYOUT_COUNT"]:
                row["milestone2_status"] = "PARTIAL"
                row["milestone2_evidence"] = f"MSI V4 {apk_hash[:8]}. " + observed[row["id"]]
                if row["id"] == "panel:formationDetailViewTrainPanel":
                    # Only the hidden state was observed. No expanded child or transaction was exercised.
                    axes["UI_READY"] = "RUNTIME_UNVERIFIED"
                else:
                    axes["UI_READY"] = "NATIVE_PARTIAL"
                    axes["INTEGRATED"] = "NATIVE_SAVE_PARTIAL" if row["id"] == "panel:formationPanel" else "NATIVE_READ_PARTIAL"
                    if apk_hash==QA_SESSION_52 and row["id"]=="panel:loginLoginPanel":
                        axes["LOGIC_READY"]="VERIFIED_API_SLICE"
                        axes["INTEGRATED"]="NATIVE_SAVE_PARTIAL"
                    if row["record_type"]=="ui_branch" or row["id"] in {"panel:decomposePanel","panel:bagSoulFragmentSweepPanel",
                            "panel:soulShopPanel","panel:refineryCollectPanel","panel:introductionPanel"}:
                        # Native presentation is independent of transaction acceptance.
                        axes["INTEGRATED"]="NOT_VERIFIED"
                    if apk_hash == DEV_WALLET and row["id"] in {"panel:quickenPanel","module:main/quicken",
                            "panel:buyItemPopupPanel","panel:userInfoPanel","module:main/userInfo"}:
                        axes["LOGIC_READY"] = "FIXTURE_VERIFIED_PARTIAL"
                        if row["id"] in {"panel:quickenPanel","module:main/quicken"}:
                            axes["INTEGRATED"] = "LOCAL_ONLY_PARTIAL"
                    if apk_hash in {DEV_BOOK, DEV_DISPLAY, DEV_TALENTS, DEV_WALLET}:
                        if row["id"] == "panel:fashionBrightBookPanel":
                            axes["LOGIC_READY"] = "FIXTURE_VERIFIED_PARTIAL"
                        if row["id"] in {"panel:activityPanel","panel:fashionGiftPanel"}:
                            # Local instructions and a missing-config response are not player reads.
                            axes["INTEGRATED"] = "NOT_VERIFIED"
                    if row["id"] in {"panel:fashionPanel","module:main/fashion"}:
                        if apk_hash in WARDROBE_READ_APKS:
                            axes["LOGIC_READY"] = "FIXTURE_VERIFIED_PARTIAL"
                        else:
                            axes["INTEGRATED"] = "PREVIEW_ONLY"
            axes["HUD_ASSET"] = hud.get(row["id"], "")
            if not axes["HUD_ASSET"]:
                states=set().union(*(atlas_states.get(name,set()) for name in names))
                if states:
                    axes["HUD_ASSET"]=("ATLAS_OPAQUE_DEPENDENCY" if "opaque" in states else
                        "ATLAS_PNG_CHECKED" if states=={"png_checked"} else "ATLAS_UNVERIFIED")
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
    print(json.dumps({"records":len(features),"status_counts":counts,"tracker_delta":delta}))


if __name__ == "__main__":
    main()
