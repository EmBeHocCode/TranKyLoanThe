"""Join reviewed phase 3 operations to the scan and generate drill-downs by source scope."""
import argparse
import csv
import json
from collections import Counter, defaultdict
from pathlib import Path
import content

# Each operation is anchored to a reviewed base branch callsite.
OPERATIONS = """login|Đăng nhập tài khoản|LoginProxy|980|Xác thực và lấy quyền vào world.
prelogin|Kiểm tra nhân vật|LoginProxy|1009|Chọn nhánh tạo mới hoặc đăng nhập theo UID.
enter|Vào sảnh|LoginProxy|1093|Khởi tạo game data sau phản hồi thành công.
create|Tạo nhân vật|CreateUserProxy|59|Gửi template và tên. Kiểm tra lỗi trùng hoặc không hợp lệ.
rename|Đổi tên|UserInfoProxy|80|Server xác nhận quyền và cập nhật tên.
gender|Đổi giới tính|UserInfoProxy|221|Kiểm tra gate, phí và cập nhật profile khi có đủ config.
avatar-frame|Trang bị khung avatar|HeadFrameProxy|186|Gửi frameId. Các tab UI tách list khung theo loại và lấy trạng thái từ model.
formation-read|Tải đội hình|FormationProxy|78|Cập nhật model đội và slot.
formation-place|Đặt tướng vào đội|FormationProxy|393|Gửi slot và hero ID. Xác minh ownership và quy tắc cùng prototype.
formation-swap|Đổi hai ô đội hình|FormationProxy|313|Đổi vị trí nguyên tử và trả snapshot mới.
formation-remove|Rời đội|FormationProxy|255|Xác minh giới hạn tháo và cập nhật slot.
hero-level|Tăng cấp tướng|HeroProxy|172|Kiểm tra chi phí, trần và biến thể tăng nhanh.
hero-evolve|Tiến cấp tướng|HeroProxy|198|Cùng giao dịch tiêu nguyên liệu và đổi bậc.
hero-star|Tăng sao tướng|HeroProxy|361|Xác minh bảng nguyên liệu và level gate.
hero-upgrade|Nâng phẩm tướng|HeroProxy|633|Tính phí authoritative theo bậc thực tế.
hero-awake|Thức tỉnh tướng|HeroProxy|1201|Đọc chi phí, điều kiện và ảnh hưởng chỉ số.
recruit|Chiêu mộ một lần|RaffleProxy|665|Xác minh pool, phí, quota và reward.
recruit-multi|Chiêu mộ nhiều lần|RaffleProxy|782|Thêm fixture pity và tính thưởng nhiều lượt.
recruit-milestone|Quà may mắn chiêu mộ|RaffleProxy|913|Khóa claim theo kỳ và mốc.
equipment|Cường hóa trang bị|ArmProxy|154|Áp phí và trạng thái instance nguyên tử.
treasure|Cường hóa bảo vật|ArmProxy|604|Kiểm tra vật liệu/instance và mức đích.
godarm|Tẩy luyện thần binh|GodArmProxy|82|Tách roll, lưu và hủy. Lưu bản chờ trước khi chốt.
godanimal|Tăng sao thần thú|GodAnimalProxy|55|Kiểm tra ID instance và gate từ config.
item-use|Sử dụng vật phẩm|BagItemProxy|42|Kiểm tồn kho và hiệu ứng item.
item-craft|Ghép vật phẩm|BagItemProxy|172|Tính công thức và giới hạn stack.
shop|Mua hàng|BaseShopProxy|583|Xác định bảng hàng, giá và giới hạn từ server.
copy-attack|Vào trận phó bản|CopyFightProxy|91|Xác nhận chương, ải và phí theo kết quả.
copy-pass|Kết thúc ải|CopyProxy|702|Có thêm biểu thức fightInfo or {} trong danh sách gửi. Quyền quyết kết quả cần server.
copy-sweep|Càn quét|CopyProxy|904|Kiểm tra điều kiện sweep, quota và sao.
copy-chest|Nhận quà sao chương|CopyProxy|635|Đối chiếu mốc sao, khóa claim theo chương.
arena|Thách đấu đấu trường|ArenaProxy|164|Xác nhận lượt, vị trí, đối thủ và kết toán rank.
boss-enter|Vào hoạt động boss|BossProxy|178|Gate lịch và trạng thái instance.
boss-attack|Đánh boss|BossProxy|215|Kiểm tra cooldown và HP/chia thưởng.
guild|Tạo bang hội|LegionProxy|232|Chốt điều kiện, số thành viên, phí và tên.
guild-contribute|Cống hiến bang|LegionProxy|408|Ghi phí, đóng góp và mốc nguyên tử.
quest|Nhận nhiệm vụ hoàn thành|TaskProxy|107|Xác nhận tiến độ và tiêu chí hoàn thành phía server.
achievement|Nhận quà điểm thành tựu|AchievementProxy|172|Điều kiện điểm và claim duy nhất.
mail|Đọc thư|MailProxy|57|Kiểm quyền xem và cập nhật trạng thái đọc.
vip|Mua quà VIP|VipProxy|361|Server kiểm entitlement và mốc đã nhận.
signin|Điểm danh|SignInProxy|43|Chốt chính sách ngày. Hằng endpoint chưa resolve trong baseline.
ranking|Xếp hạng lực chiến liên server|RanklistProxy|353|Tra thứ hạng và quy tắc tie-break theo season.
launch-event|Nhận quà cấp khai server|ActStarProxy|47|Chốt lịch, ID event và điều kiện theo thế giới.
event-rain|Hồng bao sự kiện|ActStarProxy|112|Có RPC nhận vàng. Quota và lịch cần cấu hình hợp lệ.
countrywar|Nhận thưởng nhiệm vụ quốc chiến|NationalWarTaskProxy|61|Có luồng nhận đơn và nhận hàng loạt. Lịch và quyền cần xác nhận.
twins-create|Tạo đội song đấu|TwinsBattleProxy|488|Client có các luồng tạo, đăng ký đội và push cập nhật.
twins-attack|Tấn công trong song đấu|TwinsBattleProxy|1307|Xác minh quyền đội, số lượt và trạng thái đối thủ.
godarm-choose|Nhận mốc chọn thần binh|GodArmChooseProxy|72|Tra thiết lập chọn template và kỳ sự kiện.
assistant-sweep|Càn phó bản thần binh qua trợ lý|LittleAssistantGodArmProxy|85|Có luồng càn bằng trợ lý riêng. Kiểm giới hạn theo hoạt động.
anniversary|Quà đăng nhập kỷ niệm|ActNineYearsLoginProxy|89|Có trình nhận quà đăng nhập. Cần lịch bật và trạng thái kỳ.
"""

TABLES = {
    'login': 'identity', 'prelogin': 'characters', 'enter': 'characters', 'create': 'characters',
    'rename': 'characters', 'gender': 'characters', 'godarm': 'equipment_instances',
    'shop': 'wallet_balances|inventory_stacks|period_counters',
    'recruit': 'period_counters|reward_grants|hero_instances',
    'recruit-multi': 'period_counters|reward_grants|hero_instances',
    'recruit-milestone': 'period_counters|reward_grants',
    'copy-pass': 'battle_reports|stage_progress|reward_grants',
    'arena': 'battle_reports|season_rank_entries|period_counters',
    'mail': 'mail_messages', 'vip': 'reward_grants|period_counters',
    'signin': 'period_counters|reward_grants', 'ranking': 'season_rank_entries',
}
PHASE2 = {'login','prelogin','enter','create','formation-read','formation-place'}

ap = argparse.ArgumentParser(description=__doc__)
ap.add_argument('reports', type=Path)
ap.add_argument('--assets', type=Path, default=content.root())
args = ap.parse_args()
reports = args.reports.resolve()

def read(name):
    with (reports/name).open(encoding='utf-8-sig', newline='') as handle:
        return list(csv.DictReader(handle))

def md(value):
    return (value or '—').replace('|', '\\|').replace('\n', ' ')

def source_link(path, line, label=None):
    return f"[{label or (Path(path).stem + ':' + str(line))}](../../../GameAssets/{path}#L{line})"

def sample(parts, limit):
    return ' · '.join(dict.fromkeys(parts[:limit])) or '—'

def by_scope(rows):
    grouped = defaultdict(list)
    for row in rows:
        grouped[row['scope']].append(row)
    return grouped

rpc = read('CLIENT_SERVER_MAPPING.csv')
ui = by_scope(read('UI_LINKS.csv'))
flow = by_scope(read('FLOW_EVIDENCE.csv'))
cfg = by_scope([r for r in read('CONFIG_MAPPING.csv') if r['kind']=='feature_reader_call'])
refs = defaultdict(Counter)
resource_rows = read('RESOURCE_LINKS.csv')
for row in resource_rows:
    for scope in set(row['scope'].split('|')):
        refs[scope][row['evidence']] += 1
matrix = [r for r in read('FEATURE_MATRIX.csv') if r['record_type']!='verified_operation']
file_cols = list(matrix[0])
scope_rows = {r['scope']:r for r in matrix if r['record_type']=='source_scope'}
operations = []
scope_operations = defaultdict(list)
for spec in OPERATIONS.splitlines():
    key, title, proxy, line, note = spec.split('|')
    candidates = [r for r in rpc if r['source'].endswith('/'+proxy+'.lua')
                  and r['line']==line and '/game_TM/' not in r['source']]
    if len(candidates)!=1:
        raise ValueError(f'{proxy}:{line} has {len(candidates)} source matches.')
    r = candidates[0]
    s = scope_rows[r['scope']]
    scope_operations[r['scope']].append((title, r, note, TABLES.get(key,'')))
    options = {k:s[k] for k in ('route','layout','ui_action_candidates','config_tables','config_reader_ids')}
    operation = dict(id='operation:'+key,record_type='verified_operation',scope=r['scope'],name_en=r['function'],
                     name_vi=title,source=r['source'],line=line,evidence=note,rpc_actions=r['method'],
                     lifecycle='static_handler_and_rpc_confirmed',
                     implementation_state='dev_slice_phase2_tested' if key in PHASE2 else 'analysis_only',
                     not_proven='original_server_validation_and_runtime_behavior',**options)
    operations.append(operation)

with (reports/'FEATURE_MATRIX.csv').open('w',encoding='utf-8-sig',newline='') as stream:
    writer=csv.DictWriter(stream,fieldnames=file_cols)
    writer.writeheader()
    writer.writerows(matrix)
    writer.writerows(operations)

sections = [
    '# Tra theo module · Lua 1.4.4199','',
    'Mỗi phần là một scope source. Các giá trị đếm gồm callsite hoặc tham chiếu, có thể lặp giữa các scope.',
    'Các ví dụ UI chỉ thể hiện literal hoặc handler ứng viên trong cùng module. Kiểm tra mapping theo từng nút trong source.',
    'Phần “Đã đọc tay” nối thao tác với callsite chính. Với scope còn lại, đây là chỉ mục tĩnh.',
    'Tra danh sách đầy đủ theo scope trong [UI](UI_LINKS.csv), [RPC](CLIENT_SERVER_MAPPING.csv), [config](CONFIG_MAPPING.csv), [hook](FLOW_EVIDENCE.csv) và [tài nguyên](RESOURCE_LINKS.csv).','',
    '## Mục lục','','| Scope | Dấu vết truy cập và nghiệp vụ | Callsite | UI | Config |','|---|---|---:|---:|---:|',
]
rpc_by_scope=by_scope(rpc)
for i,(scope,row) in enumerate(scope_rows.items(),1):
    label = 'Có dấu vết registry' if row['lifecycle']=='reachable_candidates' else 'Chưa nối registry'
    if scope_operations[scope]:
        label += f', {len(scope_operations[scope])} thao tác đã đọc tay'
    sections.append(f'| [{md(scope)}](#scope-{i}) | {label} | {len(rpc_by_scope[scope])} | {len(ui[scope])} | {len(cfg[scope])} |')
for i,(scope,row) in enumerate(scope_rows.items(),1):
    us, rs, cs, fs = ui[scope],rpc_by_scope[scope],cfg[scope],flow[scope]
    sections += ['',f'<a id="scope-{i}"></a>',f'## {scope}','']
    sections.append('Source: '+', '.join(f'[{Path(p).name}](../../../GameAssets/{p})' for p in row['source'].split('|') if p))
    sections.append('')
    sections.append('Route/layout mẫu: '+sample([
        source_link(r['source'],r['line'],md(r['value'])) for r in us
        if r['kind'] in {'layout_literal','named_route_reference'}
    ],5)+'.')
    sections.append('')
    sections.append('Handler và tín hiệu mẫu: '+sample([
        source_link(r['source'],r['line'],md(r['value']))
        for r in us if r['kind']=='widget_handler_candidate'
    ]+[source_link(r['source'],r['line'],r['symbol']) for r in fs],5)+'.')
    sections.append('')
    sections.append('Reader mẫu: '+sample([
        source_link(r['source'],r['line'],md(r['reader']+' → '+r['db']+':'+r['table']))
        for r in cs if r['table']
    ],5)+'.')
    sections.append('')
    sections.append('RPC/push mẫu: '+sample([
        source_link(r['source'],r['line'],md(r['method'] or r['function'] or r['action'])) for r in rs
    ],5)+'.')
    if refs[scope]:
        sections+=['','Tham chiếu tài nguyên theo kết quả: '+', '.join(f'`{k}` {n}' for k,n in refs[scope].most_common())+'.']
    if scope_operations[scope]:
        sections+=['','### Đã đọc tay','','| Tính năng | Hành vi quan sát hoặc điểm kiểm thử | RPC / trường đọc được | Bảng Dev đề xuất |','|---|---|---|---|']
        for title,r,note,store in scope_operations[scope]:
            rpc_str=' · '.join(md(r[k]) for k in ('method','request_shape','observed_response_fields') if r[k])
            sections.append(f"| {source_link(r['source'],r['line'],title)} | {md(note)} | {rpc_str or 'Tra callsite'} | {md(store)} |")
(reports/'MODULE_INDEX.md').write_text('\n'.join(sections)+'\n',encoding='utf8')
layout_root = args.assets / 'exported/ui_layouts/jsonUI'
widget_count = 0
layout_scopes = defaultdict(set)
for scope, candidates in ui.items():
    for entry in candidates:
        if entry['kind'] == 'layout_literal':
            name = Path(entry['value']).name.removesuffix('.pb').removesuffix('.json')
            layout_scopes[name].add(scope)
with (reports/'LAYOUT_WIDGETS.csv').open('w',encoding='utf-8-sig',newline='') as stream:
    writer = csv.writer(stream)
    writer.writerow(('layout','scope_candidates','node_path','node_name','type',
                     'touchable','visible','x','y','width','height','resource_refs'))
    for file in sorted(layout_root.rglob('*.pb.json')):
        layout = json.loads(file.read_bytes())
        scopes = '|'.join(sorted(layout_scopes[file.name.removesuffix('.pb.json')]))
        stack = [('0', layout['widgetTree'])]
        while stack:
            node_path, node = stack.pop()
            options = node.get('options',{})
            widget = options.get('widgetOptions',options)
            refs = sorted({v['path'] for v in options.values()
                           if isinstance(v,dict) and isinstance(v.get('path'),str) and v['path']})
            writer.writerow((file.relative_to(layout_root).as_posix(),scopes,node_path,
                             widget.get('name',''),node.get('classname',''),
                             widget.get('touchAble',''),widget.get('visible',''),
                             widget.get('x',''),widget.get('y',''),widget.get('width',''),
                             widget.get('height',''),'|'.join(refs)))
            widget_count += 1
            children = list(enumerate(node.get('children',[])))
            stack.extend((f'{node_path}/{i}',child) for i,child in reversed(children))
print(json.dumps({'scopes':len(scope_rows),'reviewed_operations':len(operations),'matrix_rows':len(matrix)+len(operations),
                  'layout_widgets':widget_count,'resource_evidence':Counter(r['evidence'] for r in resource_rows)},ensure_ascii=False))
