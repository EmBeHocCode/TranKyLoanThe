"""Evidence for local feature triage. Never run game scripts or access live databases."""
from __future__ import annotations

import csv
import hashlib
import json
import re
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path

# This is an integration guide, not a declaration of how the reference server works.
# Database stems and project paths point to candidates to review, never ownership.
@dataclass(frozen=True)
class Guide:
    title: str
    action: str
    tables: str = ""
    anchors: str = ""
    test: str = ""
    priority: str = "P2"


GUIDES = {
    "loading": Guide("Tải ban đầu", "theo dõi tiến độ tải và thử lại", "", "loading.lua entry.lua", "Mở lạnh, mất mạng rồi tải lại, không nhân đôi màn hình.", "P1"),
    "main": Guide("Sảnh, HUD và điều hướng", "đồng bộ trạng thái nút và thanh tài nguyên", "function_button function_node link_config", "hud_status.lua lobby_menu.lua lobby_controls.lua", "Thử thu gọn, mở rộng và Back khi điều kiện mở khóa thay đổi.", "P1"),
    "hero": Guide("Tướng", "đọc đội hình tướng và cập nhật thuộc tính sau nâng cấp", "hero hero_progress hero_upgrade", "hero_view.lua HeroRoster.cs HeroProgression.cs 009-hero-levels.sql", "Kiểm tra tướng đang chọn, thiếu nguyên liệu và tải lại lực chiến.", "P1"),
    "heroFormation": Guide("Chi tiết và phát triển tướng", "kiểm tra từng tab chi tiết theo tướng đang chọn", "hero hero_wash hero_union", "hero_info.lua hero_star.lua HeroAttributes.cs", "Đổi tướng khi đang tải, không dùng trạng thái cũ.", "P1"),
    "heroUpgrade": Guide("Nâng cấp tướng", "tính điều kiện nâng cấp và xem trước chỉ số", "hero_upgrade hero_progress", "hero_evolution.lua HeroEvolution.cs 008-hero-evolution.sql", "Kiểm tra trước và sau ngưỡng, thử lại cùng yêu cầu."),
    "arm": Guide("Trang bị", "đối chiếu trang bị và chi phí cường hóa", "equip_lv_up arms_lv_up", "equipment_detail.lua EquipmentService.cs 010-equipment-reinforcement.sql", "Thử trang bị sai chủ, thiếu tiền, kiểm tra thuộc tính sau khi mở lại."),
    "bag": Guide("Túi và vật phẩm", "sử dụng vật phẩm và đồng bộ số dư", "bag item item_normal", "item_bag.lua ItemBag.cs 007-bag-expansion.sql", "Thử đúng số lượng, vượt kho và gửi lại yêu cầu.", "P1"),
    "formation": Guide("Đội hình", "xếp tướng vào ô đã mở", "team formation_recommend", "formation_controls.lua FormationService.cs", "Thử trùng tướng, ô khóa, đổi vị trí và mở lại.", "P1"),
    "fight": Guide("Trận đấu", "đồng bộ diễn biến và kết quả trận", "fightBaseData skill effect", "battle_lineup.lua FightConclusion.cs PveRoundQueue.cs", "Đối chiếu thứ tự lượt, kỹ năng, kết quả và phát lại.", "P1"),
    "jointSkill": Guide("Kỹ năng hợp kích", "kiểm tra tổ hợp tướng và thứ tự kích hoạt", "jointSkill skill", "AssetCatalog.BattleSkills.cs", "Thử đủ và thiếu một thành viên trong đội hình."),
    "copy": Guide("Phó bản", "kiểm tra điều kiện vào ải và lưu chiến thắng", "copy copy_dungeon copy_small", "campaign.lua CampaignService.cs 014-campaign-victories.sql", "Thử ải khóa, thắng, thua và gửi lại kết quả cũ.", "P1"),
    "task": Guide("Nhiệm vụ", "đếm tiến độ và xác nhận nhận quà", "mission", "DailyMissionRewards.cs", "Thử qua mốc đổi ngày và hai yêu cầu nhận đồng thời."),
    "achievement": Guide("Thành tựu", "xét mốc điểm và nhận quà thành tựu", "achievement", "RewardSettlement.cs", "Kiểm tra thiếu một điểm, vừa đủ và yêu cầu nhận lặp."),
    "shop": Guide("Cửa hàng", "kiểm tra tồn kho theo kỳ và xác nhận mua", "shop item", "hero_shop.lua GoldShopPricing.cs", "Thử thiếu tiền, hết hàng, giá thay đổi và gửi lại yêu cầu.", "P1"),
    "raffle": Guide("Chiêu mộ", "đối chiếu chi phí, bộ đếm và kết quả chiêu mộ", "raffle raffle_hot", "recruitment.lua RecruitmentService.cs 017-recruitment-counters.sql", "Thử rút một lần, nhiều lần và xác minh bộ đếm sau khi mở lại."),
    "reward": Guide("Phần thưởng", "hiện phần thưởng đã được máy chủ xác nhận", "level_reward", "reward_icon.lua RewardSettlement.cs", "Kiểm tra số dư trước và sau khi gửi lại biên nhận."),
    "decompose": Guide("Thu hồi", "xem trước và xác nhận thu hồi theo lựa chọn", "refine_menu recover_rewards", "hero_recycle.lua ItemBag.cs", "Loại tướng trong đội, thử hủy và kiểm tra biên nhận sau khi tải lại.", "P1"),
    "openFunc": Guide("Mở khóa", "đánh giá nút và điều kiện mở theo tiến trình", "function_node function_button level_limit", "lobby_controls.lua ConfigCatalog.cs", "Kiểm tra ngay trước và sau mốc, thử lại sau khi vào game.", "P1"),
    "actBattlePass": Guide("Hoạt động theo mùa", "kiểm tra mốc mùa và điều kiện nhận theo bậc", "battlePass", "GameCalendar.cs", "Thử chuyển mùa và nhận lại một mốc đã nhận."),
    "activity": Guide("Lịch hoạt động", "xác định cửa sổ mở và đóng sự kiện", "activity", "GameCalendar.cs", "Kiểm tra trước, đúng và sau giờ đóng."),
    "arena": Guide("Đấu trường", "xác nhận lượt thách đấu và thứ hạng", "arena", "FightConclusion.cs", "Thử hết lượt, đối thủ đổi hạng và kết quả lặp."),
    "twinsBattle": Guide("Song đấu", "kiểm tra lập đội và quyền tham chiến", "twinsBattle", "FormationService.cs", "Thử thiếu thành viên, chuyển đội và rời trận."),
    "update": Guide("Cập nhật tài nguyên", "đối chiếu phiên bản, gói tải và cơ chế khôi phục", "", "content_assets.lua loading.lua", "Dùng gói Dev nội bộ, thử sai hash và gián đoạn khi tải.", "P1"),
    "layouts": Guide("Giao diện và HUD", "kiểm tra widget, bố cục, hitbox và đường dẫn atlas", "", "lobby_controls.lua hud_status.lua", "Thử nhiều tỷ lệ màn hình, tiêu đề dài và thao tác Back."),
    "gates": Guide("Điều kiện mở tính năng", "liên kết mã chức năng, nút và điều kiện mở", "function_node function_button link_config", "lobby_menu.lua ConfigCatalog.cs", "Kiểm tra thiếu một cấp, vừa đạt mốc và đổi ải.", "P1"),
    "media": Guide("Chuyển động, hiệu ứng và âm thanh", "đối chiếu tài nguyên phát theo sự kiện", "spine sound effect", "hero_models.lua content_assets.lua", "Thử chuyển cảnh, tắt âm, thiếu tài nguyên và kiểm tra giải phóng."),
    "locale": Guide("Ngôn ngữ", "so khớp khóa dịch và tham số định dạng", "", "vi_VN.lua", "Kiểm tra chữ có dấu, chuỗi dài và tham số bị thiếu."),
    "data": Guide("Cấu hình gameplay", "đối chiếu bảng, khóa và phiên bản catalog", "", "AssetCatalog.cs ConfigCatalog.cs", "Kiểm tra kiểu cột, khóa trùng, tham chiếu hỏng và khả năng quay lui.", "P1"),
    "protocol": Guide("Định nghĩa thông điệp", "đối chiếu ký hiệu request, callback và DTO của Dev", "", "CampaignContracts.cs FormationContracts.cs", "Dùng API Dev riêng, kiểm tra thiếu trường, sai kiểu và phản hồi cũ.", "P1"),
    "battle": Guide("Kỹ năng và xử lý trận", "đối chiếu chọn mục tiêu, thứ tự hiệu ứng và kỹ năng", "fightBaseData skill skill_display", "BattleTargets.cs BuffTiming.cs AssetCatalog.BattleSkills.cs", "Thử mục tiêu chết giữa lượt, buff hết hạn và phát lại cùng đầu vào.", "P1"),
}


@dataclass(frozen=True)
class Gap:
    title: str
    module: str
    suffix: str
    reference: str
    client: str
    blocker: str
    server: str
    db: str
    test: str


# To promote an item, require all three: branch status, matching static BASE file
# and an explicit Dev handler guard. No negative inference from missing filenames.
GAPS = (
    Gap("Xác nhận mua nhanh", "shop", "fragments/empty/soulShop/quickBuy/submit",
        "shop/components/quick/ShopQuickConfirmPanel.lua", "hero_shop_quick.lua", r"else\s+notice\(vi\.stock\)",
        "xác nhận giá, hạn mua, tồn kho và số dư trong một giao dịch", "tồn theo kỳ và biên nhận chống mua lặp",
        "Thử phiên giá cũ, hết hàng và nhấn mua hai lần. Số dư chỉ đổi một lần."),
    Gap("Làm mới cửa hàng", "shop", "fragments/empty/soulShop/refresh",
        "shop/BaseShopProxy.lua", "hero_shop.lua", r"_refreshList,\s*m\._refreshFive\s*=\s*blocked,\s*blocked",
        "xét phí và lượt làm mới theo kỳ", "lượt, kỳ và phiên bản nguồn hàng",
        "Thử đúng lúc chuyển kỳ và thiếu phí. Tải lại phải giữ đúng danh sách hàng."),
    Gap("Nâng sao tướng", "heroFormation", "list/detail/stars/starActions",
        "heroFormation/component/HeroStarUpUIAdapter.lua", "hero_star.lua", r"strengthHandler\s*=\s*blocked",
        "kiểm tra cấp, nguyên liệu và tính lại thuộc tính", "mốc sao, thay đổi kho và lịch sử nâng",
        "Thử thiếu nguyên liệu, đúng ngưỡng và gửi lại. Vào lại để kiểm sao và lực chiến."),
    Gap("Tiến cấp tự động", "heroFormation", "list/detail/progression/progressAuto",
        "heroFormation/component/HeroProgressUIAdapter.lua", "hero_evolution.lua", r"onButtonProgressAuto\s*=\s*unavailable",
        "kiểm tra từng bậc và trả về bước dừng hợp lệ", "tiến cấp, chi phí theo bậc và biên nhận",
        "So với tiến cấp từng bước khi nguyên liệu chỉ đủ một phần."),
    Gap("Xác nhận thu hồi tướng", "decompose", "list/refinery/recycleConfirm",
        "decompose/refinery/RefineryItemPanel.lua", "hero_recycle.lua", r"\brefinery\s*=\s*blocked",
        "xét quyền sở hữu, trạng thái khóa và hoàn trả đã duyệt", "biến động tướng, vật phẩm và biên nhận trong một giao dịch",
        "Thử tướng đang ra trận, yêu cầu lặp và kiểm kho sau khi vào lại."),
    Gap("Càn quét kiếm mảnh", "bag", "fragments/sweep/sweepConfirm/startSweep",
        "bag/bagSoul/sweep/BagSoulFragmentSweepConfirmPanel.lua", "hero_fragment_sweep.lua", r"selection\.count\s*==\s*0\s+and\s+vi\.need\s+or\s+vi\.unavailable",
        "xét ải đã qua, lượt còn lại, thể lực và bảng rơi được phép", "lượt theo ngày, thể lực và biên nhận quà",
        "Thử ải khóa, hết lượt, vừa đủ thể lực và nhấn lại sau mất kết nối."),
    Gap("Gửi đánh giá tướng", "heroFormation", "list/detail/evaluate/evaluateInput",
        "heroFormation/HeroEvaluateInputPanel.lua", "hero_evaluate.lua", r"^\s*message\(reason\)",
        "xét cấp mở, hạn mức và quyền đăng theo quy tắc riêng", "giới hạn theo ngày và trạng thái kiểm duyệt",
        "Dùng dữ liệu thử riêng, kiểm cấp chưa đủ, tạm khóa và gửi lặp."),
)

MODULE = re.compile(r"(?:^|/)(?:scripts/game/)(modules|game_TM/modules_TM)/([\w.-]+)/")
MATRIX_FIELDS = ("id", "milestone2_status", "UI_PACKAGED", "UI_READY", "LOGIC_READY", "INTEGRATED")
NETWORK = "Client và server phối hợp (có điểm gọi trong mã client, chưa biết xử lý server)."
CLIENT = "Client (chỉ xác minh thành phần tĩnh phía ứng dụng)."
STATIC = "Tài nguyên hoặc cấu hình. Chưa đủ dữ liệu về logic gameplay."
UNKNOWN = "Chưa đủ dữ liệu để phân loại logic."
OTHER = "Chưa đủ bằng chứng. Đối chiếu contract trước khi thay đổi."


def _group(files):
    grouped = defaultdict(set)
    for name, item in files.items():
        m = MODULE.search(name)
        if m:
            key = "main/" if m[1] == "modules" else "tm/"
            grouped[key + m[2]].add(name)
        elif name.endswith(("/Updater.lua", "/VersionHelper.lua", "/Downloader.lua", "/version.lua")):
            grouped["common/update"].add(name)
        elif "/game/battle/" in name:
            grouped["common/battle"].add(name)
        elif "/i18n/" in name or item.get("kind") == "localization":
            grouped["common/locale"].add(name)
        elif name.endswith(("/function_node.db", "/function_button.db", "/link_config.db", "/FunctionConfig.lua")):
            grouped["common/gates"].add(name)
        elif item.get("kind") in {"ui", "hud"}:
            grouped["common/layouts"].add(name)
        elif "/database/" in name or "/dbReader/" in name or "/config/" in name:
            grouped["common/data"].add(name)
        elif "/struct/" in name or item.get("kind") == "protocol" or item.get("message_definitions") or name.endswith((".proto", "/NetConst.lua")):
            grouped["common/protocol"].add(name)
        elif item.get("kind") in {"animation", "audio", "video", "image", "font"}:
            grouped["common/media"].add(name)
    return grouped


def _md(value):
    safe = " ".join(str(value).split()).replace("`", "'").replace("|", "¦")
    return f"`{safe}`"


def _read_verified(project, relative, sources):
    """Bind the few Dev lines we inspect to the same revision as the source diff."""
    if relative not in sources:
        return ""
    data = (project / relative).read_bytes()
    if hashlib.sha256(data).hexdigest() != sources[relative]["sha256"]:
        raise OSError(f"Nguồn thay đổi trong khi phân tích, cần lập lại danh mục {relative}")
    return data.decode("utf-8-sig")


def _matrix(project, sources):
    raw = _read_verified(project, "FEATURE_MATRIX.csv", sources)
    rows = csv.DictReader(raw.splitlines())
    result, operations = {}, defaultdict(list)
    for row in rows:
        if not row.get("id"):
            continue
        item = {field: row.get(field) or "" for field in MATRIX_FIELDS}
        result[row["id"]] = item
        if row.get("record_type") == "verified_operation":
            operations[row.get("scope", "")].append(item)
    return result, operations


def _gaps(project, base, sources, blocked, version, dev):
    result = []
    for rule in GAPS:
        branch = "panel:bagSoulPanel/" + rule.suffix
        path = "assets/scripts/game/modules/" + rule.reference
        if branch not in blocked or path not in base or not base[path].get("functions"):
            continue
        client = "Client/src/Lua/" + rule.client
        text = _read_verified(project, client, sources)
        for number, line in enumerate(text.splitlines(), 1):
            if not line.lstrip().startswith("--") and re.search(rule.blocker, line):
                apk_path = "assets/scripts/" + rule.client
                digest = dev.get(apk_path, {}).get("sha256")
                match = (digest == sources[client]["sha256"]) if digest else None
                result.append(dict(name=rule.title, version=version, priority="P1", branch=branch,
                                   module="main/" + rule.module, status="BLOCKED", reference=path,
                                   reference_sha256=base[path]["sha256"], line=number, source=client,
                                   source_sha256=sources[client]["sha256"], dev_apk_path=apk_path,
                                   dev_apk_sha256=digest, dev_apk_matches_source=match,
                                   evidence="Ma trận ghi BLOCKED và mã Dev có nhánh chặn. Chưa kiểm runtime.",
                                   client="Kiểm tra điều kiện rồi nối callback Dev với kết quả máy chủ riêng.",
                                   server=rule.server, database="Rà soát mô hình cho " + rule.db + ".",
                                   test=rule.test))
                break
    return result


def _delta(paths, old, base, previous):
    if previous is None:
        return {"status": "first_observation"}
    added = paths - old
    removed = old - paths
    modified = {p for p in paths & old if base[p]["sha256"] != previous[p]["sha256"]}
    if (any(p.startswith("hot/") for p in added | removed)
            or any(not base[p].get("sha256") for p in paths)
            or any(not previous[p].get("sha256") for p in old)):
        state = "incomplete_coverage"
    elif not old:
        state = "new_candidate"
    elif not (modified or removed or added):
        state = "unchanged"
    elif all((base.get(p) or previous[p]).get("kind") in
             {"audio", "animation", "video", "image", "font", "config", "ui", "hud"}
             and not p.endswith(".lua") for p in added | removed | modified):
        state = "assets_or_config_only"
    else:
        state = "changed_candidate"
    return dict(status=state, added=len(added), removed=len(removed), modified=len(modified),
                examples=sorted(added | removed | modified)[:5])


def _feature(key, paths, old, base, dev, previous, matrix, operations, filenames, version):
    scope, name = key.split("/", 1)
    guide = GUIDES.get(name) if scope != "tm" else None
    if not guide and scope == "main" and re.match(r"^(activity|act[A-Z])", name):
        guide = Guide("Hoạt động " + name, "kiểm tra lịch và điều kiện tham gia " + name,
                      name, "GameCalendar.cs", "Kiểm tra ngoài lịch, trong lịch và khi đổi ngày.")
    known = guide is not None
    if not known:
        guide = Guide("Module " + key, "truy vết điểm vào và chức năng của " + key,
                      name if scope != "tm" else "timeMachine_" + name,
                      test="Kiểm tra điều kiện mở, vào, quay lại và mở lại trên Dev sau khi xác định điểm vào.")
    module = matrix.get("module:" + key)
    scope_key = {"main": "base", "tm": "game_TM"}.get(scope, "shared") + "/" + name
    db_files = sorted("assets/res/database/" + stem + ".db" for stem in guide.tables.split()
                      if "assets/res/database/" + stem + ".db" in base)
    project_paths = sorted(p for stem in guide.anchors.split() for p in filenames.get(stem, []))
    calls = sum(base[p].get("network_calls", 0) for p in paths)
    messages = sorted({message for p in paths for message in base[p].get("messages", [])})
    functions = sum(base[p].get("functions", 0) for p in paths)
    unlocks = sum(base[p].get("unlock_calls", 0) for p in paths)
    examples = sorted(paths, key=lambda p: (-base[p].get("network_calls", 0),
                                            -base[p].get("functions", 0), p))[:4]
    if calls:
        category = NETWORK
    elif key in {"common/media", "common/locale", "common/layouts", "common/data", "common/gates"}:
        category = STATIC if not functions else CLIENT
    elif key in {"main/loading", "common/update", "main/main"} and functions:
        category = CLIENT
    else:
        category = UNKNOWN
    equal = sum(bool(base[p].get("sha256")) and p in dev and dev[p]["sha256"] == base[p]["sha256"] for p in paths)
    shared = paths.intersection(dev)
    unknown = sum(not (base[p].get("sha256") and dev[p].get("sha256")) for p in shared)
    different = len(shared) - equal - unknown
    delta = _delta(paths, old, base, previous)
    hints = [r["id"] for r in operations.get(scope_key, [])]
    if calls:
        coverage = "Có dấu gọi mạng tĩnh. Chưa xác minh request, phản hồi và quy tắc máy chủ."
    elif functions:
        coverage = "Có khai báo hàm. Chưa xác minh đường chạy."
    else:
        coverage = "Chỉ xác minh tệp hoặc cấu trúc tĩnh."
    if known:
        integration = guide.action[0].upper() + guide.action[1:] + "."
        proposed_client = "Kiểm tra adapter Dev để " + guide.action + "."
    else:
        integration = "Lần từ hàm khởi tạo tới điều kiện mở, callback và tài nguyên trước khi đề xuất tích hợp."
        proposed_client = "Xác minh điểm vào, trạng thái hiển thị và cách thoát."
    server = ("Rà soát handler nội bộ, xác thực điều kiện và phản hồi cho " + guide.title + "."
              if calls else OTHER)
    if category in (CLIENT, STATIC):
        server = "Chưa có căn cứ yêu cầu sửa máy chủ từ nhóm tệp này."
    return dict(id=key, name=guide.title, version=version, description=guide.action, priority=guide.priority,
                category=category, coverage=coverage, files=len(paths), examples=examples,
                functions=functions, network_calls=calls, messages=messages, unlock_calls=unlocks,
                evidence=[dict(path=p, sha256=base[p]["sha256"], kind=base[p].get("kind"),
                               network_calls=base[p].get("network_calls", 0)) for p in examples],
                dependencies=sorted({s for p in paths for s in base[p].get("dependencies", [])})[:20],
                config_candidates=db_files, project_candidates=project_paths, matrix=module,
                operations=operations.get(scope_key, []), operation_ids=hints,
                dev=dict(same=equal, different=different, unknown=unknown, absent_path=len(paths)-len(shared)) if dev else None,
                delta=delta, client=proposed_client, server=server,
                database=("Đối chiếu catalog tĩnh, chưa suy ra migration DB người chơi." if db_files else OTHER),
                integration=integration, test=guide.test)


def _join(values, limit=5):
    return ", ".join(map(_md, values[:limit])) or "chưa xác định"


def _backlog(report):
    counts = report["summary"]
    lines = ["# Đề xuất bổ sung vào TASKS.md", "",
             f"Bản tham chiếu {_md(report['version'])}. Đây là đề xuất để duyệt, giữ nguyên milestone hiện hành.",
             "", "## Các nhánh có bằng chứng chặn trong Dev", "",
             f"Đối chiếu được {counts['confirmed_gaps']} nhánh từ tệp BASE có mã Lua, ma trận và vị trí chặn trong source Dev. "
             "Chưa nghiệm thu khi chạy. Các yêu cầu server và DB bên dưới là đề xuất cho hệ thống riêng.", ""]
    for entry in report["gaps"]:
        i = entry["module"]
        status = {True: "SHA-256 của tệp Dev khớp bản cài.",
                  False: "SHA-256 của tệp Dev khác bản cài. Cần kiểm riêng hành vi bản cài.",
                  None: "Chưa đối chiếu được tệp Dev với bản cài."}[entry["dev_apk_matches_source"]]
        lines.extend([f"### {entry['priority']} · {entry['name']}", "",
                      f"- [ ] {entry['client']} Đối chiếu nhóm {_md(i)} trong [báo cáo](features.md).",
                      f"- Bằng chứng BASE {_md(entry['reference'])}. Dev {_md(entry['source'] + '#' + str(entry['line']))}. "
                      f"Ma trận {_md(entry['branch'])} ghi BLOCKED. {status}",
                      f"- Máy chủ cần {entry['server']}. {entry['database']}",
                      f"- Nghiệm thu trên Dev riêng. {entry['test']}", ""])
    remaining = sorted(set(report["blocked"]) - {g["branch"] for g in report["gaps"]})
    if remaining:
        lines.extend(["## Ma trận ghi BLOCKED, cần lần lại mã và đối chiếu phiên bản", "",
                      "Chưa tính các dòng dưới đây là tính năng thiếu đã được xác nhận.", ""])
        lines.extend(f"- [ ] Xác minh {_md(key)}." for key in remaining)
    lines.extend(["", "## Đầu mối từ thay đổi giữa các bản BASE", ""])
    changes = [f for f in report["features"] if f["delta"]["status"] in
               {"new_candidate", "changed_candidate", "assets_or_config_only"}]
    for entry in changes:
        lines.append(f"- [ ] Đối chiếu {_md(entry['id'])} ({entry['delta']['status']}) với Dev. "
                     f"Ví dụ {_join(entry['delta']['examples'], 2)}.")
    if not changes:
        lines.append("Chưa có cặp bản để so sánh." if not report["has_previous"]
                     else "Không có nhóm mới hoặc thay đổi trong phạm vi đã phân loại.")
    return "\n".join(lines) + "\n"


def _markdown(report):
    s = report["summary"]
    lines = [f"# Đối chiếu tính năng · {_md(report['version'])}", "",
             f"Phân loại được **{s['modules']} module** cùng **{s['features'] - s['modules']} nhóm dùng chung**. "
             f"Ma trận ghi **{s['blocked_branches']} nhánh bị chặn**. Trong đó **{s['confirmed_gaps']} nhánh** có thêm vị trí chặn trong mã Dev và tệp Lua liên quan ở BASE.",
             f"Có {s['gap_sources_matching_apk']}/{s['confirmed_gaps']} nhánh khớp hash tệp nguồn với APK Dev." if s["confirmed_gaps"] else "",
             "", "[Danh sách đề xuất và kiểm thử](TASKS.proposed.md) · [Dữ liệu chi tiết](features.json)", "",
             "## Phạm vi bằng chứng", "",
             "- Mỗi thư mục module là một đầu mối. Mã, tài nguyên hay tên thông điệp chưa chứng minh tính năng đang mở hoặc vận hành đầy đủ.",
             "- Số hàm và điểm gọi mạng đến từ quét văn bản. Không quan sát máy chủ gốc. Chưa thể kết luận riêng về nghiệp vụ chỉ chạy trên máy chủ.",
             "- So sánh Dev theo cùng đường dẫn và SHA-256. Tệp có thể đã đổi tên. Các tệp dự án và bảng gợi ý là điểm tra cứu theo tên.",
             "- Trạng thái từ FEATURE_MATRIX.csv ở root. Nhánh đã kiểm không đại diện cho cả module. Ưu tiên và phương án dưới đây là đề xuất.", ""]
    if not report["matrix_available"]:
        lines += ["**Không có FEATURE_MATRIX.csv trong danh mục nguồn. Không thể xác định nhánh bị chặn.**", ""]
    if not report["has_dev"]:
        lines += ["**Chưa có danh mục APK Dev. Không tính số tệp vắng mặt.**", ""]
    if not report["has_previous"]:
        lines += ["Lần ghi nhận đầu tiên. Chưa thể kết luận tính năng mới hoặc nâng cấp.", ""]
    else:
        lines += [f"So với lần trước có {s['new_candidates']} nhóm mới xuất hiện, {s['changed_candidates']} nhóm thay đổi và "
                  f"{s['resource_changes']} nhóm chỉ thay đổi tệp tài nguyên hoặc cấu hình. "
                  "Cần xác nhận hành vi trước khi gọi là nâng cấp.", ""]
        if report["removed_groups"]:
            lines += ["Các nhóm không còn trong danh mục đã đọc, cần kiểm tra đổi tên hoặc thiếu quyền truy cập.", "",
                      *["- " + _md(key) for key in report["removed_groups"]], ""]
    lines += ["## Nhánh cần bổ sung", "", "| Nhánh | Nguồn Dev | Tệp BASE | Hash nguồn và APK Dev |", "|---|---|---|---|"]
    for row in report["gaps"]:
        match = {True: "Trùng", False: "Khác", None: "Chưa rõ"}[row["dev_apk_matches_source"]]
        lines.append(f"| {row['name']} | {_md(row['source'] + '#' + str(row['line']))} | {_md(row['reference'])} | {match} |")
    if not report["gaps"]:
        lines += ["| Chưa đủ bằng chứng đối chiếu | — | — | — |"]
    lines += ["", "## Đối chiếu theo nhóm", "", "Các nhóm có hướng kiểm cụ thể và các thay đổi được trình bày trước. "
              "Xem features.json để tra toàn bộ module, thông điệp và trạng thái từng thao tác.", ""]
    for f in report["features"]:
        key, delta = f["id"], f["delta"]
        if not f["review"] and delta["status"] in {"unchanged", "first_observation"}:
            continue
        matrix = f["matrix"]
        actual = (f"{matrix['milestone2_status']} · UI {matrix['UI_READY']} · logic {matrix['LOGIC_READY']} · tích hợp {matrix['INTEGRATED']}"
                  if matrix else "Không có dòng module tương ứng trong ma trận.")
        comp = f["dev"]
        match = (f"{comp['same']} trùng, {comp['different']} khác, {comp['unknown']} chưa rõ, {comp['absent_path']} vắng ở đường dẫn gốc "
                 f"(trong đó {comp['same_hash_other_path']} có cùng hash tại đường dẫn khác)."
                 if comp else "Chưa có danh mục APK Dev.")
        lines += [f"### {f['priority']} · {f['name']} · {_md(key)}", "",
                  f"{f['integration']} {f['category']} {f['coverage']}", "",
                  f"- BASE có {f['files']} tệp, {f['functions']} dấu hàm, {f['network_calls']} điểm gọi mạng và "
                  f"{f['unlock_calls']} dấu kiểm mở khóa. Ví dụ {_join(f['examples'], 2)}.",
                  f"- APK Dev · {match} Trạng thái dự án · {actual}",
                  f"- Thông điệp {_join(f['messages'], 3)}. Bảng liên quan theo tên {_join(f['config_candidates'], 3)}.",
                  f"- Nguồn cần đối chiếu {_join(f['project_candidates'], 4)}.",
                  f"- {f['client']} {f['server']} {f['database']} {f['test']}", ""]
        if delta["status"] not in {"first_observation", "unchanged"}:
            lines += [f"Chênh lệch {_md(delta['status'])} · +{delta['added']} / sửa {delta['modified']} / bớt {delta['removed']}. "
                      f"Ví dụ {_join(delta['examples'], 2)}.", ""]
    return "\n".join(lines) + "\n"


def analyze(project, version, base, dev, previous, sources):
    matrix, operations = _matrix(project, sources)
    blocked = sorted(k for k, row in matrix.items() if row["milestone2_status"] == "BLOCKED"
                     and k.startswith("panel:"))
    gaps = _gaps(project, base, sources, blocked, version, dev)
    dev_hashes = {record["sha256"] for record in dev.values() if record.get("sha256")}
    filenames = defaultdict(list)
    for path in sources:
        filenames[path.rsplit("/", 1)[-1]].append(path)
    current, past = _group(base), _group(previous or {})
    records = []
    for key, paths in current.items():
        f = _feature(key, paths, past.get(key, set()), base, dev, previous, matrix, operations,
                     filenames, version)
        f["review"] = not key.startswith("tm/") and key.split("/", 1)[1] in GUIDES
        if f["dev"]:
            f["dev"]["same_hash_other_path"] = sum(
                p not in dev and base[p]["sha256"] in dev_hashes for p in paths)
        f["project_hashes"] = {p: sources[p]["sha256"] for p in f["project_candidates"]}
        f["tables"] = {p: [table["name"] for table in base[p].get("tables", [])] for p in f["config_candidates"]}
        records.append(f)
    records.sort(key=lambda f: (f["priority"], not f["review"], f["id"]))
    summary = dict(features=len(records), modules=sum(not k.startswith("common/") for k in current),
                   blocked_branches=len(blocked), confirmed_gaps=len(gaps),
                   gap_sources_matching_apk=sum(g["dev_apk_matches_source"] is True for g in gaps),
                   new_candidates=sum(f["delta"]["status"] == "new_candidate" for f in records),
                   changed_candidates=sum(f["delta"]["status"] == "changed_candidate" for f in records),
                   resource_changes=sum(f["delta"]["status"] == "assets_or_config_only" for f in records))
    return dict(version=version, summary=summary, has_dev=bool(dev), has_previous=previous is not None,
                matrix_available=bool(matrix), removed_groups=sorted(
                    k for k in past.keys() - current.keys() if not any(p.startswith("hot/") for p in past[k])),
                unobserved_hot_groups=sorted(
                    k for k in past.keys() - current.keys() if any(p.startswith("hot/") for p in past[k])),
                blocked=blocked, gaps=gaps, features=records)


def generate(project: Path, output: Path, version: str, base: dict, dev: dict,
             previous: dict | None, *, sources: dict | None = None) -> dict:
    """Create a new report set in a staging directory. No writes to project sources."""
    if sources is None:
        if __package__:
            from .compare import source_inventory
        else:
            from compare import source_inventory
        sources = source_inventory(project)
    report = analyze(Path(project), version, base, dev or {}, previous, sources)
    output = Path(output)
    output.mkdir(parents=True, exist_ok=True)
    for name, data in (("features.json", json.dumps(report, ensure_ascii=False, indent=2) + "\n"),
                       ("features.md", _markdown(report)), ("TASKS.proposed.md", _backlog(report))):
        with (output / name).open("x", encoding="utf-8", newline="\n") as stream:
            stream.write(data)
    return report["summary"]
