# Checklist · Giai đoạn 4, Mốc 2

Checklist này theo phạm vi I–XIV. Trạng thái `NOT_STARTED`, `IN_PROGRESS`, `PARTIAL`, `BLOCKED`, `COMPLETED` áp dụng cho từng yêu cầu. Các trạng thái cấu trúc và regression chỉ mô tả lát cắt được kiểm thử. Tính năng gameplay chưa có đủ dữ liệu hoặc chưa qua client/server/database vẫn để mở.

## Active Goal · Hoàn thiện Trận Ký Loạn Thế · IN_PROGRESS · 17/12/2026

[Goal chính](Docs/Goals/GOAL_TranKyLoanThe.md) thay chỉ đạo tuần tự trước đây. G01–G15 giữ vai trò đối chiếu phạm vi và lịch sử. Tiếp tục cây Tướng, ưu tiên IX.5, XII, XV và vòng chơi tài khoản → đội hình → chiến đấu. Chỉ phiên chính điều khiển MSI Pie64, serial 127.0.0.1:5555.

- BASE com.babeltime.sg2.zyx 2.2.8 (7775), SHA-256 bên dưới. Analyzer thu 17/12/2026 12:41:36 UTC, package Lua 1.4.2350, script 1.4.4199, SVN 454133, CSV 450878. Xác minh lại APK trên MSI. Trạng thái Hot Update xem BASE-HOT-01. Không xác nhận parity live từ dữ liệu đóng gói.
- Dev QA vn.trankyloan.the.localdev.qa 0.4.2-localdev (3), Build/G01/dev-aligned.apk SHA-256 5f1f05b1306e9b9952ae78ca5e3d27d5e4e50e77580e432b9b0a967fc74b9fc8, host thử 5196. Dev 49 vn.trankyloan.the.localdev ca59dae9f354… là gói khác. Source đầu vào main 9de9a13 và working tree. Gói 4 9201e7df0d2c… là mốc trước tích hợp.
- Gói 5 3bdebd4f23b7… đã kiểm chữ ký, 58 tệp Lua kể cả vi_VN, 141 layout, 115 hợp đồng widget. Gói 6 c3602256b6db… thêm khung phẩm chất/chân dung 100 × 100, gói 7 tệp 192.956 byte. Overlay LuaJIT của bộ kiểm trước đạt 141 layout, 115 widget và 209 module. MSI tải gói 6, mở Đội Hình → Bố Trận khi trống → Chọn chủ tướng → Xem chi tiết → Ra trận, kéo tướng sang ô 5, Back, đóng/mở lại. SQLite trước/sau và reopen đều quick_check OK, FK 0. Revision đổi 1 → 3, main slot 1 và battle slot 5. Màn Tướng hiển thị nhãn Đã ra trận. Ô cấp 2 báo khóa đúng. Gói này dùng lại HeroChooseItem, BaseHeroIcon, FormationPanel và resource loader. BASE live chưa được thao tác đổi dữ liệu.

- Checkpoint native cây Tướng, gói 6. Ảnh tại Build/G02/hero/qa6-choose.png, qa6-info.png, qa6-draft.png, qa6-moved.png, qa6-saved.png, qa6-restored-board.png, log reopen.log và DB proof before.json, after.json, reopened.json. Người chơi đã đưa Main vào đội hình và lưu vị trí battle thật. Các tab Tiến cấp, Cách nhận nguyên liệu, Cường hóa trang bị giữ phản hồi trung thực khi backend chưa có dữ liệu hoặc nghiệp vụ. Không gọi thành công giả.
- Gói 7 E8EA899F9538… đã cập nhật host QA 5196 sau gói 6. Từ Tướng → Tiến cấp → Cách nhận → Phó Bản Chính, nút Đến mở màn Phó bản thường. Ảnh Build/G02/hero/qa7-guide-route.png. Đây là điều hướng UI, chưa mở trận hay cấp thưởng.

- 18/12/2026 · G07 PARTIAL · source db6324bbc6192b57ded0dff960a6c1b49dde2023. QA APK 5f1f05b1 ở trên, ZIP 10 23763dc2f10b667ba111b77b39c9cfd1c7197eb9af33e64c626136384d1758f9, manifest 97ee140ffb21c8087961978786aa6b2cbfdb0e415b549703c1acf16b0a9c2d6d. Host Testing 5197 DLL 436d626d9d4eb5ecf385d20e2bc7f3842c1ddc58269e9dd4ba50424bf6d7d02c, schema e6bbcbbdfedd33453982aca6d88648bb2074e1a629bc036511898235b4cd4cac, evolution 119ea36a6d87b6cdcb54535cad2a2e209d06f1185c391a0505e5871d02189cd5.
- MSI Pie64 · Tướng → Tiến cấp → Tăng Nhanh. Trên bản sao QA cấp 1 với 50 × 10010 cấp thử, Hủy giữ nguyên 50 và revision 4. Xác nhận rule 5000201 trừ 50 đúng một lần, 0 bạc, instance 6 lên +1, cùng tab, revision 5, main 1 và battle 5. Bậc +2 cần Lv15 và 150 viên. Sau dừng app và restart host riêng, đăng nhập lại bằng phiên đã lưu, UI +1 và SQLite khớp, 24 revision không đổi, quick_check OK và FK 0. HP 400 → 700, công 40 → 170 gồm thiên phú +100 ngoài dự báo cơ bản 70. Chưa xác nhận toàn bộ lực chiến.
- Bằng chứng local Build/G02/hero/qa-progression/qa10-{materials,quote,cancel,reconfirm,committed,level-gate,restart,restored-detail,restored-progress}.png và {before,cancel,after,reopened}.json. Build/G02/hero/regression8b.log đạt 156/156 .NET, lua10.log đạt kiểm LuaJIT. Giao dịch client–server–SQLite đã kiểm riêng, chưa có nguồn kiếm tự nhiên cấp 1. Tiếp theo sửa tiêu đề thông báo Tướng và theo đúng ID khi đổi vị trí Đội hình. Native Khiêu chiến còn cần Java Bridge mới và dữ liệu trận BATTLE-SOURCE-01.

- 18/12/2026 · QA 11 · d9cc18d7825533618b583974a41c7b12149d64b0. Cùng APK 5f1f05b1, ZIP e0b4bdac2e3ce3312cfa9b598a95f7437199e05ffb124ae6e2a1abd1c4214b0e, revision b5222ec16c2f0125663ec45a329bca7dd02d547d1d3eb6cd1b108cfe5c2d40bc. Đã đưa reverse 5196 về 5196, host QA gốc f0a0456f670911882e0c91a175035fe70acae37156d9bbda24ceac130743c724, dừng 5197. normal11.json xác nhận revision 3, +0, 0 viên và đội hình gốc, không nhập fixture. Cùng schema và 24 revision như trên.
- MSI QA · Tiến cấp thiếu nguyên liệu hiện đúng tiêu đề. Cách nhận → Đến mở chương 1 → Quân Hoàng Cân 1. Biểu tượng rơi chỉ là thông tin UI. Chiến báo chưa kết nối kiểm tra đội hình trên APK hiện hành. Shop Luận Võ chưa có nghiệp vụ. Bằng chứng Build/G02/hero/qa-progression/qa11-{normal,progress,insufficient,source,shop-unavailable,route,chapter,stage,challenge}.png. Sửa theo instance khi tướng chuyển ô hoặc rời đội hình, mới kiểm bằng LuaJIT (lua11.log). Cần thêm native nhiều tướng.
- Server build riêng 8235f2b9281121f980a86d7d52625f26742151432cd54d4482f024b845c30f3a cho phép GET deployment theo ID ải. 156/156 .NET đạt trên 5198 (Build/G02/hero/deployment11.log). Chưa thay DLL 5196. Xem BRIDGE-QA-01, BATTLE-SOURCE-01. Tiếp tục nhánh nguồn nhận, trạng thái khóa và điều hướng Tướng.

- 18/12/2026 · QA 12 · APK, host 5196, schema và catalog như QA 11. ZIP 82.770 byte d5fcdeb58c0d022a74d485c1b7ac6ca467991875a9eb8dd963aedc160f594362, manifest 68008dde4fdde77b87e1688716549e80faeda995655f81286d14e2c2a351370e. Cách nhận dùng cùng gate với sảnh cả khi bấm. MSI cấp 1 hiện Phó Bản Ngày mở cấp 22, chạm hiện Nguồn nhận và không chuyển màn, đóng rồi Đến mở Phó Bản Chính. Ảnh Build/G02/hero/qa-progression/qa12-{boot,progress,guide,locked,back,route}.png. LuaJIT lua12b.log kiểm thêm snapshot cũ và điều kiện nhiệm vụ. Chưa thử native đúng/sau cấp 22, chưa chứng minh vật phẩm rơi. Tiếp theo kiểm Ghép mảnh trên bản sao riêng.

- 18/12/2026 · QA 12 · G06 PARTIAL · Source 4415d34, APK 5f1f05b1… và ZIP d5fcdeb5… như trên. Host thử 5197 DLL 8235f2b9281121f980a86d7d52625f26742151432cd54d4482f024b845c30f3a, schema e6bbcbbdfedd33453982aca6d88648bb2074e1a629bc036511898235b4cd4cac. Catalog mảnh a25dd30c360940bc26de722c635c7384a2c1163e09944a16b1e98f05cb05a2c5. Cấp thử 10 mảnh 50001 trên DB sao riêng. MSI hiện 10/10 và chấm đỏ → Ghép một lần trừ 10, tạo Đinh Nguyên 500 instance 7 cấp 1, hết chấm đỏ, 2/200 tướng. Ra trận ô 2 → Bố trận → Back. Revision 6 → 7 → 8 → 9. Khởi động lại app và server giữ đúng một biên nhận ghép, Main +1 và Đinh Nguyên ở ô chiến đấu 5/6. Đối chiếu 24 revision, dữ liệu và biên nhận tại Build/G02/hero/qa-progression/frag-{before,after,placed,lineup,restored}.json và qa12-{fragment-tab,composed,owned,new-detail,place,restored-lineup}.png.
- Chưa kiểm tự kiếm mảnh, ghép nhiều, popup nhận, LC đầy đủ. Cần rà tên/hình Mảnh 1, hai mô tả kỹ năng còn tiếng Trung, xử lý timeout ghép và kiểm lại dữ liệu ải khi bấm Cách nhận.

### Lịch sử checkpoint G02 · 17/12/2026

Chủ dự án đã kích hoạt riêng [G02](Docs/Goals/G02_CLIENT_SNAPSHOT_HUD.md) sau khi chốt G01 tại `9de9a13`. Phạm vi II.1, II.8, IX.1–5, XII.11, A2.1–3 và XV gồm đối chiếu bản đóng gói, tài nguyên, shell và HUD, đường vào G03–G07 và phân loại chênh lệch. Chỉ phiên chính điều khiển MSI và tích hợp Git. Ba phần đối chiếu độc lập gồm snapshot, ma trận và danh mục tài nguyên.

Khóa BASE MSI Pie64 2.2.8 (7775), SHA-256 `4327e8559e81f449db116a23aa8ca22135987d4febee1f70e2c4e99caff875a4`, script 1.4.4199. Chưa xác minh Hot Update. Đầu vào Dev QA `5f1f05b1` và gói `054f2692c294` khác Dev 49 của báo cáo đầu. Trên QA, Back từ thông báo Hảo Hữu đưa người chơi ra màn đăng nhập. Xem ảnh 01–04 trong `Build/G02`. Kiểm lại sau khi sửa cùng các luồng sảnh, menu và kết nối lại.

## G01 · COMPLETED · 17/12/2026

**[G01 — Source Structure & Git](Docs/Goals/G01_SOURCE_STRUCTURE_GIT.md) · `COMPLETED`.** Chủ dự án đã [nghiệm thu](#g01-acceptance) ngày 17/12/2026 tại checkpoint [`96a7e0766dca0a8925ad802586aa89ca12416066`](https://github.com/EmBeHocCode/TranKyLoanThe/commit/96a7e0766dca0a8925ad802586aa89ca12416066) trên `main`. [Checklist](Docs/Goals/Checklist.md) ghi đủ 6/6 tiêu chí kỹ thuật đã đạt.

Quy tắc kích hoạt từng Goal ở thời điểm G01 đã được Goal chính mới thay thế. [Master Goal cũ](Docs/Goals/Reference/MASTER_GOAL_ORIGINAL.txt) chỉ để tra cứu phạm vi. Những chỉ dẫn chạy song song hay tự tiếp tục trong lịch sử không kích hoạt công việc.

| ID hiện có | Công việc G01 và bằng chứng cần có | Trạng thái |
|---|---|---|
| I.1–2, II.6–8 | Đầu vào [QA54](#qa54-handoff), main 5d603b8, GitHub 36f0468, 41 tệp sửa và 44 tệp mới. Giữ mã, DB, tài nguyên và bằng chứng. | Đã đối chiếu |
| III.1–6, IV.1–5, V.1–5, VI.5, IX.2–3, XIII.1–3, XIII.6 | Đã kiểm 12 vùng, 11 project, SQL nhúng, dependency không vòng và một nguồn gameplay. Chỉnh tham chiếu và ignore. Xem [SOURCE_STRUCTURE](Docs/SOURCE_STRUCTURE.md). | Đạt |
| VIII.1–5, XI.4–5, XIII.4 | DB mới và fixture 2 → 3, phục hồi từng cặp và rollback lỗi. Không dùng DB vận hành. | Đạt |
| X.1–4, XI.1–3, XI.6–13, XIII.5 | Release, LuaJIT, HTTP, Dev QA, MSI và quay lại màn trước. Chỉ kiểm hồi quy theo phạm vi G01. | Đạt |
| XII.11–13, XIV.1–4, A7 | Đã phân công ID, thống nhất một Goal, giữ lịch sử và điều kiện nghiệm thu. Đã đối chiếu GitHub main 76a9a2f sau khi rà diff. | Đạt |

Không còn việc triển khai hay blocker bắt buộc trong G01. HOST-01 và các phần gameplay chưa đạt nằm ngoài G01. Tại thời điểm nghiệm thu G01, G02–G15 giữ `NOT_STARTED`.

## Phân công ID · I–XIV, A1–A7 và XV

Cột Goal trong các bảng dưới đây chỉ nơi chịu trách nhiệm chính cho từng ID, kể cả ID đã đạt. Các mục tổng VI và XII được nghiệm thu cùng nhánh con và Goal liên quan trong [Checklist](Docs/Goals/Checklist.md). G01 kiểm cấu trúc, G15 đối chiếu cuối. XV (Việt hóa) do G14 chốt, mỗi Goal kiểm phần giao diện mình chạm tới. G01 không xác nhận lại gameplay toàn bộ.

- **Phối hợp** gồm APK-01 và MSI-01 do G01 quản lý mốc đầu, các Goal kiểm lại bản tương ứng. CONFIG-01 thuộc G08, HOST-01 thuộc G15. Các mã V4-xxx là phiên bản hoặc checkpoint, không phải tính năng độc lập.
- **Nghiên cứu** gồm LV-01/02 và UNLOCK-01/02 cho G03–G04, ATTR-01 và FC-4199-01 cho G07, FORM-01/02 cho G06, PVE-01 cho G04, ECON-4199-01 cho G10 và APPEAR-01–13 cho G12.
- **Ma trận** dùng goal_id làm đầu mối cho từng tính năng. goal_basis bắt đầu bằng BACKLOG_ là việc cần phân loại thêm, không phải bằng chứng đã thực hiện. G02 xác minh route và gate. G14 rà biến thể, nguồn dùng chung và phần dư. Chỉ đối chiếu báo cáo cũ theo ID, không thay ma trận gốc bằng bản chiếu của một APK.

## Lịch sử điều phối · Track A, B và C song song

- **Track A · vòng lặp chơi được** — Duy trì và mở sớm luồng Account/Character → tân thủ → Campaign/Battle → Reward/EXP/Level → Feature Unlock → Recruitment/Inventory/Equipment/Formation → tiếp tục tiến trình. Ưu tiên nghiệp vụ có thể kiểm chứng qua Client → Server → SQLite và không chờ hoàn tất toàn bộ độ phủ UI.
- **Track B · khôi phục Full Client** — Tiếp tục IX.5, XII và XV theo cây mẹ → nhánh con. Hiện tập trung cây Tướng với link 49, BagSoulPanel, hai tab Tướng/Mảnh Tướng, chi tiết, menu thu gọn, tiến trình, nguồn nguyên liệu, liên kết và popup. Sau mỗi nhánh, kiểm đường vào, Back, trạng thái, hitbox và bằng chứng trong FEATURE_MATRIX.csv. BASE chỉ tham chiếu theo quyền.
- **Track C · nền tảng dùng chung** — Phát triển đồng thời Config/SQLite, Asset Manifest, Resource Mapping, Attribute/Combat Power, Progression/Unlock, Battle Engine, Android Bridge, build, migration, regression và release tooling theo dependency. Một blocker của track không được chặn các track độc lập.
- Giữ mọi mục I–XIV, A1–A7 và XV. Không để Track B biến thành Phase 1 vô thời hạn. Không chuyển cây chỉ vì xong một màn hình, đồng thời cũng không bỏ nhánh UI khi backend đang thiếu. Ghi rõ UI_PACKAGED, UI_READY, LOGIC_READY, INTEGRATED và blocker riêng cho từng nhánh.

## I–IV · Workspace, checkpoint và solution

| ID | Yêu cầu con | Trạng thái | Bằng chứng hoặc phần còn lại | Goal |
|---|---|---|---|---|
| I.1 | Chuẩn hóa trước khi mở gameplay diện rộng | COMPLETED | Release, regression và MSI baseline đã đạt trước khi mở đổi tên và đặt ô trống. | G01 |
| I.2 | Tách source, dữ liệu, APK, log, script test và báo cáo | COMPLETED | Mã và output tách, bản trước refactor chuyển vào Backups. | G01 |
| II.1 | Giữ Dev 03, HUD, UI, menu, panel, animation, màn hình đã có và adapter HTTP/JSON | COMPLETED | Build localhost trước thay đổi gameplay cho 494 mục APK giống byte bản Dev 03 đã nghiệm thu. Client/archive/package gốc được giữ. Độ phủ UI của toàn bộ client gốc theo XII. | G01 |
| II.2 | Giữ localhost và LAN HTTPS | COMPLETED | MSI baseline localhost và LAN đều ghi, restart C# và app, đọc lại roster. | G01 |
| II.3 | Giữ .NET 10, SQLite player và SQLite config 1.4.4199 | COMPLETED | Build Release .NET 10, cấu hình storage tách file. | G01 |
| II.4 | Giữ migration, 281 node và tài khoản, UID, hồ sơ, số dư, đội hình | COMPLETED | Bản sao DB thật nâng v2 → v3 và đối chiếu toàn bộ cột người chơi cũ, hồ sơ, tiền, ô, config 281 node. DB chính giữ nguyên. | G01 |
| II.5 | Giữ LuaBattleMath, 18 test cũ và 20 ca LuaJIT | COMPLETED | 18/18 test trước gameplay. LuaJIT tái tạo đúng 20 ca. | G01 |
| II.6 | Git checkpoint trước refactor | COMPLETED | `b3ee1ff`, Git cục bộ. | G01 |
| II.7 | Sao lưu DB trước refactor | COMPLETED | `Backups/phase4-m2-before-refactor`, SQLite Backup API và manifest. | G01 |
| II.8 | Bảo toàn APK, source, tài nguyên gốc | COMPLETED | `C:/GameAssets` là nguồn đọc. Dev tester thao tác package riêng. | G01 |
| III.1 | Dùng C:/GameRebuild và phân nhóm Client, Server, Database, Config, Resources, Tools | COMPLETED | Cây thực và manifest tài nguyên. | G01 |
| III.2 | Phân nhóm Scripts, Docs, Reports, Build, Logs, Backups | COMPLETED | Có Scripts, Docs, Reports, Build, Logs và Backups, các lệnh đã chạy thực. | G01 |
| III.3 | Phân biệt source tham chiếu, resource thô và resource đã xử lý | COMPLETED | `Resources/sources.json` trỏ tới ba cây đã có. | G01 |
| III.4 | Tách DB chạy, fixture và backup | COMPLETED | `Data`, `Build/Tests`, `Backups`. | G01 |
| III.5 | Tách công cụ phát triển, build output, log, báo cáo và tạm | COMPLETED | Build/Tests và Build/Phase4M2/Temp giữ fixture/tạm. Source và output cũ đã lưu dưới Backups. | G01 |
| III.6 | Cập nhật dependency path và giữ dữ liệu cũ đến khi kiểm chứng | COMPLETED | Cây hoạt động dùng path chuẩn. Source cũ lưu trữ sau nghiệm thu localhost và LAN. | G01 |
| IV.1 | Solution .sln chính thức với src và tests | COMPLETED | [Server/TranKyLoanThe.sln](Server/TranKyLoanThe.sln). | G01 |
| IV.2 | Phân vai Host/Core/Protocol/Persistence/Configuration/Battle/Modules và Network | COMPLETED | Bảy project. Network nằm trong Host vì cùng adapter ASP.NET Core. | G01 |
| IV.3 | Unit, Integration, Regression và Battle tests | COMPLETED | Bốn project tại `Server/tests`. | G01 |
| IV.4 | Directory.Build.props, Directory.Packages.props và global.json | COMPLETED | Quản SDK, Nullable và package tập trung. | G01 |
| IV.5 | Namespace, DI và quy tắc đặt tên nhất quán | COMPLETED | Namespace TranKyLoanThe.GameServer, DI tại Host, quy tắc tên và biên trong Docs/SOURCE_STRUCTURE.md. | G01 |

## V–VIII · Biên nghiệp vụ, battle và dữ liệu

| ID | Yêu cầu con | Trạng thái | Bằng chứng hoặc phần còn lại | Goal |
|---|---|---|---|---|
| V.1 | Host bootstrap, Network kết nối/session, Protocol DTO | COMPLETED | Program chỉ ghép HostBootstrap, HttpPipeline và route module. | G01 |
| V.2 | Persistence truy cập SQLite, Configuration revision, Battle độc lập HTTP | COMPLETED | Repository/migration thực, catalog có cấu hình revision và Battle build riêng. | G01 |
| V.3 | Core tối thiểu, Modules giữ nghiệp vụ | COMPLETED | Core có GameFault. Kiểm tra tên, auth, formation và thưởng được tách sang Modules. | G01 |
| V.4 | Domain độc lập HTTP, Android, Lua UI và SQLite | COMPLETED | Biên nghiệp vụ dùng DTO và repository. Access SQL ở Persistence/Configuration. | G01 |
| V.5 | Không dependency vòng tròn, không Program/GameStore tổng hợp | COMPLETED | Build từ project references. Store account và phòng thử cũ tách riêng. | G01 |
| VI.1 | Account, Character, Economy, Inventory, Hero, Formation | PARTIAL | Luồng cấp quyền nội bộ, ghép mảnh, đội hình và trả trang bị có test riêng. Còn nguồn cấp, định mức và dung lượng túi thật. | G03 |
| VI.2 | Equipment, Recruitment, Campaign, Dungeon, Shop | PARTIAL | Đã có trang bị thường loại 1–4 và API mặc, tháo. Recruitment, Campaign, Dungeon và Shop vẫn cần dữ liệu nghiệp vụ. | G09 |
| VI.3 | Mission, Achievement, Activity, VIP, Mail | PARTIAL | Hoạt động 2 có API, lưu thưởng và callback Lua. Các hệ thống khác chưa đủ căn cứ. | G11 |
| VI.4 | Arena, Guild, Ranking, Boss | NOT_STARTED | Prototype phòng được cô lập khỏi Local Dev. | G13 |
| VI.1a | Account | COMPLETED | Đăng ký, đăng nhập, session ownership và revocation của Dev hiện có. | G03 |
| VI.1b | Character | PARTIAL | Hồ sơ, tạo, đổi tên, quyền khung nội bộ và chọn khung. Còn các phần ở XII.1. | G03 |
| VI.1c | Economy | PARTIAL | Ví, nhận thưởng, phí đổi tên và mở túi có biên nhận. Giá mở túi mới kiểm bằng dữ liệu tổng hợp. | G10 |
| VI.1d | Inventory | PARTIAL | Túi, lọc, ghép mảnh và mở rộng túi tướng, trang bị. Đã thử dùng và bán cả chồng bằng fixture. Thiếu giá thật và định mức. | G05 |
| VI.1e | Hero | PARTIAL | Nhận tướng, ghép, tiến cấp và tăng cấp bằng định mức EXP khớp chính xác trên fixture. Chưa có quy tắc thật cho EXP dư, chọn vật phẩm và tướng dư. | G06 |
| VI.1f | Formation | PARTIAL | Đặt, thay, đổi ô và rút tướng. Trang bị thường ở lại vị trí, trả về túi khi rút. Đã kiểm HTTP/SQLite và callback riêng. | G06 |
| VI.2a | Equipment | PARTIAL | Đồ thường loại 1–4 có kiểm node 3. Tách cấp khởi tạo theo quà và công thức ghép. Chưa xác minh cấp thực tế, phí và kết quả cường hóa. | G07 |
| VI.2b | Recruitment | PARTIAL | Catalog VIP 0 và API đọc hai nhóm đã thử. Chưa có dữ liệu duyệt cho giao dịch và phát tướng. | G10 |
| VI.2c | Campaign | BLOCKED | Chờ cấu hình ải, battle fixture và thưởng. | G04 |
| VI.2d | Dungeon | BLOCKED | Chờ luật từng ải, hạn mức, battle fixture và thưởng. | G09 |
| VI.2e | Shop | NOT_STARTED | Ưu tiên sau khi có catalog và giá authoritative. | G10 |
| VI.3a | Mission | NOT_STARTED | Chưa có handler theo mã nhiệm vụ và điều kiện đã đối chiếu. | G11 |
| VI.3b | Achievement | NOT_STARTED | Chưa có luật tiến độ và nhận mốc. | G11 |
| VI.3c | Activity | PARTIAL | Hoạt động 2 kiểm node, open_lv, ngày mở máy chủ và biên nhận một lần. Chưa có bản chiếu 24 mốc được duyệt hoặc lịch sự kiện khác. | G11 |
| VI.3d | VIP | NOT_STARTED | Chưa xác minh entitlement và điều kiện nhận quà. | G11 |
| VI.3e | Mail | NOT_STARTED | Chưa có mailbox và claim đính kèm trong Local Dev. | G11 |
| VI.4a | Arena | BLOCKED | Cần mô phỏng đúng và luật phân hạng, lượt, thưởng. | G13 |
| VI.4b | Guild | NOT_STARTED | Chưa có membership và quyền theo mode. | G13 |
| VI.4c | Ranking | NOT_STARTED | Chưa có rule xếp hạng theo season. | G13 |
| VI.4d | Boss | BLOCKED | Cần fixture trận, lịch, instance HP và phân thưởng. | G13 |
| VI.5 | Domain/Application/Contracts/Repositories/Validation/Endpoints theo nhu cầu | COMPLETED | Các phần có code thực, theo trách nhiệm. Các module chưa triển khai chưa tạo thư mục rỗng. | G01 |
| VII.1 | Tổ chức khu vực Battle và Formulas | COMPLETED | LuaBattleMath trong Formulas, prototype trong phạm vi riêng. | G01 |
| VII.2 | Models/Attributes/Skills/Buffs/Targets/Effects/TurnSystem/Random/Simulation/Reports/Replay | PARTIAL | Công thức có bằng chứng đã giữ. Các nhóm mô phỏng đầy đủ chờ dữ kiện theo XII. | G04 |
| VII.2a | Models/Attributes/Formulas | PARTIAL | Mô hình thử cô lập, các hàm đã xác minh ở Formulas. Hợp nhất toàn bộ thuộc tính và snapshot chờ catalog. | G04 |
| VII.2b | Skills/Buffs/Targets/Effects | PARTIAL | Đã thử khởi tạo, kích hoạt, chọn mục tiêu, cấm đánh và né bắt buộc bằng dữ liệu tổng hợp. Chưa có đủ config thật, thứ tự buff và ca xác minh từng nguồn hiệu ứng. | G04 |
| VII.2c | TurnSystem/Random/Simulation | PARTIAL | Đối chiếu 7.168 lần sinh số với lib.RandomSeed. RNG dùng chung khi chọn mục tiêu, xét kích hoạt và đánh trúng. Khớp 48 đợt thử, 46 đợt có chọn đích và 36 đợt C# tự tính phản ứng với LuaJIT. Chưa có trace trận thật. | G04 |
| VII.2d | Reports/Replay | PARTIAL | Lưu mã trận, SHA-256, sao và chi phí cho kết quả thắng do server cấp. API chỉ đọc lịch sử của chủ sở hữu. Chưa có nguồn chiến báo thật, xác thực hoặc phát lại. | G04 |
| VII.3 | Bảo toàn thứ tự tính, làm tròn, RNG và chạy lại 20 ca LuaJIT | COMPLETED | Script `RunTests.ps1 -LuaParity` tái tạo JSON và chạy BattleTests đạt. | G04 |
| VII.4 | Kiểm thử nguyên trận và replay | PARTIAL | Đợt PvE trực tiếp đã tái tính đúng từ seed và revision cũ. Lưu, rollback và đọc lại theo chủ sở hữu qua HTTP trên fixture. Kiểm nguyên trận gốc vẫn thiếu config, snapshot, trace RNG và chiến báo chuẩn cùng revision. | G04 |
| VIII.1 | Tách SQLite player và config, giữ cả ba file hiện có | COMPLETED | Hai SQLite tách file, host mới đang dùng DB người chơi V3. Bản Phase 2 giữ nguyên. | G01 |
| VIII.2 | Schema, migration và seed có nguồn chạy thực | COMPLETED | SQL trong `Database` nhúng vào assembly và chạy trong transaction. | G01 |
| VIII.3 | Repository, transaction, backup và fixture cô lập | COMPLETED | Persistence, SQLite Backup API, môi trường Testing và regression. | G01 |
| VIII.4 | Cấu hình tập trung path, IP, port, revision, log level và môi trường | COMPLETED | `Config/Development.json`, `Config/Testing.json`, tham số LAN lúc chạy và build. | G01 |
| VIII.5 | Kiểm dữ liệu trước/sau, tránh reset hoặc ghi đè | COMPLETED | Kiểm DB chính sau cutover: cùng dữ liệu ở các cột cũ, 281 node config, integrity và foreign key sạch. | G01 |

## IX–XI · Client, vận hành và kiểm thử

| ID | Yêu cầu con | Trạng thái | Bằng chứng hoặc phần còn lại | Goal |
|---|---|---|---|---|
| IX.1 | Giữ Cocos/Lua, Java, adapter và các màn hình hiện có | COMPLETED | Cây Dev 03 được chuyển vị trí, 494 mục payload trùng trước thay đổi gameplay. | G01 |
| IX.2 | Tách Lua, Android, cấu hình bảo mật mạng, tooling và resource refs | COMPLETED | `Client/src`, `Client/Config`, `Client/Tooling`, manifest Resources. | G01 |
| IX.3 | Địa chỉ server tập trung, localhost/LAN | COMPLETED | BuildClient đọc URL tập trung. Gameplay có loopback/LAN. Bản preview dùng package riêng và bỏ quyền INTERNET. | G01 |
| IX.4 | HUD, menu, panel và màn hình đã có | COMPLETED | Cây Dev 03 được chuyển nguyên. APK baseline khớp payload và phần đổi tên giữ panel UI_head_changeName. | G02 |
| IX.5 | Hoàn thiện toàn bộ giao diện client gốc được phép tái sử dụng | PARTIAL | APK gameplay giữ 129 module Lua và 96 layout khớp byte. Đã đối chiếu 267 liên kết HUD. LuaJIT kiểm 72 hợp đồng widget, gồm bảng tên, trạng thái ô sảnh, biểu tượng tướng và thông tin ải. Còn 23/96 vướng phụ thuộc tĩnh và 1.015/3.915 trong kho nền. MSI Dev 4fef5744 đã mở sảnh, bản đồ, thông tin ải và Bố Trận. 5 dòng NATIVE_PARTIAL, chưa nghiệm thu toàn bộ. | G14 |
| X.1 | BuildServer và RunServer | COMPLETED | Release, host fixture và log tách. | G01 |
| X.2 | StopServer | COMPLETED | Đã kiểm tra quyền sở hữu PID và thực thi thành công khi restart fixture. | G01 |
| X.3 | RunTests | COMPLETED | 18 test và 20 ca LuaJIT chạy qua một lệnh. | G01 |
| X.4 | BuildClient và BackupDatabase | COMPLETED | APK thử và bản sao SQLite đã kiểm chứng thực tế. | G01 |
| X.5 | README chạy IDE/build/run/test, hoãn launcher và GM Tool | COMPLETED | README có lệnh IDE/build/run/test, cơ chế chọn host và backup. Launcher/GM tiếp tục hoãn. | G01 |
| XI.1 | Build Release đầy đủ | COMPLETED | 0 warning C#, 0 lỗi. | G01 |
| XI.2 | Chạy lại 18 test gốc | COMPLETED | 12 Unit, 1 Integration, 4 Regression, 1 Battle. | G01 |
| XI.3 | Chạy lại 20 ca LuaJIT | COMPLETED | Tái tạo và so khớp artifact rồi chạy BattleTests. | G01 |
| XI.4 | Integrity check và foreign key check | COMPLETED | Backup và fixture ghi từ MSI đều pass. | G01 |
| XI.5 | Dữ liệu trước và sau migration hoặc di chuyển | COMPLETED | Đối chiếu trực tiếp DB chính trước/sau V2 → V3, kiểm trên bản sao rollback V2 đã khởi động được. | G01 |
| XI.6 | Start server | COMPLETED | Host fixture đã start/stop bằng script. | G01 |
| XI.7 | Đăng nhập trực tiếp trên MSI | COMPLETED | Localhost và LAN đều đăng nhập được. | G01 |
| XI.8 | Vào sảnh rồi mở danh sách tướng | COMPLETED | Baseline refactor mở sảnh và roster từ C# qua localhost và LAN. | G01 |
| XI.9 | Lưu đội hình | COMPLETED | MSI ghi ô 1, kiểm SQL trực tiếp. | G01 |
| XI.10 | Restart server và client | COMPLETED | Ca baseline refactor localhost và LAN đều restart server và Dev. | G01 |
| XI.11 | Xác minh dữ liệu sau restart | COMPLETED | Giữ UID, slot, revision sau restart cả hai luồng. | G01 |
| XI.12 | Kiểm cấu hình localhost và LAN | COMPLETED | Hai report MSI pass. LAN dùng CA test đã cấu hình. | G01 |
| XI.13 | Sửa lỗi hoặc rollback khi hành vi đổi | COMPLETED | Sửa nhận dạng PID StopServer và chờ giao diện Dev. Script smoke đã bỏ việc tự mở lại app khác. Hai ca nghiệm thu baseline đạt. | G01 |

## XII–XIV · Gameplay, nghiệm thu cấu trúc và bàn giao

| ID | Yêu cầu con | Trạng thái | Bằng chứng hoặc phần còn lại | Goal |
|---|---|---|---|---|
| XII.1 | Character đầy đủ | PARTIAL | Hồ sơ và đội hình đồng bộ các mục mở theo cấp qua revision function_node. Đổi tên phí 0/100, cấp khung sự kiện loại 35, chọn, gỡ và đổi khung trùng qua recycle_item trên fixture. Đã kiểm đăng nhập, tạo và tải lại nhân vật trên MSI. Còn thiếu nguồn thưởng, VIP, Top King, avatar cá nhân, giới tính và từ cấm. | G03 |
| XII.2 | Economy và Inventory | PARTIAL | Tra nguồn 3 nhóm mảnh và đọc lượt theo chương, kiểm số bộ và ô trống trước khi ghép, mua ô VIP 0 và nhận mốc hoạt động 2 trong transaction. Dùng đơn, hàng loạt và chọn thưởng theo chỉ số đã đối chiếu, có kiểm sức chứa, ledger và replay trên fixture. Thiếu giá và danh sách thưởng gốc. Đã thử lô, ngày chờ, hạn dùng và giới hạn dùng đơn theo ngày. Đã thử hộp cố định cấp nhiều loại tài sản và hộp con có ngày chờ. Đã thử bán cả chồng nhận bạc và mở nhanh nhiều chồng rương cố định. Còn bán theo lô, rương ngẫu nhiên và định mức khi dùng nhiều. | G05 |
| XII.3 | Roster nhiều tướng | PARTIAL | Nhận tướng qua mốc tăng cấp, ghép, hộp chọn và hộp vượt chương trên fixture. Đã đối chiếu số tướng sau ghép và gửi lại qua JVM. Mở túi và đánh dấu ra trận theo template hoặc prototype trên fixture. 573 bộ model qua kiểm tĩnh cả chuyển động lồng tường minh. 131 bộ tạm chặn. Đã thử duyên đội chính, còn dữ liệu thật và kiểm animation trên MSI. | G06 |
| XII.4 | Formation nhiều vị trí | PARTIAL | 6 ô chính, đồng bộ ô sảnh từ hồ sơ, đặt, thay, đổi vị trí, rút từ cấp 30, chuyển đồ giữa tướng và trả đồ cũ về túi. JVM đã đưa tướng thưởng vào ô 2, mặc đồ và kiểm sau khi server khởi động lại. Vuốt ngang xem tướng ở sáu ô theo controller gốc. Bảng phải, popup duyên, nhóm điều kiện và hướng dẫn tìm tướng dùng controller gốc. Đã thử đề cử theo duyên, xem nhanh, ghi biên nhận đặt/đổi ô và hoàn tác trang bị. Bố trận lưu vị trí riêng, máy chủ đối chiếu hai lịch và thử thứ tự đánh sau khi đổi ô trên fixture. MSI xác nhận lịch 6 vị trí từ arrangement, lưu chủ tướng ô chiến đấu 6. Chưa đạt nhiều tướng, trận pháp, ô phụ, duyên đặc biệt và hiệu ứng. | G06 |
| XII.5 | Attribute Calculator | PARTIAL | 7 chỉ số theo cấp, tiến cấp, thiên phú tướng, đồ thường và thiên phú cường hóa và tinh luyện khi mặc. LuaJIT kiểm trọng số thô và mốc thưởng. Đã thử duyên đủ nhóm, duyên theo ngưỡng và trang bị thường trong đội chính. Thiếu hệ số thật, sao, bộ đồ, danh hiệu và nguồn nâng cao. | G07 |
| XII.6 | Equipment | PARTIAL | Mặc, tháo, thay, chuyển, báo phí và cường hóa và tinh luyện theo cấu hình riêng. Túi và đội hình dùng chung controller. Xem nguồn mảnh khi thiếu định mức. Đã thử cấp và mặc đồ từ hộp chương. Thiếu cấp nhận, giá, quy tắc tăng cấp gốc, thanh toán và EXP dư, duyên, hiệu ứng và loại đặc biệt. | G07 |
| XII.7 | Hero Progression | PARTIAL | Tăng cấp đơn và tự động theo định mức, có thứ tự phương án thay thế đã duyệt. Thử cộng EXP dư dưới trần với grantedExp tường minh và tính lại phí cấp kế tiếp. Tiến một bậc, tra nguồn và lượt theo chủ sở hữu. Còn phí thật, EXP vượt trần, quy tắc chọn vật phẩm gốc, tướng dư và hiệu ứng. | G07 |
| XII.8 | Recruitment | PARTIAL | Đọc lượt miễn phí, thời gian chờ và mốc hiển thị cho hai nhóm. HUD gọi GET qua Java và báo trạng thái chỉ đọc. Có phí hiển thị trên fixture. Chưa có bộ đếm và phí thật, pool, trọng số, quy tắc bảo đảm, trả thưởng và UI. | G10 |
| XII.9 | Battle Engine | PARTIAL | LuaJIT đối chiếu 20 ca công thức, 68 chuyển trạng thái sao, 70 tình huống cuối đợt, 16 ca khởi tạo kỹ năng, 1.024 tổ hợp chọn kỹ năng tướng, 11 sự kiện kích hoạt liên tiếp, 98 ca chọn mục tiêu, 56 lượt PvE và 72 ca nộ. Đã nối sát thương đòn trực tiếp và hút máu trong đợt PvE tổng hợp. Chưa có tổ hợp buff, thế thân và replay đầy đủ. Xem VII.4. | G04 |
| XII.10 | Campaign và Dungeon | PARTIAL | Đối chiếu 7 ca đọc HTTP với Lua. Đã thử kết quả thắng nội bộ, kiểm đội hình, trừ lượt và thể lực, mở mốc 62 và dùng hộp. Đã kiểm EXP chủ tướng, đội quái đầu, chuẩn bị hai tướng từ DB và lưu replay một đợt trong giao dịch thắng trên fixture. Đã kiểm điều kiện hai luồng càn quét và lịch lượt ngày cho nhân vật mới có catalog. Thiếu định mức thật, nguồn trận, thua, EXP tinh anh, rơi đồ, giao dịch càn quét, reset, rương sao và phụ bản ngày. | G09 |
| XII.11 | Mọi hệ thống khác theo FEATURE_MATRIX | PARTIAL | Đã nối menu hoạt động và nhận quà hoạt động 2 trên fixture. Theo dõi các phần còn lại theo FEATURE_MATRIX. | G14 |
| XII.12 | Code mới trong cấu trúc mới, config hợp lệ và không đoán luật | PARTIAL | Đổi tên, đội hình và preview phát triển trong cấu trúc đã nghiệm thu. Nguồn phí, gate và luồng đổi chỗ theo Lua/reader có bằng chứng. | G08 |
| XII.13 | Tích hợp client/server/database từng tính năng | PARTIAL | Luồng baseline có MSI. Phần gameplay mới test HTTP/SQLite ở Windows, UI preview thử LuaJIT mô phỏng và APK. Xem checkpoint QA54 và G01 cho phạm vi MSI đã mở lại. | G15 |
| XIII.1 | Solution/src/tests/namespace/phân module | COMPLETED | Có solution chính thức và 11 project thực. | G01 |
| XIII.2 | Tách source/output/DB/log/fixture, không vòng tròn | COMPLETED | Cây src/tests thực, output, fixture, DB và log tách. Source cũ nằm ngoài cây phát triển. | G01 |
| XIII.3 | Một implementation cho mỗi trách nhiệm và một nguồn state | COMPLETED | Lớp cũ được tách hoặc di chuyển. Local Dev lấy state hiện hành từ SQLite và prototype cũ có route riêng. | G01 |
| XIII.4 | DB cũ được bảo toàn | COMPLETED | Backup được xác minh và DB nguyên bản vẫn có mặt. | G01 |
| XIII.5 | Build, regression và MSI | COMPLETED | Nghiệm thu refactor baseline. Release, 18 test cũ, 20 ca LuaJIT và MSI cả hai đường đều pass. Gameplay mới có trạng thái riêng ở XII. | G01 |
| XIII.6 | Cây thư mục source thực tế | COMPLETED | Docs/SOURCE_STRUCTURE.md mô tả cây đã kiểm chứng. | G01 |
| XIV.1 | Trực tiếp refactor, sửa reference, build/test, giữ source hiện có | COMPLETED | Code được tách từ Git checkpoint kèm kiểm tra. | G01 |
| XIV.2 | Không dựng client mới, không lặp audit và giữ phạm vi quyền | COMPLETED | APK thử dùng chính resource, source và package Dev 03. | G01 |
| XIV.3 | Bàn giao cây, module, thành phần refactor, build/test, solution, DB, lệnh chạy và việc kế tiếp | COMPLETED | Reports/PHASE4_MILESTONE_02.md và README có đủ đường dẫn và bằng chứng bàn giao. | G01 |
| XIV.4 | Git và repository GitHub được chỉ định | COMPLETED | Source snapshot 3889dcd được push fast-forward lên origin/main. Local main theo dõi origin/main, checkpoint b3ee1ff giữ tại archive/phase4-local-v2. Bản publish loại DB, APK, backup và khóa. | G01 |

## Trạng thái triển khai sau refactor

| ID | Yêu cầu con | Trạng thái | Bằng chứng hoặc phần còn lại | Goal |
|---|---|---|---|---|
| XII.14 | Đổi tên mới trên MSI | PARTIAL | Đã ký và cài Dev. Chưa kiểm thao tác đổi tên trên tài khoản thử riêng không ảnh hưởng tên nhân vật do người dùng chọn. | G03 |
| XII.15 | Kiểm thử nguyên luồng đội hình nhiều tướng | PARTIAL | MSI một chủ tướng qua ô chính 1 và ô chiến đấu 6. Cần nguồn hợp lệ để chiêu mộ hoặc nhận thêm tướng. Không tự cấp. | G06 |
| XIV.5 | Đưa DB v3 và build mới lên host đang dùng | COMPLETED | Host cũ đã dừng, host mới từ solution chính chạy một mình trên 5104. DB chính lên V3, có backup cuối và đã boot thử rollback V2 trên bản sao. | G15 |

## Nhật ký phiên · 16/12/2026

- Checkpoint Git và backup tạo trước khi sửa. Refactor nghiệm thu trên localhost và LAN qua cả restart server và client. APK baseline Dev 03 giữ nguyên 494 mục payload.
- Đổi tên phí 0/100 và API đặt tướng vào ô trống được phát triển trong module mới. 21 test và 20 ca LuaJIT đạt. Migration v3 đã kiểm trên bản sao DB thật.
- Sau yêu cầu dừng MSI, chỉ làm trên Windows, SQLite và HTTP fixture. Chưa cài APK gameplay mới và chưa đổi host đang chạy.
- Đã nối origin và fetch. Thay đổi mốc 2 ở local.
- Việc kế tiếp là kiểm UI đổi tên khi MSI được dùng lại và nối dữ liệu sở hữu tướng thật. Các hệ thống thiếu source/config tiếp tục nằm trong ma trận và giữ UI hiện có.

## Nhật ký tiếp tục · 16/12/2026

- Cutover host C# ở cổng 5104. Database thật lên V3 và giữ nguyên dữ liệu. Đã kiểm tra phục hồi V2 trên bản sao.
- Đóng gói kho layout preview riêng và đối chiếu byte qua CRC. Dùng báo cáo phụ thuộc để tách ba trục trạng thái. Mục IX.5 vẫn PARTIAL.
- Đã triển khai đổi chỗ hai tướng phụ trong backend và kiểm thử HTTP/SQLite. Việc tiếp theo là nối nguồn cấp tướng thật, giao diện chọn tướng và hoàn thiện logic tháo trang bị.
- Không thao tác MSI trong phiên. Bản gameplay và preview mới chỉ build và test ngoài MSI.
- GitHub main đã nhận snapshot source được rà. Lịch sử Git cũ vẫn nằm trong nhánh archive cục bộ và tiếp tục truy cập được.

## Checkpoint IX.5 và XII.1–4 · 16/12/2026

- 113 yêu cầu gồm 68 COMPLETED, 16 PARTIAL, 15 BLOCKED, 14 NOT_STARTED. [Ma trận ở root](FEATURE_MATRIX.csv) theo dõi 3.538 mã khác nhau, gồm cả module, panel, nút, điều kiện và thao tác. Báo cáo có dẫn chứng nằm trong `Reports/FEATURE_MATRIX.csv` trên máy phát triển.
- Server `b14d2d6`, client `a368a23`. Release .NET 10 đạt 23/23 test, đối chiếu 20 ca LuaJIT. DLL host dưới `Build/GameplayV4/Server` có SHA-256 bắt đầu `832e118d2003`. Revision đổi tên `33294f13b33f`, đội hình `870aa377875a`, phân nhóm túi `a63c8e393689`.
- Chạy host thử 5107 trên bản sao V3, health 200. Sau migration V4, 13 bảng cũ và 10 dòng giữ nguyên. Kiểm integrity, FK, rollback SQL và phục hồi V3 trên bản sao đạt. Fixture HTTP riêng có khung, vật phẩm và tướng tổng hợp. Đã dừng host thử. Host 5104 và DB thật vẫn V3.
- `Build/GameplayV4/Gameplay-V4-roster-unsigned.apk` có SHA-256 bắt đầu `d3f820a3b2bc`. Đã kiểm CRC 2.783 mục, chữ ký PNG 925 chân dung và 1.304 icon vật phẩm. LuaJIT chạy callback với widget mô phỏng. Chưa ký do thiếu biến môi trường ký. Chưa thao tác MSI.
- Tiếp theo đối chiếu nguồn cấp khung, tướng và quy tắc tiêu hao từ config được phép. Kiểm reader túi, nền FE và đường đi HUD trên MSI khi có quyền. Chỉ chuyển host thật sau backup, kiểm bản ký và phương án rollback đồng bộ.

## Checkpoint IX.5 và XII.1–7 · 16/12/2026

- 113 yêu cầu gồm 68 COMPLETED, 20 PARTIAL, 14 BLOCKED và 11 NOT_STARTED. Giữ 3.538 ID trong [ma trận](FEATURE_MATRIX.csv). Các thay đổi mới ở mức PARTIAL.
- Server `3d258cd` và `4c0aac0`, host SHA-256 `9d37a16e7ab3`, cấu hình DLL `112e74236d45`. SQLite V4, asset_schema 1, revision liên kết mảnh `61751f6d6fff`, rút tướng `5b26a9dd6cd8`. Đối chiếu trên bản sao V3 giữ nguyên 13 bảng dữ liệu và 10 dòng, phục hồi V3 khớp 14 bảng kể cả version. Integrity và FK đạt.
- Release đạt 31/31 trong `Build/Tests/20261215-224738880` và 20 ca LuaJIT battle. HTTP 5107 với công thức, giới hạn và chỉ số tổng hợp kiểm 3 loại ghép, 2 tướng, mặc, tháo, tự trả đồ và 7 biên nhận. Đã thử khởi động lại, giữ kết quả và revision. Đã dừng host thử.
- Client `db2bd78` và `06d6494`, `Build/OwnedV4/Gameplay-V4-assets-unsigned.apk`, SHA-256 `4d7e498689ac`. Đã kiểm CRC 3.000 mục, 54 layout khớp byte, 30 module, 28 layout qua widget mô phỏng. Chưa kiểm Cocos. Host 5104 và DB thật vẫn V3. Chưa ký, cài hoặc thao tác MSI.
- Tiếp theo kiểm bản chiếu số từ reader Dev khi được phép. Chỉ mục 160 mảnh tướng, 52 mảnh trang bị và 50 vật phẩm loại 12 chưa xác minh định mức. Cần nguồn cấp và dung lượng túi thật, quy tắc tiêu hao EXP và hiệu ứng. Chỉ triển khai sau ký APK, backup mới, kiểm phục hồi và quyền sử dụng MSI.

## Checkpoint IX.5 và XII.2–7 · 16/12/2026 · Túi và đội hình

- `1040d5b`, `f9943a0`, `e634209`, `da12205`. SQLite V4, asset_schema 1, migration 007. Build/BagsV4 có host SHA-256 `d9f4af6dbc3d`, Configuration `7fc6dd5790aa`, Persistence `fb96a77a5c07`, Protocol `0adb8134e85f`. Revision mảnh nền `61751f6d6fff`. Không kích hoạt giá hoặc định mức thử trên DB thật.
- Release 34/34 trong `Build/Tests/20261215-230431936`. Bản sao V3 giữ nguyên 13 bảng dữ liệu và 10 dòng khi nâng V4, phục hồi khớp 14 bảng kể cả version. Integrity và FK đạt. HTTP 5107 thử thiếu vàng, túi đầy, mua lặp, ghép, đặt ô 2 và cập nhật dấu ra trận. Khởi động lại với riêng 52 công thức trang bị tổng hợp vẫn giữ công thức tướng và vật phẩm trước đó.
- `Build/BagsV4/Gameplay-V4-bags-unsigned.apk` SHA-256 `25d856f51b97`. CRC 3.007 mục, 38/55 layout khớp phụ thuộc tĩnh. Thử widget và gọi hiệu ứng bằng LuaJIT. Cocos chưa kiểm. Đã dừng host thử, giữ nguyên V3 cổng 5104.
- Giữ PARTIAL. Tiếp theo kiểm số liệu túi và định mức qua reader Dev được phép. Phần thưởng dùng trực tiếp do server trả về, chưa có căn cứ suy ngược từ DirectItem. Chưa ghi cấp tướng. Chỉ triển khai sau ký APK, backup mới, kiểm rollback và quyền MSI.

## Checkpoint IX.5, VI.3c và XII · 16/12/2026 · Hoạt động 2

- 113 mục gồm 68 COMPLETED, 23 PARTIAL, 14 BLOCKED và 8 NOT_STARTED. Server 80bbd54, client 064f195. Build/GrowthV4 có host SHA-256 2fec1fd885a6, Configuration 51263677e12e, mảnh 61751f6d6fff và node 8f6463dda027. SQLite V4, asset_schema 1, migration 007.
- Release 35/35 tại Build/Tests/20261215-232209013. Bản sao V3 giữ nguyên 13 bảng dữ liệu, 10 dòng. Phục hồi khớp 14 bảng, FK và integrity đạt. HTTP 5107 thử quà tổng hợp, mua ô, ghép, ra trận, mặc đồ. Cấp nhân vật 7 được đặt riêng trong DB thử. Sau restart còn 2 biên nhận, 3 tướng, trang bị và revision 7. Đã dừng host thử.
- Build/GrowthV4/Gameplay-V4-growth-hud-unsigned.apk SHA-256 36b0562bee88, CRC 3.103 mục. Menu và callback thử riêng bằng LuaJIT. Chưa có số liệu quà thật. Giữ V3 cổng 5104. Chờ ký, backup mới, kiểm rollback và quyền MSI.
- Tiếp theo kiểm chi phí, thứ tự tiêu hao và EXP dư trước khi cho phép ghi cấp. Không dùng quà thử làm config gốc.

## Checkpoint IX.5 và XII.4–7 · 16/12/2026 · Đổi trang bị và nguyên liệu EXP

- 52c3ec3 và 4ab08f8. Giữ V4, asset_schema 1, migration 007. Build/MaterialsV4 có host 97ca0d1a7353, Modules a467c4897296, Persistence d7e98e9cc6a5, Protocol fb89e9c757c3, Configuration aad79634afe5. Revision thử riêng cho trang bị 294bdb447ca4, EXP 85865fc0102a và quà 7867e9c00853.
- Release 36/36 tại Build/Tests/20261215-233501387. Qua HTTP 5107 và SQLite tổng hợp, mô phỏng cấp nhân vật 7. Sau restart có 4 biên nhận trang bị, 2 quà, 3 tướng, revision 11. Một món về túi, một món trên tướng chính. Hai DB đạt FK và integrity. Hai route trả 401 khi không có phiên.
- Build/MaterialsV4/Gameplay-V4-materials-hud-unsigned.apk SHA-256 b57b4f1b56cd. 3.111 mục đạt CRC. Test LuaJIT dùng widget mô phỏng cho đổi, lọc, thiếu chỗ, số lượng và dấu cộng EXP. Giữ PARTIAL. Host thử đã dừng. V3 cổng 5104 vẫn chạy.
- Tiếp theo xác minh nguồn số liệu đã duyệt, công thức phí, vật phẩm tiêu hao và EXP còn dư. Không suy ra thứ tự tiêu hao từ thứ tự hiển thị. Trước triển khai cần ký, backup mới, kiểm rollback và quyền MSI.

## Checkpoint IX.5 và XII.7 · 16/12/2026 · Tiến cấp tướng

- Server 5300f3e, client 6a74304. Build/EvolutionV4, SQLite V4, migration 008. SHA-256 rút gọn của host 27b7c18e15cd, Modules ea00f429d571, Persistence 748eaa7b2f8b, Protocol 109d3f7a7ddc và Configuration 0ebe02b64f09. Revision tiến cấp 83f1faaab87a chỉ dùng cho thử nghiệm.
- Release 37/37 tại Build/Tests/20261216-061918134. HTTP 5107 thử 4 yêu cầu trùng, một lần trừ bạc, vật phẩm và tướng. Sau restart còn đúng bậc, ô đội hình, số dư và lịch sử. Hai bản sao V3 và V4 giữ nguyên lần lượt 13 bảng dữ liệu với 10 dòng và 22 bảng với 39 dòng. Kiểm phục hồi, FK và integrity đạt.
- Gameplay-V4-evolution-unsigned.apk 73c823daf376, 3.121 mục đạt CRC. Tab tiến cấp dùng HeroProgressUIAdapter. Chỉ mục hero_progress có 5.115 ID, chưa có dữ liệu chi phí đã duyệt. Giữ PARTIAL. Chưa ký, chưa mở MSI, chưa triển khai. Host thử đã dừng, 5104 không nhận kết nối khi kiểm tra.
- Tiếp theo kiểm điều kiện nguyên liệu và hệ số thuộc tính ở bước tiến cấp. Không tự chọn tướng dư hoặc quy đổi EXP. Trước triển khai cần ký APK, backup mới, kiểm rollback và quyền MSI.

## Checkpoint IX.5 và XII.3–7 · 16/12/2026 · Thuộc tính tướng và trang bị

- Server bdf7ed4, client 230ac5b. Build/AttributesV4, SQLite V4 giữ migration 008. SHA-256 rút gọn của Host 8e57ec5acd75, Modules 244766f7f4d6, Persistence ea7fc99cfe5c, Protocol 33b0082994b9, Configuration c8e0d0c2fd97. Hai revision thuộc tính 65d64d8ca1e2 và a9f67e839ec9 chỉ dùng thử.
- Release 38/38 tại Build/Tests/20261216-064144459. Trên fixture HTTP 5107, mặc và tháo đồ cấp 3 đổi chỉ số 122 → 139 → 122. API đội hình và danh sách trùng nhau. Tiến cấp có 4 yêu cầu trùng, ghi một lần. Xem trước 126,25 và sau lưu 133 do thiên phú và hệ số. Kiểm restart, FK và integrity đạt.
- Gameplay-V4-attributes-gear-unsigned.apk b95dcd726d0f, 3.131 mục đạt CRC. Dùng lại HeroAttrUIAdapter, AttrItemAttr, AffixReader và ArmSelectItem. Thiếu kiểm Cocos với GUI/image.png của editor. Chưa triển khai, chưa thao tác MSI. Host thử đã dừng. Khi kiểm tra không thấy cổng 5104 lắng nghe.
- Tiếp theo đối chiếu cấp ban đầu của trang bị được cấp hoặc ghép, nguồn cấp thật và chi phí EXP. Giữ riêng dữ liệu mẫu. Trước triển khai cần ký APK, backup mới, kiểm rollback và quyền MSI.

## Checkpoint IX.5 và XII.2–7 · 16/12/2026 · Tăng cấp và nguồn trang bị

- Server 06279ee và 6f6ff19, client 14065db. Build/LevelsV4, SQLite V4 với migration 009. SHA-256 rút gọn của Host fb560ee77896, Modules 8d3ffa26c471, Persistence a8c1c8660a2a, Protocol 911cdbcf42d8, Configuration 25e866a55c49. APK Gameplay-V4-levels-catalog-unsigned.apk 2eb6c9dee2eb. Revision thử EXP cab127194771, ghép 060f63dfa8b1 và quà fc5338b25f92.
- Release 40/40 tại Build/Tests/20261216-070533951. Hai tài khoản thử đi từ cấp 1 đến 3 qua hai nút riêng. Ba giao dịch trừ đúng 20 và 8 vật phẩm sau khi gửi trùng và restart. Một mẫu trang bị thử nhận ở cấp 3 và ghép ở cấp 0. Cấp người chơi gửi lên bị bỏ qua. Kiểm lại ledger, FK, integrity và phục hồi trên bản sao V3 (13 bảng, 10 dòng) và V4 (22 bảng, 39 dòng).
- LuaJIT kiểm 36 layout với widget mô phỏng, 49 module và 63 layout khớp byte. 3.131 mục đạt CRC. Reader EXP không còn phụ thuộc mảnh tướng. Chưa có định mức gốc hoặc kiểm Cocos. Không triển khai, chưa ký APK, không thao tác MSI. Đã dừng host thử 5107. Không thấy cổng 5104 lắng nghe.
- Tiếp theo đối chiếu en_id, en_lv_N, item_enhance_lv_factor, node mở khóa và các nhánh ArmStrengthUIAdapter. ArmProxy trả upLevel từ server. Chưa suy ra xác suất tăng nhiều cấp hoặc tự gán cấp ban đầu. Giữ điều kiện backup mới, rollback, ký và quyền MSI trước triển khai.

## Checkpoint IX.5 và XII.2–6 · 16/12/2026 · Cường hóa thường

- Server 466072d, client 6a7d85b, thiên phú 5893113. Build/ReinforcementV4, SQLite V4 với 010. SHA-256 rút gọn của Host 4f3c480d2671, Modules 9d49e7b956c0, Persistence ae41908d9e9d, Protocol 3ac2990cccd5 và Configuration 9310df35e51c. Gameplay-V4-reinforcement-gifts-unsigned.apk 6266a6309837. Revision thử reinforcement 0a9b6e78019a, attributes 2603f21babd2, equipment 294bdb447ca4 và function_node 8f6463dda027.
- Release 41/41 tại Build/Tests/20261216-072953595. HTTP với fixture riêng từ nhận quà đến ghép, xếp tướng, mặc, cường hóa và tháo. Bốn yêu cầu trùng cho một lần trừ 8 bạc. Một lần tăng hai cấp trừ 2 bạc. Từ chối giả mạo cấp đích, sai chủ, thiếu bạc và cấu hình cũ. Roster và Formation đồng nhất 20 → 27 → 15. Kiểm sau restart, FK, integrity và phục hồi bản sao V3 (13 bảng, 10 dòng), V4 (23 bảng, 47 dòng).
- LuaJIT chạy hàm gốc tính giới hạn, phí và thưởng. APK có 3.148 mục qua CRC. 41 layout kiểm widget, 49/69 khớp phụ thuộc tĩnh. Chưa kiểm Cocos hoặc hiệu ứng. Không dùng MSI, chưa ký hay triển khai. Host thử 5107 đã dừng.
- Tiếp theo đối chiếu điều kiện node 22, if_progress và nguồn nguyên liệu tinh luyện với ArmProxy. Không suy ra upLevel từ tên nút. Cần bản chiếu số đã xác minh, ký APK, backup mới, kiểm rollback và quyền MSI trước triển khai.

## Checkpoint IX.5 và XII.2–6 · 16/12/2026 · Tinh luyện

- Server 930a7f6, client bd0a1b7, V4 migration 011. Build/RefinementV4. SHA-256 rút gọn Host 58ae59a0cb0c, Modules 9015a8b9c987, Persistence b20c9527699d, Protocol c1b52e2e644c, Configuration e2a21038c64f. APK Gameplay-V4-refinement-hold-unsigned.apk 7b77aef436df. Revision thử refinement dc85acb8e1ad, growth bdbc66fcbf58, attributes 2603f21babd2, function_node 8f6463dda027.
- Release 42/42 tại Build/Tests/20261216-075321415. Fixture riêng cấp 35. JVM LocalServer → HTTP → SQLite, đăng nhập lại và replay. Chỉ số Roster và Formation khớp 27 → 37 → 67 → 70 → 15. Sau restart có 4 biên nhận, tinh luyện 12 với 120 EXP, cường hóa 5. FK, integrity và phục hồi V3 (13 bảng, 10 dòng), V4 (24 bảng, 51 dòng) trên bản sao đạt.
- APK 3.155 mục CRC. LuaJIT thử nút 1/10, nhấn giữ và hủy trên widget mô phỏng. Chưa kiểm Cocos. Không thao tác MSI, chưa ký hay triển khai. Còn thiếu giá thật, luật EXP dư và VIP dương. Tiếp theo kiểm nguồn cấp avatar, khung và dùng vật phẩm.

## Checkpoint IX.5 và XII.1–2 · 16/12/2026 · Khung sự kiện và dùng vật phẩm

- ad6815f khung, 3d9996b server, 9d046f1 client. Build/DirectUseV4. SHA-256 rút gọn Host de77c76a7dbb, Modules 39d38daa506c, Persistence 0a564205c167, Protocol fa441e164bfd, Configuration b424390fe0bc, Gameplay-V4-direct-use-unsigned.apk 1ed725e6e54e. V4 đến 011, thêm bảng config direct_use_rules. Revision thử direct_use a558773d66b0, growth 3142bd7545c6, refinement dc85acb8e1ad, function_node 8f6463dda027.
- Release 44/44 tại Build/Tests/20261216-081413588. HTTP hai tài khoản, chống nhận trùng, giữ khung đeo, chặn giao dịch thiếu quy đổi. Sau restart trừ 4 món qua 2 biên nhận, 4 dòng cộng thưởng và 17 vàng. Integrity và FK đạt trên DB thử. JVM LocalServer thử đăng nhập, nhận khung, dùng 3+1, replay, đội hình, mặc, cường hóa, tinh luyện và đăng nhập lại. Mọi phần thưởng và điều kiện cấp thử là dữ liệu tổng hợp.
- 3.159 mục CRC, 51/71 layout khớp tĩnh. LuaJIT đối chiếu UserData.addActHeadFrameId và HeadFrameProxy.getIsCanUseFrame, kiểm callback BaseItemBatchUsePanel. Chưa kiểm Cocos, nhập số bằng bàn phím hay hiệu ứng trên MSI. Đã dừng 5107. Không thấy 5104 lắng nghe lúc kiểm, không tự bật hoặc triển khai.
- Tiếp theo đối chiếu BagItemChoosePanel, choose và select_max_num, nguồn thưởng cho từng lựa chọn và điều kiện dùng. Giữ khóa khi thiếu dữ liệu. Còn chờ ký APK, backup mới, thử rollback cùng bộ build và quyền MSI.

## Checkpoint IX.5 và XII.2–4 · 16/12/2026 · Hộp chọn thưởng

- Server f962645, client f9c1cff. Build/ChoiceV4. SHA-256 rút gọn Host 9b2649113730, Modules fefc15dbcfef, Persistence f5fc7d7e8f4d, Protocol 5cd9035dd9cd, Configuration 8fac6056a4eb. Gameplay-V4-choice-audio-unsigned.apk c9e90e3f0a5d. Dùng lại V4 đến 011 và direct_use_rules. Revision thử direct_use 93346e865c1b, growth 55795736e68e, refinement dc85acb8e1ad, function_node 8f6463dda027.
- Release 45/45 tại Build/Tests/20261216-083145726. HTTP hai tài khoản và JVM LocalServer thử hộp chọn trên fixture. Sau restart DB thử giữ 4 giao dịch trừ 6 hộp, 2 trang bị cấp 3, 16 vàng và tướng 501 ở ô 2. FK và integrity đạt cho cả DB người chơi và config. Host thử 5107 đã dừng.
- 3.345 mục CRC. 53/73 layout khớp tĩnh. LuaJIT thử sự kiện chọn, bỏ chọn, nhập số, lỗi túi đầy và chặn khi lệch thứ tự. 182 âm UI khớp byte. Chưa kiểm hiển thị, bàn phím và âm thanh thật trên Cocos. Không thao tác MSI, chưa ký hoặc triển khai.
- Tiếp theo đối chiếu nguồn cấp vật phẩm có daily_limit, thời điểm đặt lại và expire_time. Giữ chặn khi thiếu dữ liệu. Bản chiếu choiceCandidates chỉ dùng đối chiếu. Chưa có danh sách thưởng gốc hoặc quyền MSI, cần ký, backup mới và thử rollback trước triển khai.

## Checkpoint IX.5 và XII.2–7 · 16/12/2026 · Vật phẩm có thời hạn

- Server cfb92c6, client 7de5fb3. Build/TimedItemsV4, V4 đến 012. SHA-256 rút gọn Host a0c8b6804748, Modules df32cfd12857, Persistence a7a7c94b7fa8, Protocol 4ca4d765fd2a, Configuration c7d663b991ed. Gameplay-V4-timing-route-unsigned.apk 258d94507747. Revision thử direct_use f8e4549a04e0, growth fec175618038, function_node 8f6463dda027.
- Release 47/47 tại Build/Tests/20261216-085619310. HTTP hai chủ sở hữu, restart giữ 4 lô và 2 lượt. JVM thử trao thưởng, dùng theo lô, nhận tướng, xếp đội, cường hóa và tinh luyện trên fixture. Migration và phục hồi bản sao V4 011 giữ 27 bảng cũ, 77 dòng, FK và integrity đạt.
- 3.348 mục CRC. LuaJIT kiểm BagItemCell.selected, đếm ngược, đổi ngày và 9 trường hợp loại tướng nguyên liệu. Cập nhật bằng chứng 5 dòng ma trận nội bộ. Bản công khai giữ nguyên trạng thái 3.538 dòng. Chưa ký, chưa chạy MSI, chưa triển khai.
- Tiếp theo đối chiếu link, strongh_link và hero_legend_link trong BagGuidePanel để nối nguồn nguyên liệu thật với HeroProgressUIAdapter. Cần dữ liệu hợp lệ về quà, chi phí, thứ tự chọn tướng dư và EXP dư. Chờ quyền MSI, ký và backup mới trước khi triển khai.

## Checkpoint IX.5 và XII.2–7 · 16/12/2026 · Nguồn nguyên liệu

- Server 2fec2eb, client a734bb8. Build/GuideV4, V4 đến 012. SHA-256 rút gọn Host 2a8afe6f0dd8, Modules a497797ddbac, Persistence 6fd6c6b51c9e, Protocol 92178b1b9261, Configuration 38bbc545ecc7. Gameplay-V4-guide-stock-unsigned.apk 41307d0f6324. Revision thử function_node 8f6463dda027, growth fec175618038, evolution 83f1faaab87a, hero_exp cab127194771.
- Release 48/48 tại Build/Tests/20261216-091628299. JVM → HTTP → SQLite trên fixture. Không có định mức vẫn đọc được 2 tướng, 1 đủ điều kiện, 3 vật phẩm theo lô, 0 đủ điều kiện. Không ghi giao dịch. Có định mức trừ 1 tướng và 3 vật phẩm, gửi lại và restart giữ đúng số dư. FK và integrity đạt.
- 3.479 mục CRC, 55/75 layout khớp tĩnh. LuaJIT kiểm callback từ ô nguyên liệu và đường sang túi. Chưa kiểm native, chưa ký, chưa triển khai. Còn điều kiện ải, lượt đánh, giá và nguồn cấp thật. Cần quyền MSI, backup mới và rollback trước khi triển khai.

## Checkpoint IX.5 và XII.2–7 · 16/12/2026 · Ghép mảnh và sức chứa

- Server 0f746f5, client 2d3397b. Build/FragmentsV4, V4 đến 012. SHA-256 rút gọn Host a4efff16f63d, Modules aa9b6c15e763, Persistence e3d502f05cc2, Protocol c9c8a5d2d5bc, Configuration 3e6e4d5f1253. Gameplay-V4-fragment-sources-unsigned.apk f1c96061ecab. Revision thử fragments 060f63dfa8b1, bags 1731bf34385f, growth fec175618038, function_node 8f6463dda027.
- Release 4/4 trọng tâm và 49/49 toàn bộ tại Build/Tests/20261216-093614219. JVM → HTTP → SQLite với fixture tổng hợp. Ghép 6 còn 1 mảnh, 3 lên 4 tướng, 1 ô trống còn 0. Retry cùng biên nhận không trừ thêm. Đổi số lượng trên revision cũ bị từ chối. FK và integrity đạt trên DB thử và catalog.
- 3.480 mục CRC. 73 module gốc, 75 layout, 47 kiểm tra widget mô phỏng. Ba túi dùng chung BagGuidePanel. Tách chương thường và tinh anh theo CopyChapterReader. Kiểm 205 ID thường, 170 tinh anh và 4.549 ID strongh ở chỉ mục, chưa xác nhận liên kết trên native. Ma trận vẫn PARTIAL.
- Tiếp theo đối chiếu định mức từ reader 1.4.4199 trong bản Dev khi được phép và kiểm kê trạng thái mở chương, ải và lượt của từng nhân vật. Chưa có dữ liệu chơi ải hợp lệ. Chưa ký, chưa thao tác MSI hoặc triển khai. Cần backup mới và thử rollback trước khi đổi host.

## Checkpoint IX.5 và XII.2, XII.7, XII.10 · 16/12/2026 · Phụ bản

- Server b8eac57, client 8bae684. Migration 013 trên bản sao V4 thử giữ nguyên 55 dòng trong 29 bảng, thêm 3 bảng rỗng, FK và integrity đạt. Bản trước migration giữ riêng. Chưa cập nhật DB vận hành.
- Release 0 lỗi và 0 cảnh báo. 50/50 test tại Build/Tests/20261216-102354946. Kiểm JVM → HTTP → SQLite. 7 ca HTTP dùng cấu hình tổng hợp khớp CopyData, CopyInfoDataController và CopySelectPanel qua LuaJIT. Đã sửa trường hợp chỉ có chương 1000. GET không phát thưởng.
- Build/CampaignV4/Gameplay-V4-chapters-r4-unsigned.apk có 3.849 mục CRC. SHA-256 bắt đầu bằng 8891b67b74fcd15b, GameServer.Host.dll 841e6a97e9941989, GameServer.Modules.dll 3b2aebe1167da996, revision campaign thử e8a6c09cacb73f32. 3.538 dòng ma trận giữ thứ tự.
- Tiếp theo xác minh nguồn hộp thưởng và điều kiện dùng qua reader. Chưa có config thật, lượt và chiến báo hợp lệ. Chưa ký, chưa thao tác MSI hay triển khai. Cần quyền MSI, backup mới, thử rollback và đối chiếu revision trước khi đổi host.

### XII.2–3 · Nguồn hộp và tướng

- APK mới nhất trong Build/CampaignV4 là Gameplay-V4-sources-unsigned.apk, SHA-256 9e591f5b285398c5f9c25a40c8197b9e1a864d59ea3b46437aa74c086907fb40. Chỉ thay feature_catalog_export.lua so với r4. Giữ server b8eac57 và schema 013 thử. 3.849 mục CRC, 84 module, 78 layout và 51 nhóm widget mô phỏng đạt.
- Bộ đọc lần theo hộp từ quà tăng cấp, mốc phụ bản, ghép mảnh và lựa chọn lồng nhau. Fixture kiểm hộp lặp, thiếu dòng, sai điều kiện, tách nguồn và prototype tướng. Không ghi quyền sở hữu. Còn đối chiếu catalog thực qua reader được phép, xác minh phần thưởng cố định và quy tắc ngẫu nhiên trước khi nối nhận và dùng.

## XII.2–4, XII.6 và XII.10 · 16/12/2026 · Nhận và dùng hộp chương

- Server a549c26 và client 2ea160e. Giữ V4-013. Build/ClaimsV4/Gameplay-V4-claim-unsigned.apk SHA-256 a920e882a521ff23212dd480c9792239ff4f7f0609b81a0238697857a699b5d1. Tiền tố SHA-256 của Host ed178c013cb55525 và Modules 86573512604a50be. Revision thử campaign d67abf45c784 và direct_use 22b623cc6869.
- Release 0 lỗi và cảnh báo. 51/51 test tại Build/Tests/20261216-104336799. LuaJIT kiểm thứ tự nhận và dùng một hộp, chặn gửi lặp, xử lý túi đầy. Java → HTTP → SQLite trên fixture đã thử nhận lại, đặt tướng ô 2, mặc trang bị. 14 bảng giữ nguyên sau restart. Chưa có luồng đánh ải, dữ liệu vượt chương được nạp trực tiếp vào DB thử.
- 3.538 dòng ma trận giữ trạng thái. Cập nhật 5 dòng bằng chứng. Chưa kiểm UI native, chưa triển khai, chưa thay DB vận hành. Tiếp theo đối chiếu định mức thực từ reader, nguồn chiến báo, điều kiện sao và số lượt. Cần ký APK, backup, thử rollback và quyền MSI trước khi chuyển bản.

## V4-014 · 16/12/2026 · Kết quả thắng ải và EXP tướng

- 982c24f, f76586d và 4885ecb. Release 54/54 tại Build/Tests/20261216-110636329. Thử migration và phục hồi bằng host 013 trên hai bản sao riêng, khớp 32 bảng, 33 dòng. Chưa đổi DB vận hành.
- Fixture đặt sẵn cấp 7, hai chương đầu và lượt. Server nhận kết quả tổng hợp ải 100206. Java → HTTP → SQLite nhận hộp, đặt tướng ô 2, mặc đồ, tăng hai cấp với 22 + 14 EXP. Gửi lại không trừ thêm. Sau restart giữ 33 bảng, 44 dòng, FK và integrity đạt.
- Build/VictoryV4/Gameplay-V4-carry-unsigned.apk SHA-256 743f1d4c7f6b2a9dfd1a47f317e08e6f0c5c9e71df2334223b5b84107ca06f65. Tiền tố SHA-256 Host 75f74635b5b3c6a6, Modules a1e8aeb2e3346263, Persistence 0c56cd6e671c8cb5. Revision thử campaign d94cc726cbd0, direct_use 962291820e3a, hero_exp d7ccc09b3b73.
- Tiếp theo đối chiếu nguồn đầu vào và kết quả của doBattle, quy tắc cấp lượt, phí và phần thưởng qua reader được phép. Chưa ký APK, chạy MSI hay triển khai. Cần backup và thử rollback trên bản sao DB vận hành trước cutover.

## Kết thúc đợt chiến đấu · 16/12/2026

- Build/ConclusionV4 đạt 3 BattleTests và 3 regression Campaign. Bộ xét kết quả dùng vai trò đang hoạt động, loại quân sư khi xét thắng. Server chặn trận chưa kết thúc, thua, sai đội hình và điều kiện HP loại 4 vì Lua 1.4.4199 để mẫu số bằng 0. Chưa có mô phỏng nguyên trận. Tiếp tục phần định mức EXP nhân vật và nguồn snapshot.

## A1–A7 · Phạm vi bổ sung cho I–XIV

| Mục | Trạng thái | Điều kiện nghiệm thu | Goal |
|---|---|---|---|
| A1.1 | PARTIAL | Tách Client, Server, Resources, Config, Database, Runtime, Release, Tools, Scripts và Docs. Tách cache, build, log, backup, test. Đường dẫn linh hoạt, không di chuyển DB thật. | G01 |
| A1.2 | PARTIAL | Xem đúng Catalog, Repository, Service và partial class liên quan. Dùng lại trách nhiệm đã có, chỉ tách khi cần. | G01 |
| A2.1 | PARTIAL | Manifest cho icon item, chân dung, trang bị, nhân vật, quái, map, HUD, layout, animation, effect, font và audio. Tra cứu theo ID đã gắn, key, tên, nhóm và đường dẫn với content.py lookup. Đã nối ID nhóm/vị trí của 200 nút và 67 icon mở khóa. Chưa đủ liên kết template baseline. | G08 |
| A2.2 | PARTIAL | Kiểm thiếu, trùng, định dạng và sai đường dẫn. Giữ kích thước, tỷ lệ, chất lượng, atlas, frame, pivot và timeline. Đối chiếu 56.661 frame trong 573 bộ model. 131 bộ chờ xử lý. Đã ghi trạng thái texture cho 16 liên kết layout với atlas. | G08 |
| A2.3 | PARTIAL | LuaJIT đã thử scale, offset, anchor, crop và tỷ lệ. Đã nối túi, đội hình, danh sách tướng, trang bị và quà. Model tướng có modelDisplay cho sảnh, chi tiết và đội hình qua LuaJIT. Còn shop, chiến đấu, vòng đời texture và kiểm tra Cocos. | G08 |
| A3.1 | PARTIAL | Tách config vận hành, Game Config DB, Player DB. Dùng lại schema, tách template và instance. Phân biệt baseline, authored và fixture. | G08 |
| A3.2 | PARTIAL | Catalog item, tiền tệ, hero, tăng trưởng, equipment, resource và unlock. Giá bán và mở nhanh theo revision đã thử với dữ liệu tổng hợp. Thêm nội dung qua dữ liệu cho cơ chế đã hỗ trợ. | G08 |
| A3.3 | PARTIAL | Nhập thử battleSkills, battleDamage và battleBuffs cùng revision, kiểm buffer, buff_condition và target. campaignOpponents gắn với revision campaign, kiểm liên kết monster và skill. Chưa có bản ghi thật. Catalog effect, NPC, campaign, dungeon, recruitment, reward, drop, shop, mission, achievement, activity và VIP theo mức xác minh từng module trong XII. | G08 |
| A4.1 | PARTIAL | Import JSON, CSV, SQL giới hạn theo schema, export từng module. Kiểm ID, kiểu, liên kết và resource. Đồng bộ revision giữa server và APK. Kiểm hash đầu vào gameplay trước build và trước transaction nhập. | G08 |
| A4.2 | PARTIAL | Ví dụ item, tướng, trang bị tự tạo dùng resource thử hợp lệ, kiểm seed, migration, backup và rollback. | G08 |
| A5 | PARTIAL | Release sạch e8183f6 đã chạy V4-017, kiểm 60 checksum và phục hồi hồ sơ qua HTTP. Chưa ký APK hoặc thử native. Không dùng DB người chơi hiện tại hoặc file nghiên cứu tạm. | G15 |
| A6 | PARTIAL | Đã đối chiếu hồ sơ, ví, revision, integrity và FK sau khôi phục V4-017 và rollback V4-016 trên DB thử. Đã chặn sai nội dung catalog dù revision vẫn đúng. Còn kiểm native và migration thật. Không nghiệm thu chỉ bằng cấu trúc thư mục. | G15 |
| A7 | IN_PROGRESS | Duy trì AGENTS, TASKS, ma trận và commit theo nhóm. Quyền MSI theo MSI-01. Không triển khai thật, chạm bản gốc hoặc đẩy dữ liệu riêng. | G01 |

## A1–A7, IX.5 và XII · 16/12/2026 · Nội dung theo config

- 97b94f7 thêm một bảng định nghĩa vào Game Config DB. Giữ Player DB V4-014 và dùng lại kho, cấp thưởng, đội hình, tăng cấp, trang bị. Ba template thử lấy ảnh nguyên byte. Revision ba loại nội dung ba3b728cbe6e. Đã chặn sai revision, nhập trùng và thay đổi prototype. Server Release 0 lỗi, 0 cảnh báo, 55/55 tại Build/Tests/20261216-112211551. Kiểm thêm 4/4 test Python.
- Fixture Java → HTTP → SQLite nhận 3 item 19999, tướng 900001 vào ô 2, mặc 179999, lên cấp 3 rồi đọc lại sau restart. Giữ đủ 33 bảng và 47 dòng. Chỉ kiểm UI với LuaJIT. Chưa có phép thử Cocos, nguồn chi phí thật, renderer chiến đấu hay đủ danh mục A3.3.
- abdcad2 build sạch từ Git. Release/Local-abdcad29 chạy độc lập bằng .NET 10 trên 5108 trong bản sao thử. Không dùng DB hiện tại. 2/2 integration đạt. Phục hồi sang thư mục mới, khởi động lại và khớp 33 bảng người chơi cùng 20 bảng config. Gói bàn giao không có fixture hoặc Player DB. Chưa ký, chưa cài, chưa triển khai thật.
- Manifest tại Resources/Manifests/Local-abdcad29.local.json kiểm 3.716 tài nguyên, 3.282 PNG, 126 frame thuộc 8 PLIST và 3 luồng CCZ. 29 tệp cùng nội dung với tệp trước. Còn 65 tệp opaque gồm 3 atlas chưa kiểm liên kết. Chưa suy ra UI_READY. 3.538 ID ma trận giữ nguyên, ba dòng bằng chứng cục bộ được cập nhật.
- [Các việc cần phối hợp](PENDING_USER_ACTIONS.md) theo dõi APK-01, MSI-01, CONFIG-01 và HOST-01. Đối chiếu EXP chủ tướng ở checkpoint kế tiếp.

## IX.5, XII.1, XII.7 và XII.10 · 16/12/2026 · EXP chủ tướng

- PARTIAL. Đã đối chiếu 42 ca LuaJIT từ CopyProxy, HeroFormationData, HeroInfo và LevelUpExpReader. Thử trần cấp, nhiều cấp, ngưỡng, gửi trùng, sai revision và hoàn tác khi lưu biên nhận lỗi. Chỉ cấp cho chủ tướng trên kết quả thắng nội bộ với catalog đã kiểm. Dùng lại V4-014.
- Build/Tests/20261216-114452439 đạt 57/57. Fixture tách riêng tại Build/CampaignXP, Java qua HTTP 5107 đọc hồ sơ cấp 8, EXP 74 từ cấp 7, EXP 60. Kiểm mốc thưởng, đội hình ô 2, trang bị và EXP tướng phụ. Sau khởi động lại khớp 33 bảng, 46 dòng, integrity và FK đạt. Server thử đã dừng.
- Gameplay-hud-unsigned.apk có 3.860 mục CRC, 85 module và 78 layout khớp byte. Đã thử cập nhật cấp, thanh EXP, giới hạn thể lực và nút theo cấp trong LuaJIT. Ma trận scene:mainScene theo dõi 5 layout, 3 còn phụ thuộc. Chưa xác minh native, chưa ký hay triển khai. Không đổi trạng thái APK-01, MSI-01, CONFIG-01 và HOST-01.
- Tiếp theo ưu tiên liên kết cấu hình kỹ năng, quái và tài nguyên chiến đấu theo A2–A3. Thiếu nguồn trận và định mức thật. Không mở endpoint nhận kết quả từ client.

## A2, A4 và IX.5 · 16/12/2026 · Kho tài nguyên và hiển thị

- [Chuẩn kiến trúc](Docs/TARGET_STRUCTURE.md) từ 6be948b. Thư viện riêng tại Resources/Manifests/Baseline-4199-3614866.local.sqlite3, revision b0f3be10a297. Tái dùng chữ ký và hash của báo cáo gốc theo đường dẫn và kích thước. 53.763 đường dẫn baseline, tính mới SHA-256 cho 35.870 file processed, 66.059 liên kết. Kiểm integrity và 5 kiểu tra cứu. ID/key mới có bằng chứng từ ba template fixture. Không tạo bản sao ảnh.
- PNG kiểm chunk, CRC và scanline đạt 22.662 file, gồm 17.577 trùng đường dẫn PNG gốc. Còn 1.015 layout có vấn đề tĩnh, 21 liên kết atlas thiếu đích, 2.307 file atlas opaque và 1.493 liên kết tới texture opaque. 224 cặp armature thiếu file cùng tên chỉ là nghi vấn. Không cộng các nhóm thành số file lỗi duy nhất.
- C# kiểm display trước import và hoàn tác catalog sai. Release test 57/57 tại Build/Tests/20261216-115914981. APK Build/CampaignXP/Gameplay-4199-unsigned.apk SHA-256 f3b15d916dd5, 3.860 mục. Bản fixture 3.861 mục. LuaJIT kiểm 53 layout, ảnh quà giữ khung và số lượng, danh sách tướng và trang bị dùng đúng ngữ cảnh. Không nâng UI_READY. Ba dòng evidence cục bộ đổi, 3.538 ID và các trạng thái công khai giữ nguyên.
- Tiếp theo chuẩn hóa bản phát hành thử độc lập theo mục IX của chuẩn đích, tách cấu hình vận hành khỏi file bất biến, giữ kiểm tra endpoint và revision. Chưa ký, chưa chạy MSI hay đổi host chính. Trở ngại CONFIG-01 vẫn còn.

## A5–A7 · 16/12/2026 · Gói độc lập 2e87589

- PARTIAL. Release/Local-2e875891 build từ git archive, cổng 5112. Đã kiểm 60 tệp bất biến, 5 revision config, V4-014, không có DB người chơi hay fixture trong gói. SHA-256 deployment.json là 881309d6c02da8f8b9122c6c039c0c24f2175549db07faa089a1191475f7d3e9.
- Chạy ba BAT trong bản sao có dấu cách, không có đường dẫn tham chiếu. Hai ca HTTP đạt. Khôi phục vào gói mới, đổi mức log và chạy lại thành công. Khớp từng dòng 33 bảng người chơi và 20 bảng config, integrity và FK đạt. Từ chối backup hỏng, Runtime hiện có, file bất biến thay đổi và catalog thiếu revision. Dữ liệu thử ở Build/ReleaseVerify-2e875891.
- 58/58 tại Build/Tests/20261216-120748191. Ma trận 3.538 dòng giữ nguyên vì mốc vận hành không bổ sung bằng chứng UI hoặc gameplay. Gói loopback chưa ký, chưa kiểm native, chưa triển khai host chính. [Danh sách chờ](PENDING_USER_ACTIONS.md) vẫn áp dụng.
- Tiếp theo tiếp tục A3.3 và XII.9 với quan hệ đội hình quái, kỹ năng và reader. Đã thấy chỉ mục ID ở team, monster, monster_tmpl và skill. Chưa có dữ liệu đã xác minh để suy ra đội hình thật từ tên hoặc ID.

## A3.3 và XII.9 · 16/12/2026 · Khởi tạo kỹ năng

- PARTIAL. C# nạp định nghĩa số theo revision, giữ thứ tự gốc và con trực tiếp, cấp buffer, tăng trưởng và thứ tự điều chỉnh. Kiểm ID, liên kết và rollback khi nhập sai. Không đổi DB người chơi.
- 59/59 tại Build/Tests/20261216-121209058. Đối chiếu với LuaJIT trên 16 đầu vào tổng hợp, chưa có dữ liệu kỹ năng thật. Ma trận chỉ đổi scope:shared/game/battle/skill. Bản độc lập 2e87589 chưa chứa thay đổi này.
- Tiếp theo kiểm hợp đồng reader cho bản chiếu số có giới hạn và điều kiện kích hoạt kỹ năng. CONFIG-01 và MSI-01 vẫn áp dụng.

## A3.3 · 16/12/2026 · Reader Dev tùy chọn

- PARTIAL. Sau 5cee714, thêm -SkillReader cho cùng client Dev. Lấy danh sách ID tường minh, đóng tập kỹ năng con, kiểm dạng số, giữ thứ tự và mảng rỗng. Không sao chép trường script. Không tự nhập kết quả.
- Build/CampaignXP/Gameplay-main-unsigned.apk (0a16107bf787) có 3.860 mục. Gameplay-skills-unsigned.apk (cbe883a053d4) có 3.862 mục. Cả hai qua CRC, 78 layout khớp byte, 85 module và 53 hợp đồng widget. LuaJIT với dữ liệu thử đã kiểm JSON và nhánh từ chối. Chỉ cập nhật dòng scope:shared/game/dbReader. Chưa chạy reader native.
- Tiếp tục đối chiếu điều kiện và hạn mức kích hoạt kỹ năng. Giữ CONFIG-01, APK-01 và MSI-01.

## XII.9 · 16/12/2026 · Kích hoạt kỹ năng loại 3

- PARTIAL. Reader Dev chỉ phát quy tắc số khi xác nhận hai trường script rỗng. Đã kiểm C# với SKillTrigger, BaseUnit và FightSkillManager trên hai đội tổng hợp. 11 sự kiện liên tiếp khớp thứ tự RNG R_5, kháng theo ID, bộ đếm từng vòng, chặn theo chủ sở hữu và hai hàng đợi.
- Build/Tests/20261216-122259194 đạt 60/60, host thử 5107 đã dừng. Gameplay-trigger-unsigned.apk (f2d823458213) qua 3.862 mục CRC, 78 layout khớp byte, 53 hợp đồng widget. Không đổi UI_READY. Chưa kiểm native và dữ liệu thật.
- Tiếp theo kiểm cách tạo phạm vi mục tiêu từ trạng thái trận. Chưa chạy biểu thức động, tự xử lý buff, tạo RNG trận hay gửi kết quả vào campaign. Giữ CONFIG-01.

## XII.9 và A3.3 · 16/12/2026 · Chọn mục tiêu theo đợt

- PARTIAL. Sau 4965c6d, thêm phạm vi sống, đã chết, quân sư, chủ tướng, xếp theo thuộc tính, khoảng cách, hàng, cột, RNG R_1/R_2 và mặt nạ 9×9. Kết quả 98 ca LuaJIT trùng ID vị trí và giới hạn RNG. BindRanges lưu theo đối tượng, không quay lại khi xử lý sự kiện. Chặn thứ tự trùng vị trí chưa xác minh, chọn ngẫu nhiên hai cột và special 22–25.
- Gameplay-targets-unsigned.apk (71841d1236ce) có 3.863 mục, 78 layout, 53 hợp đồng widget. Dùng JSON tổng hợp do chính Lua trong APK xuất qua bộ thử để nhập vào SQLite riêng, đọc lại và chọn mục tiêu C#. Chỉ mục thật có 88 ID target dương. Chưa xác minh payload và reader native. Build/Tests/20261216-123021069 đạt 62/62. Không thao tác MSI, DB thật hay host chính.
- Cập nhật ba dòng bằng chứng và một dòng trạng thái công khai. Tiếp theo đối chiếu nguồn số ngẫu nhiên của trận và kiểm thứ tự dùng số. CONFIG-01 vẫn chặn dữ liệu thật.

## VII.2b–c và XII.9 · 16/12/2026 · RNG theo đợt

- PARTIAL. Sau 9787261, BattleRandom nhận seed 32 bit không dấu theo chỉ số đội địch từ 1. Đối chiếu SHA-256 chuỗi thứ tự, trạng thái, cận, nhãn và giá trị của 7 × 1.024 lần lấy số với lib.RandomSeed trong LuaJIT. Kiểm độ dài và sai khác khi chạy lại. Chưa có nguồn arrSeed của trận thật.
- Ca tổng hợp dùng chung một luồng cho R_2, R_5 và R_7. Build/Tests/20261216-123352883 đạt 65/65, host thử 5107 đã dừng. Ma trận chỉ đổi scope:shared/lib. Không dùng RNG chiến đấu để phát thưởng hoặc xác thực kết quả.
- Tiếp theo kiểm điều kiện buff có thể chặn hàng đợi, nối phần đủ bằng chứng với SkillTriggers. Chưa đủ điều kiện xác minh trận hoàn chỉnh hoặc triển khai thật.

## VII.2b và XII.9 · 16/12/2026 · Cấm đánh và né bắt buộc

- PARTIAL. Sau d3408de, đối chiếu 21 bước với LuaJIT trên hiệu ứng tổng hợp. Kiểm cộng dồn, kích hoạt lại, gỡ, ưu tiên lớp né, bỏ qua né và giới hạn lượt. Đã nối với xét đánh trúng và hàng đợi kích hoạt. Reader chỉ chiếu cờ bỏ qua cấm khi biết cách chuyển kiểu.
- Build/Tests/20261216-123933773 đạt 67/67, host thử 5107 đã dừng. Gameplay-gate-unsigned.apk (35f8a7f3f566) và Gameplay-buffs-unsigned.apk (fb44f1e96a2c) qua CRC, 78 layout và 53 hợp đồng widget. Chỉ đổi trạng thái công khai scope:shared/game/battle/buffs. Chưa ký, mở MSI hay thay host chính.
- Tiếp theo nối dữ liệu buff với catalog theo ID, điều kiện và vòng đời đã xác minh. CONFIG-01 vẫn thiếu định mức thật, thứ tự hiệu ứng và chiến báo. Bản độc lập 2e87589 chưa có các thay đổi kỹ năng.

## A3.3 và VII.2b · 16/12/2026 · Thời hạn buff độc lập

- PARTIAL. Chỉ mục có 13.049 buffer và 160 buff_condition dương. Đã kiểm liên kết, revision và rollback trên DB thử. Với dữ liệu số tổng hợp, LuaJIT đối chiếu 25 ca xác suất R_3, trọng số R_4 và thời điểm hết hạn theo vòng và vị trí kỹ năng. Chưa có đầu vào thật, biểu thức động, miễn nhiễm và cơ chế thay thế.
- Sửa ca thử dùng sai loại ngoại lệ khi phát lại khóa cũ. Build/Tests/20261216-124617459 đạt 68/68. Cổng thử 5107 đã dừng. Ma trận đổi trạng thái scope:shared/game/manager chỉ cho phần BuffManager. Giữ CONFIG-01.
- Tiếp theo kiểm gói độc lập từ commit mới với schema catalog và APK mặc định, thử backup và khôi phục tách biệt khỏi dữ liệu thật.

## A5–A7 · 16/12/2026 · Kiểm gói f72ddbb

- PARTIAL. Release/Local-f72ddbb2 từ Git sạch, loopback 5112, 60 file bất biến, 5 revision, Player V4-014. SHA-256 deployment.json là eb3cb51f74373a01fbf383e0c4a97ce9311fe503aa8eeb2b88ff24719d11eb88. Có schema battle_skill_rules, không kích hoạt dữ liệu chiến đấu tổng hợp. Không kèm Player DB, Runtime hay reader bổ sung.
- APK mặc định chưa ký (5f472804fe65), 3.860 mục CRC, 78 layout khớp byte, 53 hợp đồng widget. Chưa kiểm phụ thuộc atlas xuanjiangchangjing, nanzhujue1 và nvzhu1. Tái tạo cả hai ma trận từ APK này, 3.538 dòng không đổi. Không nâng UI_READY.
- Build/ReleaseVerify-f72ddbb2 chạy 2/2 HTTP, backup và khởi động bản khôi phục không dùng GameAssets. Integrity và FK đạt, khớp 33 bảng người chơi thử (20 dòng), 21 bảng config (515 dòng). Từ chối checksum sai, khác deployment và Runtime đã có. Cổng 5107 và 5112 đã dừng. Chưa kiểm native hoặc triển khai thật.
- Tiếp theo ưu tiên chuỗi xử lý miễn nhiễm, thứ tự gắn và thay buff, rồi nối nguồn đội hình quái và tiến trình trận. Giữ CONFIG-01, APK-01, MSI-01 và HOST-01.

## VII.2b và A3.3 · 16/12/2026 · Miễn nhiễm và gắn lại hiệu ứng

- PARTIAL. BuffTiming kiểm trạng thái miễn nhiễm trước R_3, xử lý sameCastType 1–5 cho nhóm trạng thái số tức thời. Kiểm ưu tiên, khóa khi hòa, số đếm, làm mới và kéo dài. Chặn catalog thiếu prototype, số đếm khi hòa hoặc giới hạn tích lũy. Chưa xử lý nguồn miễn nhiễm có số lượt, biểu thức và thuộc tính động.
- 23 lần gắn liên tiếp khớp thứ tự RNG và từng hiệu ứng còn lại với BuffManager trong LuaJIT trên dữ liệu tổng hợp. Build/Tests/20261216-125347396 đạt 69/69. Ma trận công khai giữ nguyên, cập nhật bằng chứng scope:shared/game/manager. Gói f72ddbb giữ nguyên và chưa chứa thay đổi này.
- Tiếp theo nối đội hình quái theo reader team, monster và monster_tmpl với catalog chiến đấu. Không suy ra đội hình từ tên file hay ID. CONFIG-01 và các giới hạn vận hành vẫn áp dụng.

## XII.10 và A3.3 · 16/12/2026 · Đội quái theo ải

- PARTIAL. Đã thử cùng mẫu số tổng hợp qua LuaJIT và C# SQLite, gồm quan hệ ải → đội đầu → vị trí → quái → mẫu → hai ID kỹ năng. Có API đọc theo nhân vật và trạng thái mở ải. Từ chối thay thiếu, xung đột, dữ liệu khác revision. Chưa chứng minh các đợt quái, chỉ số, cấp kỹ năng hay kết quả trận.
- Build/Tests/20261216-130200998 đạt 69/69, HTTP kiểm 401, 404, 409. ImportChecksIndexedProducts đạt lại sau khi nối mẫu chung. Hai APK chưa ký qua LuaJIT, 78 layout, 53 hợp đồng widget. Bản Dev 3.866 mục có hai reader, bản mặc định 3.860 mục loại cả hai và bốn DB bổ sung. Ma trận 3.538 dòng chỉ đổi scope:shared/game/struct/copy. Chưa kiểm native.
- Tiếp theo kiểm thứ tự lượt thường và ưu tiên kỹ năng nộ với FightOperateLogic. CONFIG-01, APK-01, MSI-01, HOST-01 vẫn áp dụng.

## VII.2b và XII.9 · 16/12/2026 · Điều phối lượt PvE

- PARTIAL. PveRoundQueue điều phối tướng thường theo vị trí, phe đánh trước, cấm đánh, tử trận, nộ tự động và ưu tiên hàng đợi. Giữ hành vi trùng chỉ số sau đổi cặp trong reSortnomalSkillQueue. Tách điều phối, kiểm mục tiêu và trừ nộ. Chưa xử lý quân sư, thú, PvP, sát thương toàn trận hay replay.
- Cùng LuaJIT 1.4.4199 trên đầu vào tổng hợp, khớp 56 chuỗi điều phối và 72 ca nộ. Reader Dev và catalog thử channel, rageCost. Kiểm revision cũ, từ chối thiếu trường và không trừ lại. Build/Tests/20261216-131403876 đạt 72/72, build .NET sạch. APK Dev chưa ký 3.866 mục, 78 layout và 53 hợp đồng widget. Hai dòng bằng chứng fight và skill đổi, ma trận công khai vẫn PARTIAL.
- Tiếp theo nối thay đổi HP và trạng thái bị hạ trong luồng tác động kỹ năng. Chưa có đủ đầu vào trận thật. Không mở API nhận kết quả từ client. Giữ CONFIG-01, APK-01, MSI-01 và HOST-01.

## VII.2b và XII.9 · 16/12/2026 · HP, khiên và sát thương nhiều đợt

- PARTIAL. RoleHealth xử lý giới hạn sát thương và hồi máu, đảo chiều, trạng thái cấm, khiên chung, khiên cá nhân theo thứ tự, năng lượng không giới hạn theo vòng, sự kiện trước khi bị hạ và giữ 1 HP. Tách lượng ghi vào thống kê, giá trị trả về và HP thực thay đổi. Kiểm vai trò đã bị hạ bỏ lượt qua PveRoundQueue.
- 158 chuỗi tổng hợp khớp LuaJIT. Thêm 42 ca phân biệt server xử lý một lần, trình bày đơn giản và nhiều đợt có phần dư. Build/Tests/20261216-131920745 đạt 75/75, 0 lỗi và 0 cảnh báo .NET. Tái tạo 3.538 dòng, chỉ bằng chứng fight thay đổi. Không nâng trạng thái UI hoặc tích hợp.
- Tiếp theo kiểm quy tắc giới hạn năng lượng theo vòng và hiệu ứng bỏ qua, sau đó nối chuyển trạng thái giữa các lượt. Chưa kiểm thế thân, hồi sinh, trận đầy đủ và replay. CONFIG-01, APK-01, MSI-01 và HOST-01 còn hiệu lực.

## VII.2b và XII.9 · 16/12/2026 · Năng lượng theo vòng

- PARTIAL. GildedEnergy nối RoleHealth với hiệu ứng 139 và 141 dạng số, mỗi bản ghi chạy một lần. Phân biệt đổi vòng, đổi người đánh và đổi ID kỹ năng. Kiểm cộng dồn, gỡ hiệu ứng, hạn mức 100 lần và lượng xuyên bảo vệ. Lua có thể trả năng lượng âm do cộng chi phí hai lần ở nhánh vượt ngưỡng. Giữ hành vi đã đo trong mô hình thử, không suy ra định mức thật.
- 128 chuỗi LuaJIT tổng hợp, mỗi chuỗi 5 đòn qua 2 vòng. Build/Tests/20261216-132248381 đạt 77/77, 0 lỗi và 0 cảnh báo .NET. Đối chiếu 3.538 dòng, chỉ bằng chứng fight thay đổi. Chưa có ánh xạ hiệu ứng 140 vào luồng sát thương.
- Tiếp theo nối mô hình lượt, HP và kết thúc đợt trên cùng một tập vai trò, kiểm thứ tự sự kiện khi tướng bị hạ. Chưa xác nhận trận chuẩn hoặc replay. Giữ CONFIG-01, APK-01, MSI-01 và HOST-01.

## VII.2c và XII.9 · 16/12/2026 · Đợt PvE với phản ứng tổng hợp

- PARTIAL. PveWave dùng chung trạng thái của tướng cho lượt, nộ, máu hai phe, bỏ lượt khi bị hạ và kết thúc đợt. Từ chối mục tiêu trùng, thiếu, đã bị hạ hoặc giá trị không hợp lệ trước khi trừ nộ. Giới hạn ở kỹ năng trực tiếp, không có kỹ năng con, bị động hay buff kèm theo.
- Khớp LuaJIT 48 kịch bản với cùng mục tiêu và sát thương tổng hợp, gồm thắng, thua và chuyển đợt. Chưa tự chọn mục tiêu hoặc tính sát thương trong PveWave. Không nhận phán quyết từ HTTP, không kết toán Campaign. Build/Tests/20261216-132643396 đạt 79/79, .NET sạch. Đã tắt host thử 5107. Ma trận 3.538 dòng giữ trạng thái, cập nhật bằng chứng fight.
- Tiếp theo đưa quy tắc chọn mục tiêu của kỹ năng chủ động từ reader số vào catalog, kiểm phản ứng và RNG trên cùng đợt. Thiếu đầu vào thật, thế thân, kỹ năng phức tạp và replay. CONFIG-01, APK-01, MSI-01 và HOST-01 giữ nguyên.

## VII.2c, XII.9 và A3.3 · 16/12/2026 · Chọn mục tiêu chủ động

- PARTIAL. Reader Dev xuất target_id của loại 1 và 2 khi đọc được. Catalog kiểm ID và xung đột với trigger.target, giữ revision cũ. PveWave lấy vị trí chiến đấu từ lưới 5×5, đảo trục X phe địch, xét HP, nộ, chỉ số và trạng thái sống tại lượt đang xử lý. Khóa thứ tự đích khi chờ phản ứng, từ chối đổi đích mà không rút RNG lần nữa.
- Khớp 46 đợt chọn mục tiêu bằng LuaJIT với sát thương tổng hợp, thêm ca nhiều mục tiêu và nhập SQLite. Build/Tests/20261216-133326426 đạt 81/81, .NET sạch. APK Dev chưa ký Gameplay-directtarget-unsigned qua 3.866 mục CRC, 78 layout, 53 hợp đồng widget. Ma trận cập nhật bằng chứng fight và skill, không nâng UI_READY.
- Tiếp theo nối determineAttack theo thứ tự bạo kích, đỡ và trúng. Đầu vào chiến đấu thật, thế thân, đổi mục tiêu bằng buff và replay còn thiếu. Giữ CONFIG-01, APK-01, MSI-01 và HOST-01.

## VII.2c, XII.9 và A3.3 · 16/12/2026 · Phản ứng PvE trực tiếp

- PARTIAL. Reader Dev chiếu cờ kỹ năng và hệ số battle_config số 1. SQLite giữ revision cũ khi nhóm mới lỗi, kiểm 8 ca từ chối và thay hệ số hợp lệ. Chế độ tự tính của PveWave không nhận HP từ bên ngoài. Có so sánh thuộc tính theo cặp, đích chính và phụ, sát thương, hút máu, nộ và đòn dùng lại sát thương trước.
- LuaJIT khớp 384 phản ứng trên 6 kênh và 36 đợt tự tính trên kênh 1, 2, 6 với dữ liệu tổng hợp. Build/Tests/20261216-134935985 đạt 85/85, .NET sạch, đã dừng host thử 5107. Gameplay-damagerules-unsigned qua 3.866 CRC, 78 layout, 53 hợp đồng widget. Ma trận 3.538 dòng đổi 3 bằng chứng nội bộ, trạng thái công khai giữ nguyên.
- Tiếp theo kiểm tra phát lại đợt tự tính theo revision và seed. Chưa có dữ liệu thật để quyết toán, hồi sinh, thế thân và kỹ năng phức tạp. CONFIG-01, APK-01, MSI-01 và HOST-01 giữ nguyên.

## VII.4, XII.9–10 và A3 · 16/12/2026 · Phát lại PvE nội bộ

- PARTIAL. Máy chủ tính lại từng lượt từ seed và đúng revision kỹ năng, đối chiếu toàn bộ byte. V4-015 lưu replay cùng lượt thắng trong một transaction. Ba yêu cầu đồng thời chỉ trừ một lượt. Khi ép lỗi ghi replay, thể lực và tiến độ không đổi. Không nhận kết quả qua HTTP.
- Build/Tests/20261216-140017114 đạt 86/86, build .NET sạch. Trên DB thử replay-http-015b, API lịch sử và replay trả 200 cho chủ, 404 cho tài khoản khác. Đã so 3 lượt, sát thương và loại trường nội bộ, kiểm integrity và FK. Đã dừng 5107 và 5119. Ba bằng chứng trong ma trận đổi, trạng thái UI giữ nguyên.
- Tiếp theo kiểm gói sạch và backup/restore có V4-015. Chưa có nguồn vào và quy tắc sao thật, replay nhiều đợt hoặc trình phát Cocos. CONFIG-01, APK-01, MSI-01, HOST-01 giữ nguyên.

## IX.5, XII.1, A2, A5–6 · 16/12/2026 · HUD và điều kiện mở theo cấp

- PARTIAL. Build/Tests/clean-5edd007 chạy độc lập, backup và khôi phục vào cây sạch với 60 checksum. V4-015 giữ hồ sơ, ví và revision qua HTTP. Đã dừng các host thử.
- Dùng lại feature_unlocks, không chuyển schema. C# chỉ chiếu điều kiện thuần cấp có revision hợp lệ. Cả hồ sơ và đội hình ở Build/HudGate/http02 trùng khớp qua ba lần khởi động. LuaJIT chạy MainMenuProxy và MainMenu.initRightBtn với 281 node ở mỗi cấp thử 1, 79, 80. Cổng 133 đổi vị trí nút đúng ngưỡng. Cấp 79 và 80 đặt trên DB thử, chưa nghiệm thu lên cấp trong game.
- Build/Tests/20261216-141416270 đạt 87/87. 9 test content đạt. APK thử chưa ký có 4.072 mục qua CRC, 78 layout gốc, 53 hợp đồng widget. 255 tệp HUD khớp byte, 250 liên kết PNG, 15 nhãn số chưa xác minh và 2 liên kết còn texture đóng gói. HUD_ASSET tách biệt UI_READY. Catalog và Player DB thử đạt integrity và FK. Không đổi host 5104 hoặc MSI.
- Tiếp theo kiểm gói sạch với ràng buộc revision HUD, đối chiếu frame HUD với texture, giữ riêng các trạng thái chưa xác minh. CONFIG-01, APK-01, MSI-01 và HOST-01 giữ nguyên.

## IX.5, XII.3–4, A2 và A5–6 · 16/12/2026 · Đội hình ở sảnh và model cơ bản

- PARTIAL. Bản sạch 7032c54 khớp revision HUD với seed. Kiểm 60 checksum, V4-015, backup và khôi phục qua HTTP. Hồ sơ, ví và 20 node mở cấp 1 giữ nguyên. Không dùng thư mục Runtime đã thử làm gói bàn giao.
- Hồ sơ chiếu các ô phụ của đội chính trong cùng truy vấn SQLite. Thử hai tướng tổng hợp qua HTTP 5125, gửi lại thao tác đặt, thay tướng và khởi động lại. Kết quả hồ sơ, snapshot và revision khớp. Đã dừng host. Test migration phát hiện sai so sánh mảng rỗng và đã sửa. Build/Tests/20261216-142914221 đạt 87/87, integrity và FK đạt.
- Build/HudGate/Town2-unsigned.apk qua 5.838 CRC, 78 layout, 54 hợp đồng widget. Đã so byte 586 bộ XMLB/PLISTB/PVR.CCZ và 11 icon. LuaJIT kiểm ô trống, khóa, thay, gỡ, tên và callback quốc gia, nghề. 10 test content đạt. Chưa có xác nhận model hiển thị trên Cocos.
- 53/118 bộ thiếu frame trực tiếp trong STAND, 65 bộ còn lại cần kiểm animation lồng và nạp ban đầu. Danh sách riêng trong heroVisuals.pending của town2-manifest.local.json. Còn ba atlas Spine đóng gói. Tiếp theo kiểm các tham chiếu frame dùng chung, vị trí HUD và đồng bộ gói sạch. APK-01, CONFIG-01, HOST-01 và MSI-01 giữ nguyên.

## IX.5, XII.3–4, A2–4 · 16/12/2026 · Liên kết model với template

- PARTIAL. Đối chiếu 704 bộ. Năm bộ có tên frame kết thúc bằng .png khớp duy nhất. Một bộ dùng hai pivot cho cùng tên sau chuẩn hóa nên vẫn chặn. 573 bộ qua kiểm tĩnh với 5.978 chuyển động con tường minh. Còn 113 bộ thiếu tham chiếu texture, 16 bộ có selector chưa khớp và 2 bộ mơ hồ. Chưa kết luận về chuyển động chọn ngầm khi chạy.
- HUD_ASSET ghi trạng thái atlas trên 15 dòng ma trận. Sáu layout có 16 liên kết, gồm 3 liên kết PNG và 13 liên kết texture đóng gói. Ba atlas Spine chưa đọc được. APK thử Actors-unsigned.apk qua 5.801 CRC, 78 layout và 54 hợp đồng widget. Không nâng UI_READY.
- Template tướng thử gắn motionKey, hash ba tệp và modelDisplay qua importer, SQLite content_templates và Lua. Kiểm LuaJIT sảnh, đội hình, chi tiết và gỡ model. DB thử actors-http2 khớp gói 0420112fb455, kiểm FK và integrity đạt. HTTP 5126 từ chối thiếu revision, đăng nhập lại sau restart giữ hồ sơ và sáu ô. Đã dừng hai host thử.
- Build/Tests/20261216-144446402 đạt 87/87 với LuaParity, 14 test content đạt. Không đổi schema, MSI hoặc host chính. Tiếp theo kiểm gói sạch và luồng thay đổi đội hình. Các mục APK-01, MSI-01, HOST-01 và CONFIG-01 giữ nguyên.

## IX.5, XII.4 và A5–6 · 16/12/2026 · Vuốt xem đội hình

- PARTIAL. Gói sạch 94645ec qua 60 checksum. Đã tạo DB V4, đăng nhập, tạo nhân vật, kiểm snapshot, sao lưu và phục hồi sang bản sạch khác. Hồ sơ và sáu ô khớp qua HTTP 5128, hai lượt host đã dừng.
- Swipe-unsigned.apk qua 5.802 CRC, 88 controller khớp nội dung, 78 layout khớp byte và 54 hợp đồng widget. Dùng FormationDetailView, FormationScene và FormationDetailViewUIEffectUtil. LuaJIT kiểm cả sáu ô, chuyển hướng danh sách, giới hạn 150, ngưỡng 130, ô khóa, khung trống từ atlas và mở chọn tướng. Không phát sinh yêu cầu đổi đội hình khi vuốt.
- 14 lệnh hiệu ứng và khóa chạm đến frame 55 chạy với bộ lập lịch giả lập. Chưa nghiệm thu hình ảnh, âm thanh hoặc thời lượng trên máy. Tiếp theo đối chiếu thao tác túi với luồng gốc và kiểm điều kiện theo catalog. MSI-01, APK-01, HOST-01 và CONFIG-01 chưa đổi.

## VI.1d, IX.5 và XII.2 · 16/12/2026 · Bán vật phẩm thường

- PARTIAL. GET inventory/bag và POST inventory/sell dùng revision bảng giá, số lượng đang giữ, chủ sở hữu và biên nhận. Hai bảng chọn phẩm và bán dùng callback Lua, có hủy và xác nhận. Chưa có giá thật hoặc quyền nghiệm thu native.
- Build/Tests/20261216-150544190 đạt 88/88. Sales-unsigned.apk qua 5.811 CRC, 92 module, 81 layout và 57 hợp đồng widget LuaJIT. Ma trận giữ 3.538 dòng.
- Java → HTTP 5129 → SQLite thử với hai giá tổng hợp. Sai số lượng và trùng ID bị chặn. Qua restart và gửi lại có đúng một biên nhận, hai dòng trừ tổng 7 vật phẩm, cộng 41 bạc một lần. Hai DB qua integrity và FK. Đã dừng host thử.
- Tiếp theo kiểm luồng mở nhiều rương cố định, giữ chặn thưởng chưa xác minh. APK-01, MSI-01, HOST-01 và CONFIG-01 còn hiệu lực.

## IX.5, XII.2, A3.2 · 16/12/2026 · Mở rương cố định theo danh sách

- PARTIAL. GET inventory/bag trả danh sách xem trước, POST inventory/open-boxes kiểm lại quyền sở hữu, thứ tự, cấp và hai revision trước khi mở. Cùng một transaction, không mở thêm rương vừa nhận. Chỉ dùng chồng thường có quy tắc cố định được duyệt. Thứ tự ID theo túi Dev và số lượng cả chồng là quy ước Dev, chưa xác nhận tương đương máy chủ gốc.
- Build/Tests/20261216-151459374 đạt 89/89. Bốn yêu cầu trùng có cùng kết quả. Vượt giới hạn ở rương thứ hai hoàn tác cả lần mở. Java → HTTP 5130 → SQLite với giá trị thử cộng 41 bạc, trừ 7 rương, một biên nhận sau restart. Hai DB qua FK và integrity. Đã dừng host thử.
- BoxesFinal-unsigned.apk qua 5.818 CRC, 94 module, 83 layout, 59 hợp đồng widget LuaJIT. Đã sửa thiếu ngữ cảnh khi nạp lại BagItemPanel. Kiểm cờ 2|1, hủy, xác nhận, bỏ qua trong phiên túi và phản hồi lỗi. Chưa kiểm native. 21 layout còn phụ thuộc, ba atlas Spine chưa đọc được.
- Tiếp theo kiểm kênh đưa quy tắc gameplay đã duyệt vào gói triển khai và khả năng phục hồi. APK-01, MSI-01, HOST-01 và CONFIG-01 còn hiệu lực.

## A3–5 · 16/12/2026 · Nhập quy tắc đã duyệt

- PARTIAL. Thêm GameplayRules và GameplayRulesSha256 vào BuildRelease, đối chiếu nguồn, phụ thuộc nhóm, hash và đầu catalog đã kích hoạt. C# kiểm hash của chính byte được nhập. Không thay luồng không có tệp quy tắc.
- 15 test Python đạt. Build/Tests/20261216-152517703 đạt 89/89 và LuaParity. Fixture và hash sai bị chặn trước khi xuất gói. Standalone từ chối tham số nhập ngoài. Ca hợp lệ dùng tài liệu tổng hợp mô phỏng cấu trúc authored duy nhất trong Build/HudGate/rules-jvm. Qua Java → HTTP 5131 → SQLite, replay qua hai lần restart, FK và integrity đạt. Không phát hành tài liệu thử.
- Đối chiếu 3.538 ID, cập nhật bằng chứng reader cục bộ. Không đổi mức nghiệm thu công khai. Tiếp theo dựng gói sạch không có fixture, thử phục hồi. Chưa có bản quy tắc thật cho CONFIG-01.

## A5–6 · 16/12/2026 · Kiểm tra catalog khi khôi phục

- PARTIAL. Git archive ea1965c dựng gói sạch không kèm tệp quy tắc thử. Kiểm 60 checksum, V4, tạo tài khoản, nhân vật, phục hồi DB sang bản sạch và đối chiếu hồ sơ cùng 6 ô qua HTTP 5128. Hai host thử đã dừng.
- Bổ sung kiểm chỉ đọc schema và dữ liệu từng bảng tĩnh so với seed trước khi khởi tạo DB người chơi. Host mới trên 5132 nhận DB phục hồi, từ chối bản thử có một điều kiện mở khóa bị đổi dù toàn bộ revision khớp. Hash DB player và seed giữ nguyên. Không tự sửa DB. Đã dừng host.
- Build/Tests/20261216-153027728 đạt 90/90, build không lỗi hoặc cảnh báo .NET. Không đổi trạng thái UI trong ma trận. Chưa triển khai MSI hoặc 5104. Tiếp theo đối chiếu phụ thuộc duyên tướng và các chỉ số dùng chung.

## IX.5, XII.3–6, A3.2 · 16/12/2026 · Duyên trong đội hình chính

- PARTIAL. Xác định 4.321 ID công khai trong hero_union.db, phần còn lại đóng gói. Bản chiếu unionObservations không tự kích hoạt quy tắc. C# đọc liên kết đã duyệt trong attributes, tính duyên trang bị thường trước duyên tướng, phân biệt chưa đánh giá và chưa kích hoạt.
- Build/Tests/20261216-154321737 đạt 91/91. LuaJIT đối chiếu cập nhật danh sách ra trận, điều kiện loại 1, 2, 4 và thứ tự cộng. Java → HTTP 5133 → SQLite thử tướng chưa xếp, đặt chủ tướng ô 1 và tướng có prototype phù hợp ô 2. Hai duyên tổng hợp kích hoạt, chỉ số 100 → 126 giữ qua restart. Hai DB qua FK và integrity, các host thử đã dừng.
- BondPanel-unsigned.apk qua 5.840 CRC, 100 module khớp, 87 layout khớp byte, 63 hợp đồng widget. Kiểm bảng phải, 14 nhãn, mở popup, đổi trạng thái và đóng không phát sinh giao dịch. 66 layout đạt đối chiếu tĩnh, 21 còn phụ thuộc. Chưa kiểm hiển thị native hoặc toàn bộ icon.
- Tiếp theo kiểm icon điều kiện, đường dẫn thông tin khi chạm và trường hợp thiếu dữ liệu. Duyên loại 3, trợ chiến, ô phụ, nguồn thật và nghiệm thu MSI còn thiếu. Không thay đổi host chính.

## IX.5, XII.4 · 16/12/2026 · Biểu tượng duyên và nhóm điều kiện

- PARTIAL. BondIconsFinal-unsigned.apk qua 5.851 CRC. Khớp 104 module, 88 layout, 64 hợp đồng widget. Có 67 layout khớp tĩnh, 21 còn phụ thuộc. Manifest khớp đủ 5.678 đường dẫn, 34 tài nguyên trùng byte, ba atlas chưa đọc được phụ thuộc.
- LuaJIT với dữ liệu thử kiểm độ sáng ba biểu tượng, hai trạng thái sở hữu, chạm mở nhóm và nguồn tướng, đóng đúng lớp kể cả sự kiện cũ. Không phát sinh ghi. Vẫn thiếu nguồn trang bị, dữ liệu duyên thật và kiểm native. Tiếp theo nối thứ tự đề cử tướng theo duyên khi thay ô.

## IX.5, XII.3–4 · 17/12/2026 · Chọn tướng theo duyên

- PARTIAL. Dùng HeroUtil theo ô dự kiến, prototype để kiểm có mặt và template để đọc liên kết. Xem chi tiết chỉ đọc, quay lại đúng danh sách. Thiếu hàng dữ liệu thì báo và bỏ tiêu chí duyên cho toàn nhóm. Không gửi số duyên lên server.
- BondChooser-unsigned.apk qua 5.852 CRC, 104 controller, 88 layout, 64 hợp đồng widget. LuaJIT thử hai loại duyên, thay ô, thiếu dữ liệu, khóa thao tác trùng, phản hồi muộn và các cổng HUD 1/79/80. Đã sửa danh sách nạp module của bộ kiểm. Không kết luận hiển thị native, hào quang hoặc trợ chiến.
- Tiếp theo kiểm biên nhận đặt và đổi ô trước trường hợp cùng trạng thái đích nhưng khác yêu cầu ban đầu.

## XII.4, XII.6 · 17/12/2026 · Biên nhận đội hình

- PUT đặt/thay và POST đổi ô kiểm revision lịch mở ô nếu client gửi. Java gắn revision của snapshot. SQLite ghi biên nhận theo chủ sở hữu và revision yêu cầu, kiểm đúng lệnh khi thử lại và đọc sáu ô trong cùng transaction. Giữ schema V4. Cập nhật hai dòng bằng chứng cục bộ, không đổi cấp nghiệm thu công khai.
- Build/Tests/20261216-174658396 qua 92/92 cùng LuaParity, không lỗi hoặc cảnh báo .NET. Kiểm bốn lệnh đồng thời, lỗi ghi biên nhận phải hoàn tác cả trang bị, sai tướng cũ, đổi thứ tự và cấu hình cũ. FormationReceipt-unsigned.apk qua 5.852 CRC, 104 controller, 88 layout, 64 hợp đồng widget. Còn cảnh báo Java 8.
- Testing từ chối gói tổng hợp qua đường nhập yêu cầu nguồn đã duyệt. Chạy lại trên DB thử riêng, lịch chuẩn và tướng cấp bằng fixture. JVM qua HTTP 5135 kiểm lưu ô 2, từ chối revision cũ và ô khóa, đọc lại sau restart. Hai DB qua integrity và FK, đúng một biên nhận. Đã dừng 5134/5135. Không dùng MSI hoặc 5104.
- Tiếp theo đối chiếu Button_lineUp với dữ liệu vị trí chiến đấu, phân biệt vị trí với ô sở hữu và trang bị.

## IX.5, XII.4, A3 · 17/12/2026 · Bố trận chiến đấu

- PARTIAL. Nút Bố trận mở UI_lineUp_main và UI_lineUp_lock. Đã nối controller kéo, đổi chỗ, chuyển ô và lưu khi quay lại. Bản nháp Dev đề xuất vị trí theo thứ tự ô trống, chưa xác minh cách server gốc xếp mặc định. Không có lịch mở ô thì chỉ xem, không lưu. Trận pháp node 110 chưa có nghiệp vụ.
- C# dùng formation_slots mode battle, tách khỏi main và trang bị. 93/93 test ở Build/Tests/20261216-175553480. Java → 5137 → SQLite thử lịch tổng hợp, chặn ID trùng và ô khóa, lưu hai vị trí 3 và 6, gửi lại, restart, hai DB qua integrity và FK. Đã dừng host.
- BattleCellsFinal-unsigned.apk có 5.877 mục qua CRC, 112 controller, 90 layout khớp byte, 66 hợp đồng widget. LuaJIT kiểm kéo thả, vị trí đã lưu, ID trên 2^53, khóa và chống gửi trùng. 68 layout đạt tĩnh, 22 còn phụ thuộc, gồm nền public_big_zhenfa.jpg. Chưa kiểm native. Tiếp theo đối chiếu vị trí đã lưu với trận PvE và replay.

## XII.4, XII.9–10, A3 · 17/12/2026 · Đối chiếu bố trận PvE

- PARTIAL. Kiểm tướng theo ô, cấp mở, revision và bảng battleGrid trước khi chi lượt và thể lực. Khi tải lại replay, lấy vị trí từ trận đã xác minh theo revision cũ. Không trả ID sở hữu. Giữ byte biên nhận cũ và schema V4. CONFIG-01 còn thiếu ánh xạ thật.
- Build/Tests/20261216-181214849 qua 94/94, LuaParity và build .NET sạch. Python kiểm nhóm nhập có phụ thuộc. Fixture đổi ô, đổi catalog, thử lại, ép lỗi ghi và ba lệnh đồng thời. HTTP 5139 trên bản sao fixture trả 401/404/200 theo quyền, ba lượt và vị trí đúng. Hai DB đạt integrity/FK. Host thử đã dừng.
- Ma trận giữ 3.538 ID, cập nhật bằng chứng operation:copy-pass, chưa tăng trạng thái nghiệm thu. Tiếp theo nối dữ liệu đội hình vào khâu chuẩn bị trận phía server, vẫn chặn đầu vào chiến đấu chưa xác minh.

## XII.4, XII.9–10 · 17/12/2026 · Chuẩn bị đội hình trước trận

- PARTIAL. Server đọc tiến độ, thể lực, tướng, trang bị và ô đã lưu trong cùng snapshot. Không thu phí khi chuẩn bị. Kiểm hạn lượt, cấp mở, chủ sở hữu, cờ chủ tướng, hash và revision của hai lịch. Giữ thứ tự tác nhân, không suy đoán chỉ số hoặc dùng đội quái hiển thị làm đội chiến đấu.
- Build/Tests/20261216-182032628 qua 95/95. Trên fixture hai tướng, đổi vị trí làm thay đổi tác nhân đánh đầu. Trận cũ không trừ lượt, trận mới trừ một lần. Phát hiện bảng cấp mở ô bị sửa. Cập nhật hai bằng chứng cục bộ, không nâng trạng thái client. Đã dừng 5140.
- Tiếp theo đối chiếu ID kỹ năng của tướng với reader và catalog. Thiếu nguồn chỉ số, bảng quy đổi, luật sao và các đợt quái thật. CONFIG-01 giữ nguyên.

## XII.3, XII.9–10, A3 · 17/12/2026 · Chọn kỹ năng tướng

- PARTIAL. HeroAttackTemplate đối chiếu getCommonSkill và getAngrySkill. Reader giới hạn theo ID yêu cầu, chỉ xuất quan sát. Nhóm battleHeroes dùng chung revision kỹ năng, kiểm loại, prototype và liên kết giữa catalog. Bind và thanh toán đòi trạng thái server khi kích hoạt nhóm. Kiểm thay kỹ năng trước khi trừ lượt và giữ biên nhận khi thử lại.
- Build/Tests/20261216-183052457 qua 97/97 và LuaParity, trong đó 1.024 tổ hợp trạng thái tổng hợp khớp LuaJIT. Python kiểm nhóm phụ thuộc. HeroChoice-unsigned.apk bật SkillReader, qua 5.880 CRC, 112 controller, 90 layout, 66 hợp đồng widget. Còn cảnh báo Java 8, 22 layout chưa khớp phụ thuộc và 131 nhóm mô hình chờ. Cập nhật bằng chứng kỹ năng, giữ nguyên 3.538 ID. Đã dừng host thử 5141.
- Chưa nghiệm thu đọc native, nguồn trạng thái tướng hoặc trận thật. Tiếp theo kiểm liên kết kỹ năng với các điều kiện thực thi đòn đánh trước khi phát trận. Không triển khai MSI hoặc 5104.

## XII.9–10 · 17/12/2026 · Kiểm tra trước trận

- PARTIAL. Bind kiểm cả hai phe bằng cùng phần khởi tạo của engine, giữ bản sao seed và chỉ số, chưa rút RNG hay ghi DB. Tách lỗi sai loại, ID không có trong catalog, kỹ năng con, buff, hồi sinh, thiếu sát thương và bộ chọn mục tiêu. Các hiệu ứng này chưa được coi là đã hỗ trợ.
- Build/Tests/20261216-183605167 qua 97/97, .NET sạch. Thử sửa seed và chỉ số đầu vào sau khi khóa đội, thiếu kỹ năng đối phương, sai HP và nhiều đợt. Host 5142 đã dừng. Một dòng bằng chứng cục bộ đổi. Tiếp theo kiểm chuỗi background và route CopyPanel trong client chính.

## IX.5, XII.10, A2 · 17/12/2026 · Bản đồ chương

- PARTIAL. Client chính đã nối chọn chương thường và tinh anh với CopyPanel, CopyBgSprite, CopyRoadSprite và CopyPointItem. Điều hướng theo ID mở trên server, dùng stronghPos trước strongh_location. Có kiểm chuỗi nền, vị trí ải, ảnh, khung cắt, sao và hiệu ứng. Giữ màn hiện tại khi lỗi. Chưa ghi nhận cốt truyện, rương, giao dịch hoặc trận đánh.
- ChapterRoad-unsigned.apk (localhost 5143) qua 5.980 CRC, 119 module, 92 layout, 68 hợp đồng widget. LuaJIT dùng fixture kiểm ghép nền, khóa, chuyển qua lại, xoay về đội hình qua callback, lỗi tham chiếu, giá trị null và callback cũ. Đã so byte 36 ảnh nền và 13 bộ hiệu ứng. Ma trận giữ 3.538 ID, đổi 16 dòng. 70 layout khớp tĩnh, 22 còn phụ thuộc. Còn 3 atlas chưa đọc được và cảnh báo Java 8.
- Chưa có nghiệm thu Cocos cho reader, ảnh động, đường dẫn ảnh theo icon_id và thao tác thật. Giữ MSI-01, APK-01. Tiếp theo đối chiếu chi phí thể lực khi bắt đầu và khi thắng với CopyProxy, tách bằng chứng hiển thị khỏi chính sách ghi DB.

## IX.5, XII.4, XII.9–10, A3 · 17/12/2026 · Thông tin ải và thể lực

- PARTIAL. CopyInfo dùng layout thường và tinh anh, sao, chi phí, lượt và ngưỡng cấp từ dữ liệu đã đối chiếu. Button_sweep1 gọi FormationPanel. Giữ lớp bản đồ khi đóng thông tin, chặn callback cũ. Gắn hai widget tinh anh có đường dẫn publish vào frame cùng tên trong UI_cuplicate. Chưa nghiệm thu render. Chưa có giá reset, phần thưởng, trạng thái rương, điều kiện sao tinh anh hay xử lý trận thua. Càn quét và vào trận chưa ghi giao dịch.
- Bổ sung entryCost và requiredLevel tùy chọn trong campaign_rules. GET campaign dùng cùng snapshot ví và tiến trình. Lưu phí thắng một lần như trước. 10 ca tổng hợp so với hàm LuaJIT gốc cho phí vào, đủ thể lực và nhãn càn quét. Build/Tests/20261216-185640193 qua 98/98 test .NET, LuaParity khớp. HTTP trên bản sao fixture 5144 cho 401/404/200, ví 95 và 4, phí 5 gồm 2 và 3, đọc không trừ thêm. Integrity và FK cả hai DB đạt. Đã dừng host.
- StageInfo-unsigned.apk (localhost 5144) qua 6.002 CRC, 123 module, 95 layout và 71 hợp đồng widget bằng LuaJIT. 72 layout khớp tĩnh, 23 chờ phụ thuộc theo chỉ mục, 3 atlas opaque và cảnh báo Java 8. Ma trận giữ 3.538 ID, đổi 23 dòng. MSI-01, APK-01, CONFIG-01 và HOST-01 còn hiệu lực.
- Tiếp theo kiểm chặn phát trận thiếu điều kiện và giới hạn cấp khi thanh toán, rồi ghép danh sách vật phẩm xem trước theo show_loops, tách khỏi thưởng thực.

## IX.5, XII.9–10 · 17/12/2026 · Điều kiện ải và vật phẩm xem trước

- PARTIAL. Phát trận và ghi thắng từ mô phỏng đòi phí ban đầu cùng cấp yêu cầu. Build/Tests/20261216-190619440 qua 101/101, 0 lỗi và cảnh báo .NET. Thiếu một trong hai trường hoặc chưa đủ cấp bị chặn ở cả hai đường, giữ nguyên ví, lượt và lịch sử. Host 5145 đã dừng.
- CopyInfo dùng show_loops, DropItemCell_noName, PriceIcon và StarConditionCell. Tách xem trước khỏi cấp vật phẩm. Giữ thứ tự và bản ghi lặp. Dùng BitArray gốc đối chiếu từng điều kiện với eliteBits, không suy diễn từ tổng sao cũ. Kiểm thiếu icon, lệch số sao, bit ngoài phạm vi, nhấn sau khi đóng, thứ tự và số lượng hiển thị bằng fixture.
- StageRewards-unsigned.apk, cổng thử 5145. 6.009 CRC, 127 module, 96 layout, 72 hợp đồng widget, 73 layout khớp tĩnh và 23 chờ. 15 dòng ma trận cập nhật, không nâng nghiệm thu native. Vẫn còn ba atlas chưa đọc, Java 8 và các điểm chờ CONFIG-01, APK-01, MSI-01, HOST-01.
- Tiếp theo ghép EXP hiển thị trước trận với cùng công thức của server và kiểm đường cong cấp ở bước chuẩn bị.

## IX.5, XII.9–10 · 17/12/2026 · EXP dự kiến và quyết toán

- PARTIAL. Thông tin ải thường đối chiếu chuỗi playerExp với cấp và hệ số reader. Tinh anh, thiếu hoặc lệch dữ liệu hiển thị “—”. Chuẩn bị trận tính phần thực nhận theo trần và gắn revision bảng cấp. Ghi thắng kiểm lại trước khi trừ phí. Thử đổi bảng, rollback và gửi lại biên nhận đạt.
- Build/Tests/20261216-191447860 qua 101/101 test, 0 lỗi và cảnh báo .NET, 42 ca EXP so LuaJIT. HTTP 5146 trên bản sao fixture cho 401/404/200, cấp 2 dự kiến 44, EXP lưu vẫn 22, kiểm FK và integrity hai DB đạt, host đã dừng. LuaJIT kiểm thêm 30 cặp đúng và 30 sai tới (2^31−1)^2.
- StageExp-unsigned.apk qua 6.009 CRC, 127 module, 96 layout, 72 hợp đồng widget. 23 layout chờ, 3 atlas chưa đọc, Java 8 còn cảnh báo. Cập nhật bằng chứng hai dòng nội bộ, 3.538 trạng thái công khai giữ nguyên. Chưa có nghiệm thu Cocos, không đổi các mục chờ.
- Tiếp theo đối chiếu điều kiện càn quét với dữ liệu tiến độ và lượt của chủ nhân vật, giữ chặn cấp thưởng chưa có bảng rơi.

## IX.5, XII.10, A3 · 17/12/2026 · Kiểm tra càn quét

- PARTIAL. GET campaign kiểm cấp theo catalog, thể lực, sao, hạn lượt và vé của đúng nhân vật. CopyInfo tách mở đội hình, càn quét và càn quét nhanh. Có nút khi đủ điều kiện hiển thị dù thiếu báo giá. Chưa cấp thưởng hoặc trừ vé. Không dùng show_loops làm bảng rơi.
- Build/Tests/20261216-192216880 qua 103/103, 0 lỗi và cảnh báo .NET. Kiểm nhập ID vé, quyền sở hữu, lô có hạn, lượt hết hạn. 9 cặp điều kiện chạy cùng fixture với LuaJIT gốc. HTTP thử 5147 trả 401/404/200, còn nguyên vé và lịch sử, hai DB đạt integrity và FK. Đã dừng host.
- StageSweep-unsigned.apk qua 6.009 CRC, 127 module, 96 layout và 72 hợp đồng widget, 23 layout chờ. Ma trận cập nhật bằng chứng copyInfo, giữ trạng thái 3.538 ID. Còn cảnh báo Java 8, ba atlas chưa đọc và bốn mục chờ. Chưa kiểm native.
- Tiếp theo kiểm cách đồng bộ thay đổi catalog phụ bản với tiến độ đã lưu, tránh làm mất quyền xem lịch sử khi bổ sung cấu hình.

## XII.10, A3–A5 · 17/12/2026 · Phiên bản vé độc lập với tiến độ

- PARTIAL. Import campaign kiểm mẫu vé kể cả item trong content pack, lưu campaign_sweep riêng, phục hồi cấu hình cũ khi nhập lại cùng tài liệu. Lỗi nhập đội quái làm rollback cả nhóm. Đổi luật chương vẫn chặn sai revision. Không thay schema người chơi.
- Build/Tests/20261216-193122293 qua 103/103 .NET, 0 lỗi và cảnh báo. 15/15 kiểm thử content.py đạt. Trên DB thử, bốn lần mở và dừng host 5148 với vé chưa biết → 10010 → 10012 → chưa biết đều giữ 1 ải đã qua, 2 lượt, revision chương 333e219c và đội quái d89d97ef. FK và integrity đạt ở từng lần. Phần kiểm sao dùng dữ liệu tổng hợp.
- Đã cập nhật bằng chứng copy-pass. Giữ trạng thái công khai của 3.538 ID. Dùng lại StageSweep vì client không đổi. Chưa ký, chạy MSI hay thay host chính. Tiếp theo kiểm quy tắc nạp lượt có thời hạn cho ải đã mở trên DB thử, tránh tự cấp lại lượt khi thiếu nguồn.

## IX.5, XII.1, XII.10, A3–A5 · 17/12/2026 · Lượt ngày theo giờ server

- PARTIAL. Migration 016 không backfill. Nhân vật mới có catalog được gắn lịch UTC+8. Xem ải không ghi lượt. Ghi thắng cùng ngày mới trừ phí. Hết ngày giữ sao, chặn trận cũ và chống trừ lại. Client bỏ số lượt cũ trên popup, chỉ hiển thị lại sau phản hồi cùng revision.
- Build/Tests/20261216-194029257 qua 105/105, 0 lỗi và cảnh báo .NET, LuaParity đạt. 8 ca LuaJIT so TimeManager và CopyData. Thử lỗi ví khi qua ngày, gửi lại, hết lượt, lịch lùi và bỏ cách nhiều ngày. HTTP 5149 trên bản sao trước migration cho 401/404 và tạo lại cùng nhân vật đúng 1 lần. So SQL giữ nguyên dòng cũ ở 9 bảng, FK và integrity hai DB đạt. Host đã dừng.
- StageDay-unsigned.apk qua 6.009 CRC, 127 module, 96 layout và 72 hợp đồng widget. Hai dòng bằng chứng cập nhật, 3.538 trạng thái công khai giữ nguyên. Còn 23 layout chờ, ba atlas chưa đọc, Java 8, thiếu dữ liệu thật, ký và nghiệm thu Cocos. Không thay host chính.
- Tiếp theo dựng gói sạch từ commit có migration 016 và kiểm khởi động, backup, phục hồi trên runtime tách riêng.

## A5–A6 · 17/12/2026 · Gói sạch và kiểm cấu trúc SQLite

- PARTIAL. Git archive 3babcb3 dựng gói độc lập trên 5150. Đã kiểm 60 checksum, 6.009 CRC, khởi tạo DB mới, tạo nhân vật, lưu chủ tướng, sao lưu, khôi phục và đăng nhập lại. So HTTP sau phục hồi trùng UID, revision, ví, tướng và 6 ô. Chưa có catalog campaign thật nên không cấp lịch lượt. Hai host thử đã dừng.
- Bổ sung dấu SHA-256 cấu trúc và phiên bản account, player, asset cho build, sao lưu, khôi phục và host Standalone. Cùng V4 vẫn từ chối thay đổi DDL. Python kiểm 4 sai lệch với checksum tệp hợp lệ và từ chối ghi đè Runtime. Build/Tests/20261216-194930835 qua 106/106 .NET, không lỗi hoặc cảnh báo, đã dừng 5152. Cập nhật bằng chứng formation-read, không đổi mức nghiệm thu công khai.
- Tiếp theo xác nhận chéo bản build mới có dấu cấu trúc, thử chặn trước migration và phục hồi gói riêng. Chưa ký APK, chưa chạy MSI hay host chính.

## A5–A6 · 17/12/2026 · Xác nhận phục hồi Standalone

- PARTIAL. Release/Local-3b04e8d từ Git archive sạch trên loopback 5153. 60 checksum và 6.009 CRC đạt. Build/Tests/clean-3b04e8d/roundtrip-0231ff28 lưu ca khởi tạo và phục hồi ở hai runtime tách biệt. Sau đăng nhập lại khớp UID, ví, roster và sáu ô. Bản sao V4 thêm bảng bị từ chối trước migration, hash DB giữ nguyên và backup không phát hành manifest.
- Đã dừng host thử. 3.538 ID giữ trạng thái công khai. Còn 23 layout chờ, 3 atlas chưa đọc, cảnh báo Java 8, APK chưa ký và chưa thử native. Không thay host chính. Tiếp theo kiểm quyết toán EXP tướng và tương thích revision khi đổi catalog.

## IX.5, XII.7, A3.2 · 17/12/2026 · Phương án nguyên liệu EXP

- PARTIAL. Thêm alternativeCosts có thứ tự trong catalog hero_exp. Không thay đổi schema. Chặn thay ngưỡng EXP đã lưu. Client đối chiếu đúng instance, template và báo giá. Server tính lại trong transaction và từ chối tự chuyển phí. Không giả định thứ tự exp_item là thứ tự trả phí.
- Build/Tests/20261216-195940281 đạt 107/107 .NET, 0 lỗi và cảnh báo, LuaParity đạt. Build/HudGate/hero-payments-jvm-82a1d033 thử JVM, HTTP 5155 và SQLite trên fixture qua ba lần khởi động. Ba lựa chọn sai bị từ chối, hai lần gửi cùng lệnh cho đúng một dòng cộng 20 EXP. Sau khởi động lại tướng đạt cấp 2, hai stack còn 1 và 1, FK và integrity đạt. Host thử đã dừng.
- HeroPayments-unsigned.apk qua 6.009 CRC, 127 module, 96 layout và 72 hợp đồng widget. Một dòng bằng chứng đổi trong 3.538 ID. Chưa ký, chưa thử MSI. Còn 23 layout chờ, 3 atlas và cảnh báo Java 8. Chưa có định mức gốc. Tiếp theo đối chiếu dữ liệu có thể kiểm chứng của chiêu mộ, giữ khóa trừ phí và phát thưởng nếu chưa đủ dữ liệu.

## IX.5, XII.8, A3–A5 · 17/12/2026 · Bộ đếm chiêu mộ

- PARTIAL. Chỉ đọc các ID công khai trong raffle và vip. Bổ sung bản chiếu số Dev, import có revision, migration 017, GET recruitment theo chủ sở hữu. Không backfill, không rút tướng. Bộ đếm và định mức đều là fixture. Mốc hiển thị không xác định giải thưởng.
- 3/3 test trọng tâm, 108/108 .NET và LuaParity tại Build/Tests/20261216-201005251, 0 lỗi và cảnh báo .NET. 15/15 test content. Build/HudGate/recruitment-http-56bf709a trên 5157 đã kiểm 401, 404, thiếu bộ đếm, đọc có dữ liệu và đọc lại sau restart. Bản sao V4-016 còn đủ các dòng cũ tại 5 bảng sau migration, integrity và FK đạt. Hai host thử đã dừng.
- RecruitmentRead-unsigned.apk qua 6.010 CRC, 96 layout, 127 module, 72 hợp đồng widget và 10 ca LuaJIT dùng cùng dữ liệu với C#. 3.538 ID chỉ cập nhật operation:recruit. Còn 23 layout chờ, 3 atlas chưa đọc, Java 8. Chưa nghiệm thu native, chưa triển khai host chính. Tiếp theo kiểm bản phát hành sạch có migration 017 và khôi phục trong môi trường tách biệt.

## A5–A6 · 17/12/2026 · Standalone V4-017 và đường lui V4-016

- PARTIAL. Release/Local-e8183f6 từ Git archive sạch, cổng 5158. SHA-256 deployment.json b1716d43dba93c14940b647748b0a7d4f583c2ce6443752c9d36465e5fd82ed0. 60 checksum, 6.010 CRC. Build/Tests/clean-e8183f6/roundtrip-e151dd71 khởi tạo, backup, khôi phục vào thư mục mới rồi đăng nhập lại, khớp UID, ví, roster và 6 ô. Thiếu catalog chiêu mộ trả 503. Không cấp lượt. Cấu trúc sai bị chặn trước migration và backup, không đổi SHA-256 DB.
- upgrade-af312e73 từ bản sao thử của 3b04e8d. Khôi phục trực tiếp khác gói bị từ chối. Migration trên bản sao với binary đích qua 5159, so sánh hai chiều 35 bảng player và 25 bảng config, hai bảng mới rỗng, FK và integrity đạt. Gói mới và bản rollback khởi động độc lập trên 5158 và 5153, đều đã dừng. Ma trận giữ nguyên trạng thái 3.538 ID. Chưa ký, mở MSI hay thay host chính.
- Tiếp theo kiểm phí hiển thị chiêu mộ theo số dư của chính nhân vật và điều kiện lần đầu. Giữ chặn thanh toán, không coi mốc hiển thị là tỷ lệ hay cam kết thưởng.

## XII.2, XII.8, A3 · 17/12/2026 · Phí hiển thị chiêu mộ

- PARTIAL. Reader Dev chỉ nhận vật phẩm có dạng đã biết. C# kiểm template, ưu tiên vật phẩm thường rồi mới xét vé. Đọc stack và lô đúng chủ trong cùng snapshot. Giá ưu đãi lần đầu chỉ là phương án có điều kiện. Thay giá không làm mất revision bộ đếm. Không có API rút, thanh toán hoặc cấp thưởng.
- 3/3 test trọng tâm, 109/109 .NET và LuaParity tại Build/Tests/20261216-202143709. 0 lỗi và cảnh báo .NET. 10 ca đồng hồ, 6 ca phí LuaJIT. HTTP 5161 tại Build/HudGate/recruitment-price-http-852bc33c khớp phí vật phẩm và vé theo điều kiện trước và sau restart. FK và integrity đạt. Host thử đã dừng.
- RecruitmentPrice-unsigned.apk qua 6.010 CRC, 96 layout, 72 hợp đồng widget và 127 module. Đổi bằng chứng 2/3.538 ID, chỉ recruit-multi đổi trạng thái công khai. Bản thử này mới hơn Standalone e8183f6. Còn cảnh báo Java 8, ba atlas và 23 layout chờ. Chưa ký hoặc thử MSI. Tiếp theo kiểm đường jiuguan và phụ thuộc UI_recruit_main, nối đọc qua Java nếu đủ điều kiện hiển thị.

## IX.5, XII.8, A2 · 17/12/2026 · Liên kết frame còn thiếu

- PARTIAL. Bổ sung lookup --atlas-gaps vào công cụ hiện có. Từ 605 tham chiếu chưa khớp trên 315 layout, xác định 93 liên kết tới 68 frame khác nhau thuộc 55 layout. Cả 93 liên kết đều trỏ đến texture còn đóng gói. Còn 512 tham chiếu chưa xác định. SHA-256 index giữ nguyên. Kết quả riêng trong Build/HudGate/frame-gaps-e57618f.local.json. 16/16 test content đạt.
- UI_recruit_main có ba frame đúng tọa độ trong recuit.plist. recuit.pvr.ccz và big_bg_choujiang.jpg còn đóng gói. Không nâng mức UI_READY. Ma trận chỉ thay bằng chứng của raffleMainPanel trên 3.538 ID.
- Đã đối chiếu FuncMenuProxy, FuncMenu và HUD. Nút chouka ở nhóm 4 mở nhóm 10 gồm jiuguan và hongjiang. Bước tiếp theo xử lý menu con độc lập với panel còn thiếu, giữ nguyên điều kiện node 83. Không dùng ảnh thay thế.

## IX.5, XII.8 · 17/12/2026 · Điều hướng chiêu mộ trên HUD chính

- PARTIAL. Dùng FuncMenuProxy nhóm 4 và 10, MainMenuProxy xét openLv riêng mỗi lần và FuncMenu mở menu con. Dưới cấp 50 đi thẳng tới thông báo của đường 42. Từ cấp 50 hiện hai nút, đường 109 còn kiểm node 83. Làm mới cả khi tập node đổi ở cùng cấp. Chưa có trạng thái chấm đỏ, panel và thao tác rút.
- RecruitmentMenu-unsigned.apk tại Build/HudGate, cổng thử 5162. Qua 6.013 CRC, 129 module, 96 layout và 72 hợp đồng widget. LuaJIT thử cấp 49/50, Back, chạm ngoài, bấm lặp, callback cũ và cập nhật node. Ba snapshot HTTP cấp 1/79/80 đối chiếu 281 node mỗi bản. 4/3.538 ID đổi bằng chứng. 23 layout và ba atlas vẫn chờ. Chưa ký hoặc kiểm MSI.
- Tiếp theo nối dữ liệu chỉ đọc từ C# vào đường 42 qua Java. Không suy luận lượt, phí hoặc thưởng từ dữ liệu chưa xác minh.

## IX.5, XII.8, XII.13 · 17/12/2026 · Đọc trạng thái chiêu mộ từ HUD

- PARTIAL. Đường 42 dùng GET đã xác thực. Chuyển revision 64 bit thành chuỗi trước khi đưa qua Lua. Xóa kết quả sau một lần đọc, khi có yêu cầu mới và khi đăng xuất. Thông báo có sẵn phân biệt miễn phí, chờ, hồi lượt, hết lượt, lệch đồng hồ, đổi cấu hình và thiếu bộ đếm. Không gửi giao dịch. Không thay panel gốc.
- RecruitmentBridge-unsigned.apk kiểm 6.014 CRC, 129 module, 96 layout và 72 hợp đồng widget. Còn cảnh báo Java 8 và ba atlas. LuaJIT thử phản hồi lỗi, lặp ID, cờ rút trái hợp đồng và thiếu dữ liệu. Java → HTTP → SQLite fixture tại Build/HudGate/recruitment-bridge-http-9538c71c cổng 5163 kiểm khách, chủ sở hữu, bận, đăng xuất, refresh, revision 9007199254740993 trước/sau restart. FK và integrity đạt. Host thử đã dừng. 2/3.538 mục cập nhật trong ma trận. Chưa chạy MSI, chưa có dữ liệu rút thật.
- Tiếp theo kiểm vòng đời revision catalog, xác thực đầu vào chiêu mộ và bảo toàn dữ liệu qua thay đổi cấu hình.

## XII.8, A3.2, A4.1 · 17/12/2026 · Kiểm tra revision chiêu mộ

- PARTIAL. Kiểm đúng kiểu, tên trường, mã nguồn cấu hình và hash. Chặn kích hoạt lại bản lưu không khớp trong transaction. 4/4 test trọng tâm và 110/110 .NET, 0 lỗi/cảnh báo, parity LuaJIT tại Build/Tests/20261216-204401659. Bằng chứng cục bộ của 2 thao tác thay đổi, giữ trạng thái công khai của 3.538 ID.
- HTTP 5165 trên bản sao fixture tại Build/HudGate/recruitment-drift-53bd5c1a trả 200, 503, 200 trước khi đổi nội dung, sau khi đổi và sau khôi phục. Fixture cũ dùng revision tổng hợp bị từ chối đúng. Java → HTTP → SQLite dùng fixture có hash thật tại recruitment-policy-jvm-4050e422 qua restart trên 5166. Không mất bản ghi cũ, FK và integrity đạt, đã dừng host thử.
- Tiếp theo đóng gói sạch từ commit có HUD và kiểm revision. Chưa đổi schema, dữ liệu thật hoặc host chính.

## A5–A6, XII.13 · 17/12/2026 · Kiểm tra bản sao theo nội dung catalog

- PARTIAL. Release/Local-f6e633b từ Git archive sạch, 5167, deployment SHA-256 4b47042d05bf72c203894e2fd11e969259120dc4596dbf2fe34c7b592cd87a12. 60 checksum, 6.014 CRC, 5.996 nguồn Lua và tài nguyên trùng APK thử. Build/Tests/clean-f6e633b/roundtrip-68c69a3b tạo nhân vật, đổi vị trí, đăng nhập sau khôi phục, khớp UID, ví, roster và sáu ô. Không tự cấp lượt. Hai tiến trình đã dừng.
- Source mới kiểm SHA-256 seed, schema và nội dung catalog trên bản sao trước khi công bố backup hoặc khôi phục. 17/17 Python. Thử riêng tại catalog-pair-02e5720d trên cặp DB test trên. Sửa cấp node 83 trong bản sao giữ nguyên revision bị chặn và không tạo đích dở dang. So sánh hai chiều 36 bảng người chơi, 26 bảng config đạt. Chỉ đổi bằng chứng cục bộ formation-read, không thay trạng thái gameplay.
- Gói f6e633b chưa chứa logic backup mới. Bước tiếp theo build lại từ checkpoint và thử bằng launcher đi kèm gói. Chưa ký, chưa thao tác MSI và host chính.

## IX.5, XII.1–10, A3 · 17/12/2026 · Dev V4, MSI và tiến trình

- PARTIAL · Tiếp nối ef5cfd1, không đổi Master Goal. Build/MSI/V4-ef5cfd1/Dev-campaign-03.apk ký v2/v3. SHA-256 cài trên MSI 4fef57441c7383c093e81393af26107788b818cea09f154ac55889cf66a6a6cd. 6.226 CRC. Sửa model PVR.CCZ, màu viền và ánh xạ ScrollView. Đã đi từ đăng nhập đến sảnh, chọn chương 1001, mở Quân Hoàng Cân 1, Bố Trận và lưu lại. Ảnh 30-chapter, 31-stage, 32-lineup, 33-save, 34-after-restart. Túi và trang bị trống, chọn chủ tướng và khóa đồ cấp 7 đã xem trên bản trước. Không xác nhận giao dịch khi có đồ.
- CONFIG-01 PARTIAL · Reader Dev 1.4.4199, requests-03. SHA-256 gốc 9d35995c003e880688542370825cb355c1262326bc6be81f342392ce11c26fc5, bản nhập 45ce91a5c973a9a5971823ee9b7e9dadcf20ce6eff193005100dd5accd38465b. 15 nhóm, 375 chương, 2.736 ải, 11 đối thủ cho 5 ải chương 1001. Không coi kỹ năng 41 là đủ chiến đấu. Đã sửa ID quái 64 bit. Không kích hoạt quyền rút, rơi đồ hay thưởng tự động.
- Level và Feature Unlock PARTIAL · EXP nhân vật và biên nhận Int64. LuaJIT đối chiếu C# 2.754 lần cho template 1, 2 trên đường đã xuất, trong đó 240 lần vượt Int32. 790 kiểm tra biên theo cấp của 270 node, loại 11 node theo ải. Điều kiện nhiệm vụ chưa biết bị chặn khi nhập. Kiểm hash trước khi dùng ngưỡng giao dịch và kích hoạt lại. Chỉ cấp 1 đã kiểm trên MSI. Không tạo EXP, thể lực hay chiến thắng.
- Bản thử 5169 đã sao lưu pre-r3 và before-level. Sau restart, HTTP và SQLite cùng revision 3, cấp 1, EXP 0, 20 node theo cấp, ô chính 1, ô chiến đấu 6. Kiểm FK và integrity đạt. Bản bổ sung chặn điều kiện nhiệm vụ đã thử trên bản sao cặp DB qua 5170, đăng nhập và tải lại đúng, đã dừng. 5169 còn chạy server-progress vì MSI đang có người thao tác. Chưa thay host chính. Regression 111/111 .NET, 0 lỗi và cảnh báo, Build/Tests/20261216-212916995. LuaParity tại 20261216-212248729 và native-lua-03.log. Không đánh đồng kiểm tự động với nghiệm thu native.
- Tiếp theo khi MSI rảnh chuyển 5169 sang server-unlock sau backup, kiểm kéo đổi vị trí, đăng nhập lại và đường quay về ải. Kiểm mốc mở khóa bằng tiến trình hợp lệ. Theo dõi LV-01/02, UNLOCK-01/02, ATTR-01, FORM-01/02, PVE-01 trong OfflineReference. Thiếu nguồn lực chiến đầy đủ, quà lên cấp, bước hướng dẫn 10601, lưới PvE, chỉ số trận, thưởng và thua. Chưa có RESEARCH_FINDINGS.md. Gói phát hành sạch vẫn chờ thử lại sau gameplay.

## IX.5, XII, A3 · 17/12/2026 · Dev 06, bố trận và ngoại hình

- PARTIAL · Tiếp tục 1436b0e. Build/MSI/V4-ef5cfd1/Dev-appearance-06.apk b986ffa1dd4ec36a92a6ad388537d8aa4b1000fc4c55c94014d82abdf2b5ff87. Đã ký v2/v3, kiểm SHA-256 bản cài, 6.243 CRC, 98 layout, 74 hợp đồng widget, 131 module. Xem native-lua-06-wsl.log. Có cảnh báo Java 8 và API cũ. Dùng server-unlock thử 5169, không thay host chính.
- MSI-01 · Đã mở Đội Hình và chi tiết tướng, sửa nhãn sát số. Bồi Dưỡng cấp 1 tránh mở khung trống, Trang Bị mở ba nút và báo khóa cấp 7 cho Trang Bị Nhanh. Giữ điều kiện hiển thị Thời Trang và Trân Phẩm, chưa có quyền sở hữu đồng bộ. Xem ảnh 43–46 và 50–55. Chưa nghiệm thu nhánh mở rộng cấp cao, trang bị có đồ, âm thanh hoặc nhiều tỷ lệ.
- FORM-02 · Ảnh 57–64 và 68. Quân Hoàng Cân 1 mở Bố Trận, kéo ô 6 sang 5, chỉ ghi khi Back. Revision 3 → 4, main vẫn 1, cấp 1 EXP 0. Về đúng popup 99/99 và đăng nhập lại sau khi khởi động lại app giữ ô 5. SQLite hai DB thử integrity ok, không lỗi khóa ngoại. Không xác nhận thắng, nhận thưởng hay khôi phục sau restart server ở bản này.
- CONFIG-01 PARTIAL · appearance/r06, SHA-256 reader 8c230eca5cd027a5639419c1228b532507a386e17b7fc660cb492d5b137457a8. 26 bảng trùng bản 05, thêm 814 thiên phú. Đã giữ nguyên 20.874 dòng catalog và bổ sung 1.268 dòng bằng chứng tại C:/GameAnalysis/OfflineReference. Xem APPEARANCE_SYSTEMS.md, ATTRIBUTE_SOURCES.md, RESEARCH_REQUESTS.md và parity.log. 4.243 ca so LuaJIT với phép tính độc lập, chưa đối chiếu Attribute Engine C# đầy đủ. Chỉ dữ liệu nội bộ.
- Tiếp theo · APPEAR-01–03. Tách mặc định theo init_quality và sex khỏi quyền sở hữu, dùng snapshot theo revision cho ngoại hình và thuộc tính, xác minh lại thời hạn, cờ skin mới và condition gift. Còn 79 bộ model và 263 bộ hiệu ứng chưa đủ trong APK Dev theo tập đã tra. Kiểm menu trước, tại và sau mốc bằng tài khoản thử hợp lệ. Cải trang, vũ khí thời trang, ghép mảnh riêng và đường chạy buff 42 chưa đủ bằng chứng.

## IX.5, XII, A3 · 17/12/2026 · Dev 10, ngoại hình mặc định và lịch Bố Trận

- PARTIAL · Từ 2873616. Chỉ Testing 5170, server-appearance-guard, DB sao lưu online riêng tại Build/MSI/V4-ef5cfd1/appearance/r07. Host SHA-256 de4b337962b24bed922f41f0577e3a538c311941b24caf70cc9ac1eecb6199a2. Không đổi host chính hoặc DB vận hành. Config thử dùng requests-03/profile.json và appearance/r07/reviewed.json. Giữ 19 revision trước, thêm default_fashion 127ae1198d6d9c7ffd1477542825081abc648655d93c16e0bf48fd22ed50dc5d. Kiểm integrity và foreign key hai DB đạt.
- APK-01 · Dev-appearance-10.apk be95a9c474bd5b61b03449d4a26a83df96241193a54b427de0fdf0c3b67b11f9. Ký v2/v3, hash bản cài trùng. Java 8 và API cũ có cảnh báo. LuaJIT kiểm 98 layout, 74 hợp đồng widget, 131 module, 6.243 CRC. .NET Release 0 lỗi, 0 cảnh báo. 111 test đạt cùng Lua parity, Python 17 đạt. Xem native-lua-10-wsl.log, appearance/r07/regression-guard.log và appearance/r10/python-tests.log.
- MSI-01 · Ảnh 110–128. Đăng nhập, chủ tướng nữ cấp 1, avatar sảnh và hồ sơ, menu trang bị mở rồi đóng, chi tiết, ba tab khung và xem trước VIP3 khóa. Chưa cấp quyền. Thời Trang còn báo chưa đồng bộ. Ảnh 81–86 cho thấy lỗi lịch ô bị mất khi khởi động với profile thiếu arrangement và kết quả khôi phục. Server từ chối hạ cấu hình thiếu lịch, client yêu cầu snapshot mới khi thiếu. Dev 09 kiểm ô 5 → 6 qua restart server và đăng nhập lại. Dev 10 kéo 6 → 5, trước Back còn revision 5, sau Back revision 6, main 1, mở lại đúng. API hồ sơ và snapshot khớp DB. Xem appearance/r10/profile-safe.json. Chưa xác nhận nhánh nhiều tướng, mốc cao và giao dịch mặc, tháo.
- CONFIG-01 · Reader r10 SHA-256 5b5abc0865c086ca8e4fa1892a5640048e49bc8241ce2f2b478a380a5a4713ee. 31 bảng, 18.919 dòng theo trường chọn. Công cụ default-fashion tạo lại 20 cặp khớp SQLite. LuaJIT đối chiếu 508 bảng biến thể, 3.736 lựa chọn hình. Đã bổ sung 311 dòng minh chứng vào các cột mới của ITEM_MASTER_CATALOG.csv, giữ nguyên toàn bộ giá trị trước. Đọc APPEARANCE_SYSTEMS.md, ATTRIBUTE_SOURCES.md và RESEARCH_REQUESTS.md trong C:/GameAnalysis/OfflineReference. Không nhập dữ liệu này thành quà, vật phẩm hoặc công thức chiến đấu.
- Tiếp theo · APPEAR-01–05. Làm rõ vòng đời quyền, ô thuộc tính, thời hạn, danh hiệu, skin và các bộ lọc cộng dồn. Kiểm 903 → 5904, 3 model nữ còn vướng, 441 tranh đứng chưa đủ bộ trong Dev, nền 1605 và 412 tên hiệu ứng chưa thấy bộ tương ứng trong ZIP. Tách cải trang, vũ khí thời trang và buff 42. Tiếp tục kiểm UI theo tiến trình, đặc biệt các nút kỹ năng còn trống, lực chiến và nhãn ngôn ngữ lẫn trong HUD. Chưa có nghiệm thu toàn phần.

## Checkpoint IX.5, XII, A3 · Dev 13 · 17/12/2026 · PARTIAL

- MSI-01 · Cấp 1 vào Đội Hình → Thời Trang, chọn mẫu, cuộn, kiểm Cách nhận, đóng và mở lại. Dùng FashionPanel, FashionItem và khởi tạo FashionProxy từ Lua cung cấp. Node 67, 186 và hình theo hồ sơ. Không gửi RPC ngoài. Đã sửa lỗi chung getUIByName trả thừa tham số vào zOrder gây lỗi tên động, kèm kiểm thử hàm trong APK. Cũng giới hạn giá trị trả về khi nạp model và hoạt ảnh chờ.
- APK-01 · Build/MSI/V4-ef5cfd1/Dev-appearance-13.apk SHA-256 a39ad735c47badaeca95e4e96e52610dd80b609dd6397675281d5a7c84bf863a. Xác nhận ký v2/v3, package Dev, hash cài trên MSI và 7 tệp Lua khớp. LuaJIT và kiểm gói native-lua-13-wsl.log đạt 100 layout, 74 hợp đồng widget, 134 controller và 7.650 mục CRC. Ảnh 145–146 trước sửa, 154–163 sau sửa ở 1600×900. 155 và 162 giữ bộ 1. 156, 157 và 160 có hình và tên động khác nhau. 158 báo chưa hỗ trợ nhận. Handle giọng 1006 không chứng minh âm thanh nghe đúng.
- Server Testing 5170 và schema V4 giữ nguyên. Kết quả appearance/r12/profile-safe.json trùng r10 sau khi xem, template 2 cấp 1 revision 6, ô chính 1 và ô chiến đấu 5. Hai SQLite r07 integrity_check ok, không lỗi khóa ngoại. Không ghi quyền hay cộng chỉ số. Ma trận ghi PREVIEW_ONLY cho Thời Trang. Các màn từng kiểm trên Dev 10 giữ bằng chứng riêng theo hash.
- CONFIG-01 · Reader r12 SHA-256 91889f3891ad6fc6a496724c40671aa63c12c4a87ca694fa0c4d0431c4297be0. Khớp 31 bảng r10, thêm hệ số trần và 253 ID giọng. 33 bảng, 19.173 dòng đã lọc. 80 bộ tên động, 165 MP3 có file khớp. Đã cập nhật 132 dòng ngoại hình trong catalog dùng chung bằng 5 cột bổ sung. LuaJIT cô lập kiểm 230 cấp, 1.107 ca popup Trùng Sinh, 4 tổ hợp hết hạn và 32 tổ hợp kiểm yêu cầu đổi hình hoặc thuộc tính. Xem appearance/r11/lifecycle.log và C:/GameAnalysis/OfflineReference.
- Tiếp theo · APPEAR-01–07. Chưa có xác nhận quyền nhận, mặc, hoàn trả, gia hạn, trùng và thay đổi lực chiến. Cần xác minh trần cấp với level_limit, điều kiện Minh Giám, tranh đứng, khung phẩm, 49 model và 86 ID âm thanh chưa khớp. Chưa có thanh tài nguyên đầy đủ trên Thời Trang. Vẫn thiếu luồng ngoại hình tướng, danh hiệu và buff chiến đấu. Không thay host chính, không migration DB thật.

## Checkpoint IX.5, XII, A3 · Dev 14 · PARTIAL

- 0d52099 · C# V4, migration 018, cấu hình wardrobe cb4de7e0. Tách quyền còn hạn, hình đang dùng và ô thuộc tính. GET profile và snapshot dùng chung quy tắc node 67. PUT profile/fashion kiểm chủ sở hữu, revision, hạn và retry trong transaction. Sửa thiếu route Dev. Chỉ cho phép chọn hình. Quyền do settlement nội bộ và thao tác đổi bộ khác mới được thử bằng fixture cô lập.
- APK-01 · Dev-appearance-14.apk SHA-256 0676c575ae5e7dc74dc09e750d754468e779c6cb49bd238f069ec4e07b48797d. MSI-01 · cấp 1, mẫu 2. Hai nhãn trên bộ 1, xem bộ 122, Cách nhận báo chưa đồng bộ, Back về Đội Hình rồi về sảnh. Sau restart 5172 vào lại vẫn bộ 1. Xem Build/MSI/V4-ef5cfd1/164–177, appearance/r14/wardrobe.log và profile-safe.json. Server giữ revision 6, ô chính 1, ô chiến đấu 5. Chọn lại 1 không ghi, 122 thiếu quyền, sai catalog và ô thuộc tính đều bị từ chối. Kiểm SQLite cả hai DB ok, không lỗi FK. 20 revision trước giữ nguyên, thêm một nhóm.
- Release 0 lỗi, 0 cảnh báo. regression-14c.log 31 battle, 12 unit, 2 integration, 67 regression. 18 ca content và LuaJIT trong native-lua-14-wsl.log. Không dùng kiểm CRC làm chứng cứ UI hoàn chỉnh. 3.538 ID ma trận giữ nguyên.
- Tiếp theo · Tách kiểm điều kiện Cường Hóa và Trùng Sinh khỏi trạng thái chưa hỗ trợ. Bổ sung quan hệ vật liệu với sự kiện, điều kiện đặt ô và thiên phú Minh Giám. Chưa chứng minh cấp/mặc bộ khác trên MSI, đổi thuộc tính, nâng, trùng, FC, ảnh hưởng chiến đấu hoặc nhân vật cấp cao. Giữ host chính và DB thật nguyên trạng.

## Checkpoint IX.5, XII, A3 · Dev 15 · PARTIAL

- APK-01 · Build/MSI/V4-ef5cfd1/Dev-appearance-15.apk SHA-256 da9d1a569a95185a98e26ae39d62ab967425ef77c964dc341938e61e4dab602c. Chữ ký v2/v3, chứng thư trùng Dev 14, khớp package, hash sau cài và 6 script nguồn. Kiểm LuaJIT cùng 100 layout, 74 hợp đồng widget, 134 controller, 7.651 mục CRC trong native-lua-15-wsl.log. Java báo 3 cảnh báo tùy chọn Java 8 cũ. Dùng lại binary 0d52099 đã kiểm trên 5172. Không đổi schema, host chính hoặc DB thật.
- MSI-01 · Mở và thu menu Thêm, vào Đội Hình, mở Thời Trang. Bộ mặc định không cường hóa được, trang phục đang mặc không thể trùng sinh. Đã nối kiểm tra và thông báo Lua gốc thay cho thông báo chung. Bấm vùng Trùng Sinh cũ khi đang xem thử 122 không kích hoạt lại. Quay về mẫu 2, cấp 1, revision 6. SQLite không phát sinh quyền hay lựa chọn. Ảnh 178 trước sửa, 183–192 sau sửa và appearance/r15/wardrobe.log. Tiêu đề popup vẫn là Đội hình. Thiếu biểu tượng kỹ năng, một số nhãn, chức năng dành cho bộ khác và bằng chứng ở cấp cao.
- CONFIG-01 · Reader r15 2984e0772c54cf9d9b04c64d074731f9fb2965a2cdee145b15f84540abea181f. 34 bảng, 19.194 dòng. Giữ dữ liệu r12, thêm trường và 18 ID thiên phú, 3 nhóm chế tạo. Công thức 29701 không nằm trong danh sách hiện tại. Không cấp vật phẩm. LuaJIT đối chiếu 10.240 mặt nạ, 12.276 cặp phẩm, 7 ca lọc, 5 lần chuyển tab, 6 phép chiếu số vật liệu. Xem appearance/r15/brightbook.log và gates.log. Chưa chứng minh quyền thực, FC hoặc sát thương.
- Cập nhật ITEM_MASTER_CATALOG.csv trong C:/GameAnalysis/OfflineReference, giữ từng giá trị của 66 cột cũ trên 20.874 dòng, thêm 5 cột với 1.291 dòng có dữ liệu, đối chiếu 1.527 liên kết ứng viên. Chi tiết ở APPEARANCE_SYSTEMS.md, ATTRIBUTE_SOURCES.md và APPEAR-08–10. Chỉ giữ bản tổng hợp trên máy.
- Khắc phục thiếu liên kết từ thư mục Lua sang ma trận cho 233 module. Kiểm 3.538 ID không đổi. Thời Trang 2/15 layout trong Dev, Minh Giám 0/11, Skin 0/20. Không nâng trạng thái tích hợp. Tiếp theo kiểm loader và 4 layout còn vướng của Minh Giám, đối chiếu ô đã chiếm, chấm đỏ của bộ 112, đường nhận và đổi ngoại hình có quyền. Chưa nghiệm thu giao dịch nâng, trả lại, danh hiệu, cải trang, vũ khí thời trang và biến thân trong trận.

## 17/12/2026 · Dev 20 · IX.5, XII, APK-01, MSI-01, CONFIG-01 · PARTIAL

- 452bd46 · Server thử 5172, artifact server-bright16, V4 migration 019. Sao lưu SQLite r14 sang appearance/r16 bằng backup API. Giữ r14 để rollback, không đổi 5104 hoặc dữ liệu vận hành. Profile và snapshot cùng trả mảng Minh Giám rỗng hợp lệ ở cấp 1, revision 6, ô chính 1, ô chiến đấu 5. 23 dòng catalog_revisions không đổi. Sau kiểm thử chỉ bảng sessions khác trong các bảng người chơi cũ. Integrity và FK đạt trên cả hai file. Build Release sạch, 112/112 test .NET. Kiểm quyền và ô đã gắn bằng fixture, chưa kiểm giao dịch có tài nguyên thực.
- 9032ea0 · Build/MSI/V4-ef5cfd1/Dev-appearance-20.apk SHA-256 bf3c3a926f2729d4ceb775802e44f858d14ac111260349b1a5c6feac4a8fbefd. V2/V3 cùng chứng thư Dev, khớp file cài trên MSI và 8 script nguồn. LuaJIT, 112 layout, 86 hợp đồng widget, 156 controller và 8.109 mục CRC, không trùng đường dẫn. 3 cảnh báo tùy chọn Java 8. Xem native-lua-20-wsl.log, appearance/r16/{build-16.log,regression-16.log,profile-safe.json,msi20-21719.log}.
- Nhân vật cấp 1 mở Minh Giám từ Thời Trang trên client chính. Ảnh 273–286. Đối chiếu số ô và đường từng trang với r15, 12/12 trang, 93 ô, 81 đường. Đổi tab, lọc, chạm xem thuộc tính, xem trạng thái không có thiên phú, hướng dẫn 92, kéo cuộn, chạm ngoài, Back, mở lại đúng trang 1. Chấm đỏ lần đầu đã tắt sau mở và đăng nhập lại. Dùng shader gốc thay setBright cho đường khóa và các adapter cùng lỗi. Bố Trận chưa mở Trận Pháp ở cấp 1, chưa thử hướng dẫn 34. Không đánh dấu toàn bộ UI_READY.
- Ảnh 260–261 trước và 268–271 sau sửa Hoạt Động. Khi thiếu config, giữ tab và banner Quà Cấp, bấm lại để đọc, không có quà hay chấm đỏ giả. Tiêu đề Hoạt Động còn sát nút Back. Phó bản hiển thị bản đồ ở Dev 19. 287–289 Dev 20 mở và thu 9 mục Thêm. FEATURE_MATRIX giữ đúng 3.538 ID. Layout dùng chung chỉ có bằng chứng đóng gói ở các module không thử.
- Shared research · ITEM_MASTER_CATALOG.csv giữ 20.874 dòng, thêm ba cột thành 74. 2.508 liên kết ứng viên từ bộ và ô tới đường. Hướng dẫn 92, đối chiếu hai dòng 6005 và 6013, danh mục hiệu ứng còn thiếu trong APPEARANCE_SYSTEMS.md, ATTRIBUTE_SOURCES.md và APPEAR-11. Không đưa dữ liệu thô vào repo.
- Tiếp theo · Kiểm nguồn cấp có biên nhận, đồng bộ mapping ô và phẩm với catalog server trước khi cho gắn hoặc tháo. Chưa cộng thuộc tính, thiên phú, FC và battle. Còn thiếu panjin, liujin, xuanjin, bg_xuanjin, hiển thị có quyền và cấp cao, thanh tài nguyên, một số chuỗi bản địa hóa và config quà cấp. Các hệ ngoại hình khác giữ phạm vi chưa xác minh ở checkpoint trước.

## 17/12/2026 · Dev 27 · IX.5, XII, APK-01, MSI-01, CONFIG-01 · PARTIAL

- 44b2342, 43fbe9c · Đổi STAND ↔ LIHUI ở sảnh và Đội Hình lưu theo nhân vật trên máy. Tướng dùng cùng lựa chọn, giữ nút riêng ẩn theo HeroDetailPanel. Thời Trang chuyển cục bộ, không mặc bộ đang xem. Đã sửa nhãn tên dọc bị xuống dòng giữa tên Latin. Thiếu bằng chứng nhiều tướng, giới tính khác, hiệu ứng phẩm, 49/264 cặp frame nhỏ và nền nam bộ 64. Chữ Trung trong main_plus2 là phần của ảnh gốc.
- 2282144, 323bfe7 · Server Testing 127.0.0.1:5172, server-book27. SQLite r21 → r27 dùng backup API, thêm bright_book_changes qua migration 020. 39 bảng người chơi cũ và 29 bảng config khớp trước thử, sau thử chỉ sessions khác. Integrity và FK đạt, 22 config active. Giữ r21 và server-book21 để rollback thử, không đổi host chính. Reader r15 SHA 2984e0772c54cf9d9b04c64d074731f9fb2965a2cdee145b15f84540abea181f. Wardrobe cb4de7e0, bright_book 62151811. C# và LuaJIT khớp 10.240 tổ hợp toán học. Không kết luận toàn bộ lực chiến hoặc trận đấu.
- PUT /api/local-dev/v1/profile/bright-book kiểm tài khoản, node 67 và 186, quyền vĩnh viễn, vị trí thuộc tính, phẩm, ô và revision. Gắn, tháo, thay, di chuyển, hoán đổi, retry và đọc lại được kiểm bằng fixture. HTTP riêng 5171 dùng config r15 từ chối 6 yêu cầu sai, không đổi revision, không ghi quyền, ô hoặc lịch sử. Đã dừng 5171. 113/113 .NET, 18/18 Python, LuaJIT đã thử hợp đồng kéo thả với widget kiểm thử. Chưa có bộ thật đủ điều kiện trên MSI. Chưa nghiệm thu thao tác ghi từ thiết bị.
- Build/MSI/V4-ef5cfd1/Dev-appearance-27.apk SHA-256 51a36741eb21a1ac56d270e8124aca428fb37cac47453228f98204761403b343. V2/V3 khớp chứng thư Dev và hash cài trực tiếp vào app cũ. 113 layout, 87 hợp đồng widget, 159 controller, 10.778 entry CRC. 3 cảnh báo tùy chọn Java 8. MSI cấp 1 ảnh 360–366 sảnh và Tướng, 367–369 Đội Hình và Thời Trang, 370–375 ô trống, tab, trang và lọc, 376–378 đồng bộ về sảnh, 379–382 Quà Cấp thiếu config, hướng dẫn 92 và trở về. Dev 26 ảnh 340–342 kiểm vuốt và chạm. 12 trang được đối chiếu dữ liệu khi mở, Dev 27 chạm trực tiếp trang 1 và 2. Bằng chứng native-lua-27-drop-wsl.log, appearance/r21/{regression27.log,content.log,parity.log}, appearance/r27/{msi27-26679.log,negative/result.json}. FEATURE_MATRIX giữ 3.538 ID.
- Tiếp theo · APPEAR-12 trong nghiên cứu chung. Tìm nguồn nhận vĩnh viễn có biên nhận và kiểm đóng mở, giữ trang, gắn, thay và tháo trên MSI khi có quyền thực. Kiểm thêm frame, hiệu ứng túi, popup thiên phú, nhiều tướng, FC và tác động chiến đấu. Không suy quyền từ preview. Chưa cấp vật phẩm hoặc thay dữ liệu vận hành.

## 17/12/2026 · Dev 30 · IX.5, XII, APK-01, MSI-01, CONFIG-01 · PARTIAL

- f863cb9, e4d8052, 9b68fa8. Cập nhật tại chỗ vn.trankyloan.the.localdev, chữ ký v2/v3 và SHA-256 sau cài khớp Dev-appearance-30.apk 97ac158e8209247307dade605376ec57fb2b997ab30b8963eddfc85904cd25dd. Bằng chứng cục bộ trong Build/MSI/V4-ef5cfd1. Máy chủ Testing 5172 dùng server-strength29 và bản sao SQLite appearance/r30 từ r27. Giữ r27 và binary cũ để quay lại, không thay host chính.
- 384–398 và 425–432 trên MSI 1600 × 900. Sảnh, Đội Hình và chi tiết Tướng theo cùng tùy chọn. Xem riêng bộ 122 ở hai dạng, chạm nhân vật mở 15 dòng thiên phú, cuộn và đóng. Mặc định không cường hóa được. 400–424 kiểm trực tiếp đủ 12 trang Minh Giám, tooltip, tab, mô tả dài, bộ lọc, hướng dẫn và Xem Thiên Phú khi trống. Chạm trong giữ bảng, ngoài đóng. Trở về vẫn đúng bộ xem thử. Đã để MSI ở sảnh. 8 bảng nhân vật và tài sản khớp trước/sau, integrity ok và FK sạch. Xem appearance/r30/msi30-reopen-28439.log và snapshot-comparison.json.
- GET/POST profile/fashion/strength. Đã đối chiếu 123 bộ × 299 bước từ r15, trần theo cấp, tiêu hao đá và bạc, đối chiếu revision, chống lặp và rollback trên fixture. 5171 Testing riêng từ chối 5 yêu cầu không hợp lệ, không ghi quyền hay biên nhận và đã dừng. Giữ 22 nhóm cấu hình cũ, thêm fashion_strength 2517d90d. Tệp nhập cục bộ appearance/r28/strength-reviewed.json SHA-256 9b56dba96fc577beb1e3d5316c8b2a5d46eb2a3c24eecb8721db1e8687dca362. 113/113 .NET, 19/19 Python. LuaJIT kiểm 116 layout, 90 hợp đồng widget, 163 controller và 10.788 entry CRC. Log appearance/r28/regression29.log, appearance/r29/{content.log,result.json}, native-lua-30-wsl.log.
- Còn APPEAR-12/13. Nhân vật thử chưa có bộ nhận hợp lệ ngoài mặc định. Chưa kiểm gắn/tháo hoặc nâng cấp có phí trên thiết bị. Chưa xác minh tự động, trùng sinh, thứ tự tiêu lô có hạn, tính lại bộ thuộc tính và hiệu ứng chiến đấu. Một số mô tả và tên trong dữ liệu còn tiếng Trung. Còn 49 cặp thiếu bằng chứng animation, thiếu nền 64 nam và hiệu ứng phẩm cao. Tiếp theo kiểm nguồn nhận vĩnh viễn và biên nhận, đóng/mở và đồng bộ sau giao dịch khi có dữ liệu hợp lệ.

## 17/12/2026 · Dev 36 · IX.5, XII, XV, APK-01, MSI-01, CONFIG-01 · PARTIAL

- 61ffb48, 1d022da, 860ee24, 5e3bd1d. Dev-appearance-36.apk SHA-256 b54e840b00de9af12fa0ce92e1286345419d1da5fcb883a7075c736f80ac36d8. Chữ ký v2/v3, chứng thư Dev và hash sau cập nhật tại chỗ đều khớp. Ảnh và log cục bộ tại Build/MSI/V4-ef5cfd1. Bản 34 từng lên màn xám khi đọc catalog, mở lại Dev thành công. Dev 36 vào trực tiếp. Dừng kiểm ở sảnh.
- Giữ r30 và r32 cấp 1. Fixture r33 nâng cấp 230 và 3.118.388.695 EXP theo hero_exp 5ecbce70 cho nhân vật và tướng chính. Không thêm đồ, tiền, VIP hay ải. 255/281 node đạt ngưỡng cấp, 15 yêu cầu 999 và 11 dùng điều kiện ải. Chưa phải hành trình lên cấp tự nhiên. Server Testing 5172 chạy server-energy34, cặp DB r34 sao từ r33. Migration 021. Toàn vẹn ok, FK 0. Không triển khai host chính. Bản dựng server-shop34 có thêm phép tính giá độc lập chưa bật thanh toán.
- Reader r31 adb4ee10, nhịp 360 giây, trần 150 ở cấp 1 và 200 ở cấp 230. Sửa mất đồng hồ khi vào Đội Hình. MSI 457–470 và SQLite r33, thể lực 101 → 102 → 103, tick 1797483327 → 1797483687 → 1797484047. Cấp 1 ẩn tăng tốc. LuaJIT kiểm đủ 10 nấc, tối đa 5 lần theo config. MSI cấp 230 kiểm mức thấp nhất, cao nhất và tăng từng bước, chưa kiểm riêng từng nấc. Dừng, chạy, ẩn, mở nút nổi và lưu qua cập nhật đã thử. Ảnh 439, 443 và 509 kiểm số dư. Chưa đổi vàng, nạp hoặc xác minh tăng tốc chiến đấu.
- 492 trước sửa, 499–502 sau sửa. Dùng duy nhất chữ Hủy từ public_button_quxiao. Sảnh và Hồ sơ cùng đọc Túi, hiển thị 0 đan 22102, giá gốc 20 vàng. Không cho mua khi chưa rõ kỳ. Reader r34 20f9e231 có đủ 38 bảng được yêu cầu. Shop 8 có giá theo lượt và VIP, 2.035 ca đối chiếu LuaJIT. 24 nhóm config, direct_use 295b2bb5 gồm 113 rương chọn, một rương cố định và 4 đan. Tiêu, nhận quyền Thời Trang, chặn trùng, hoàn tác và xử lý vượt trần mới kiểm trên fixture. Túi thử trống.
- 503–510 kiểm lại tốc độ, Túi, đội hình, Thời Trang, Minh Giám trang đầu, hồ sơ tướng và Bạc. Việt hóa tab và phẩm chất, nguồn Shop thường từ link 11 và nhãn ra trận. Chạm nhân vật vào đội hình đã sửa. Cùng HP 7270, công 727, thủ 244/244. 16.980 là phần riêng đã tính, chưa công bố tổng. 129/129 .NET trong appearance/r34/regression-shop34.log, 21/21 Python, LuaJIT 118 layout, 93 hợp đồng widget, 169 controller và CRC 10.815 entry. Ma trận giữ 3.538 ID, chỉ nhận quan sát đúng hash. Tiếp theo xử lý ECON-4199-01, FC-4199-01 và APPEAR-12/13 trong nghiên cứu chung, mở rộng bản địa hóa theo XV. Chưa mở giao dịch thật hay nghiệm thu toàn bộ UI.

## Checkpoint · Full Client · Tướng · Dev 42 · PARTIAL

- Source 9a338a6, server 31184cd. IX.5/XII/XV. Link 49 → panel:bagSoulPanel. FEATURE_MATRIX giữ 3.538 ID cũ và thêm 80 mục con. Với ui_branch, scope là ID cha. 44 PARTIAL, 18 BLOCKED, 18 NOT_STARTED. 12 nhánh có quan sát native một phần trên đúng Dev 42. Chưa nghiệm thu toàn cây. Căn cứ chi tiết trong Reports/FEATURE_MATRIX.csv và appearance/hero-tree.json cục bộ.
- Dev 37–39 tiếp nối c578728. Đọc giá cơ bản và điều kiện mua, không chi tiền. 24 mốc Quà Cấp, chưa cho nhận vì thiếu thời điểm mở máy chủ. Ảnh 569–570 xác nhận hai hiệu ứng ở cấp 56. Reader r39 e7d572be gồm 7 bảng. Bộ lọc mới chưa được xác nhận qua xuất lại. Tạm hoãn nghiệp vụ sâu của nhiệm vụ, giá theo kỳ, thưởng và phát quảng bá. Giữ các nhánh đó khi quay lại sau Tướng.
- Dev 40 bị lỗi nạp CopyInfoDataController khi mở chi tiết trong LuaJIT, không cài. Đã cô lập HeroGuideUIAdapter khỏi proxy từ xa. Dev 41 69131f1f kiểm native Thu hồi 10 ô và không có tướng dự bị (580–581), Bán và Càn quét với túi trống (583–586), xem nguồn Tinh Nguyệt Ngọc (594). Chưa chứng minh nhận thưởng, bán, thu hồi, càn quét hoặc nhiều tướng.
- Dev 42 9b1afb06f273c740493cff6e6815415ef6dd20431a912723e967069a2857eed6 ký v2/v3, hash khớp sau cài. Build/MSI/V4-ef5cfd1/ ảnh 599–600 màn đen, 602–606 đăng nhập lại và sảnh, 607–615 danh sách, Mảnh rỗng, hai nhãn nguồn đã vừa khung, kỹ năng gốc 100% và 250%, xem trước 8 sao, Tiến cấp 0/50, nguồn nhận, quay lại sảnh. appearance/r42/startup.log ghi GL 0x0501 PID 7507 và remove-task, PID 7600 vào sảnh thành công. Chưa chứng minh nguyên nhân, cần kiểm vòng đời GL ở lần mở tiếp theo. Không tự đổi renderer MSI.
- 152/152 .NET qua 4 project trên 5171 riêng (appearance/r41/regression-shop41.log). native-lua-42-wsl.log qua 134 layout, 109 hợp đồng widget, 196 controller và 11.646 mục CRC. Testing 5172 vẫn dùng server-shop39 và bản sao r39, integrity OK, FK sạch, 42/30 bảng, 24 nhóm config. Chưa đổi host chính. Số liệu kiểm thử riêng không chứng minh nghiệp vụ gốc.
- Tiếp tục Tướng. Kiểm tab phụ Thu hồi, tên Bảo Vật/Trang Sức, luồng 1 và 9 từ Mảnh, icon Cường Địch, cấp sao thực, Tẩy luyện cần upgrade_level và phẩm chất, Đánh giá cần dịch vụ. Kiểm tra roster nhiều tướng và mảnh khác rỗng khi có dữ liệu được phép. Còn 131 nhóm model và nền nam 64. Không mặc định các nhánh chưa có dữ liệu đã đạt.

## DEV 49 · Tướng, Thu hồi, Shop và mở lại game · PARTIAL

- Giữ 3.618 ID, thêm 12 nhánh. FEATURE_MATRIX có 3.630 ID, gồm 92 nhánh con của Tướng. Chỉ gắn quan sát MSI theo đúng SHA-256. Bằng chứng cục bộ ở Build/MSI/V4-ef5cfd1 và appearance/r46–r49. Không suy ra giao dịch từ layout hoặc số lượng.
- 09b0a68 và bad581f. Từ Mảnh Tướng, link 9 tới Shop 3 và về đúng tab. Hướng dẫn 45 cuộn qua dòng trống (654–655, 725–727). Nguồn Bảo Vật tự đọc lại khi lệch phiên, đủ ba icon 18/22/23 (696, r46/native46.log). Chưa xác nhận đích Cường Địch. Càn quét và Hào Quang mới kiểm bằng LuaJIT.
- 3c157b2. Dev 42 có hai LoginActivity cùng task 55 và lỗi GL 0x0501, chưa chứng minh quan hệ nhân quả. singleTop trên Dev 47 giữ một instance qua hai lần mở, gồm Home → launcher (707–709, r47/reopen.log). Dev 49 đăng nhập lại, mở khi đang chạy và quay lại sảnh (729–734, 749, r49/startup.log). Chưa nghiệm thu khi Android thu hồi tiến trình.
- 1551358. Mua nhanh đọc lại tối đa một snapshot đội hình khi lệch revision. Dev 48 và 49 đọc số lượng của 77/77 tướng, 89/89 mảnh tướng, 5/27 đạo cụ. 16 mã mảnh trang sức mới khớp item_treasure_fragment và composit_id trong danh mục. 22 số dư chưa rõ. Xem 719–721, 740–746, r49/shop49.log và counts.log. Chưa có tồn kho cửa hàng, giá, hạn mua hay biên nhận. Chỉ chọn cục bộ.
- e4b5d14. Dev 49 SHA-256 ca59dae9f3549c8cbf7a4a8c2759a9ab303d3e6be22e0770454968eefee382ce ký v2/v3, đối chiếu hash sau cài. Thu hồi 10 ô, 21 mục nhanh, quay lại Thu hồi Tướng, cảnh báo Bán Mảnh trống, mở Shop và Back (735–749). Thiếu catalog không còn coi là trống. Dòng sai công thức bị khóa. Gate 51 đòi vượt 100510. Tài khoản thử chưa đến chương 1005. Log unverified, hai mục ẩn. Chỉ kiểm mốc 9/10 và 10/10 bằng fixture. Hai icon còn chữ Trung.
- native-lua-49-wsl.log qua 140 layout, 115 hợp đồng widget, 209 module, 217 icon nguồn và 11.785 mục CRC sau khi sửa test nhận diện log gate 51. Testing 5172, cặp SQLite r39 chỉ đọc kiểm quick_check OK, 42/30 bảng, không lỗi khóa ngoại. Không đổi server, migration hay host chính.
- Tiếp tục cây Tướng. Kiểm gate 51 với dữ liệu thực đã tới chương 1005, link 1 từ Mảnh Tướng, nguồn Cường Địch, các tab Thu hồi và dữ liệu nhiều tướng. Còn 131 nhóm model và nền nam 64. Không tự cấp vật phẩm hoặc đánh dấu UI_READY toàn bộ.

<a id="qa54-handoff"></a>

## Checkpoint bàn giao · 17/12/2026 · QA54 · PARTIAL

**Đã dừng thực thi theo yêu cầu chủ dự án.** Không có Goal đang chạy. G01–G15 chưa được nghiệm thu trong lần bàn giao này. Không mở việc mới theo danh sách cũ.

| Phạm vi | Kết quả và giới hạn |
|---|---|
| Phân tích | Dùng lại snapshot 放开那三国2 2.2.8 (7775), script đóng gói 1.4.4199 so với Dev 49. Analyzer đã đối chiếu 305 module. LoginDownloadScene, Application và Updater có kiểm phiên bản, tải theo dung lượng và thanh tiến độ. Chưa xác minh Hot Update riêng của BASE. |
| Triển khai trong working tree | Phiên theo thiết bị, migration tài khoản 003 trên DB thử, bỏ tự bật truyện và chọn ải khi trở lại sảnh. Bootstrap kiểm gói ký trước đăng nhập, chỉ tải phần thiếu của Lua và tài nguyên hỗ trợ. Java, thư viện và bootstrap cần cập nhật APK. Thanh tải và thanh vào sảnh dùng chung loading_bar.lua. Có đường Mảnh Tướng → Phó Bản Chính và tiến cấp tự động cho bước thường. |
| Nghiệm thu MSI | QA52 kiểm khôi phục phiên và Đổi tài khoản. QA54 trên MSI, host thử 127.0.0.1:5196. Gói 1 tải 13.574 byte, gói 2 tải 23.199 trong 36.773 byte, mở lại tải 0 byte. Tự đăng nhập, thanh chạy, vào thẳng sảnh. Gói 2 kiểm Mảnh Tướng trống → chương 1001 → Back đúng tab. Gói 3 tải 32.222 byte, mã 5b5491b424d0, khôi phục phiên và dừng ở màn chọn máy chủ. Chưa xem lại nhãn LC đề nghị trên bản đồ gói 3. |
| Kiểm thử riêng | Server 155/155, gồm Battle 31, Unit 42, Integration 3, Regression 79. Công cụ gói dữ liệu 4/4. APK QA54 qua LuaJIT, 141 layout, 115 hợp đồng widget, 209 module và 11.789 mục CRC. Tự tiến cấp kiểm thiếu vật phẩm và fixture +2 có thử lại biên nhận, chưa nghiệm thu giao dịch trên MSI. |
| Chưa nghiệm thu | Trận đầu 100101 còn thiếu dữ liệu lưới và kỹ năng đã xác minh, chưa chứng minh chiến thắng, rơi thưởng hay tăng cấp tự nhiên. Gate 51 cần vượt 100510. Còn thiếu UI_recruit_goodHero cho màn tải đầy đủ, 131 nhóm chuyển động và nền nam 64. Không suy ra hoàn tất gameplay từ UI, fixture hoặc CRC. |

**Bằng chứng cục bộ** trong `Build/MSI/qa51/` gồm `native52.log`, `regression54.log`, `packaged54-lua.log`, `verification54.log`, `installed54-sha256.txt`, các log phiên 8998, 9214, 9295, 9546 và ảnh 19, 21, 23–33. QA54 `vn.trankyloan.the.localdev.qa` có SHA-256 `e050d1713f0354e1a72752563fcce94aeb956a3787cec815e538f3cc34f891cb`. Gói đang phục vụ `client-data.zip` số 3 có SHA-256 `b34ad69f491ab6a4d5a93c9e2e579c16592735d7ca91c724bcbad2dba20bf332`. Giữ nguyên DB, khóa, nguồn, file chưa theo dõi và bằng chứng tại chỗ. Không đụng BASE hay máy chủ chính.

**Git tại thời điểm bàn giao** trên `main`, HEAD `5d603b8bee0daeb2c06354fae3350c1c99aeed58`, ref cục bộ `origin/main` ở `36f0468a5fdf7d6c2ce0334014578fdef9552085` (trước 1 commit, sau 0). Checkpoint nằm trong working tree, chưa stage, commit hay push. `Docs/Goals/` cũng chưa được Git theo dõi. Ma trận giữ 3.630 ID cũ và thêm một nhánh liên kết chương, tổng 3.631 ID. Không dùng riêng HEAD để thay thế trạng thái này.

`git status --porcelain -uall` ghi nhận 41 tệp đã sửa, 44 tệp chưa theo dõi, 0 tệp staged. Kiểm tra đủ ID cũ, không trùng ID hay thiếu nhánh cha. Các quan sát QA54 được cập nhật trực tiếp trong ma trận gốc. Bản chiếu cục bộ cũ trong Reports chưa có nhánh chương mới và không thay thế ma trận này.

<a id="g01-evidence"></a>

## Checkpoint G01 · 17/12/2026 · Xác minh kỹ thuật

- **Cấu trúc và nguồn.** `main` tại `ed27fe9648378ab3e421a19e44d132c52ec0b5c7` bảo toàn nhóm đang làm ở QA54. [Cây thực tế](Docs/SOURCE_STRUCTURE.md) giải thích Runtime, đường dẫn cấu hình, vị trí nguồn tham chiếu và ranh giới 7 project sản phẩm, 4 project test. Không thay stack, không nhân bản module hay di chuyển DB. Kiểm đường dẫn từ thư mục Tools với TRANKY_ASSET_ROOT tương đối, cả Python và PowerShell tìm đúng kho. Các tệp sinh tự động và khóa cục bộ nằm ngoài Git.
- **Phân tích và điều phối.** Đối chiếu 126 ID bảng, XV và các mã bổ sung với Goal phụ trách. Giữ 3.631 dòng tính năng cùng toàn bộ dữ liệu 13 cột trước phân công. 512 dòng chờ phân loại sâu hơn có đầu mối G02 (314) hoặc G14 (198). Không có ID vô chủ, không tự nâng nghiệm thu. Checklist có 15 Goal, từng Goal có điều kiện và trạng thái riêng. Chỉ phiên phát triển chính được tích hợp, điều khiển MSI và đẩy Git. Các phần phân công đã bàn giao.
- **Build và test.** `Build/G01/regression.log`, `Build/Tests/20261217-141802764`. Release .NET 10 sạch, không cảnh báo hoặc lỗi, Host SHA-256 `4b166218247ea89cdaf1c30a46ff62a2b4dbe9630b398527197890b27e71b4b0`. Testing 5197 đạt 155/155 (31 Battle, 42 Unit, 3 Integration, 79 Regression), LuaParity khớp cả fixture, gồm 20 ca công thức. Host mới trả đúng dữ liệu gói 2 qua HTTP 200 và 206 từ byte 101, xem `update-smoke.json`. Host thử này đã dừng. Python Tools 31/31 và Analyzer 18/18 trong tools-final.log và analyzer.log, không thu lại snapshot.
- **SQLite thử.** `Build/G01/db-proof/run2/proof.json` ghi đủ SHA-256. Hai DB riêng có 41 và 30 bảng người dùng. Account 2 → 3, character 4 và asset 1 giữ nguyên. DB mới và nâng cấp có cùng schema, nội dung player trước và sau cùng mã `9dc59ad6019d`, catalog `db4d517d40ea` với 3 revision thử. Khởi động lại, backup và phục hồi v2/v3 khớp từng byte, integrity OK, 0 lỗi FK. Lỗi tạo index đã hoàn tác cả cột và phiên bản. Không nâng DB chính.
- **MSI và bằng chứng.** `Build/G01/` có dev-build.log, packaged-lua.log, verification.log, installed-sha256.txt, session-10056.log, session-10332.log và ảnh 01–17. Dev QA `vn.trankyloan.the.localdev.qa`, 0.4.2-localdev, versionCode 3, SHA-256 `5f1f05b1306e9b9952ae78ca5e3d27d5e4e50e77580e432b9b0a967fc74b9fc8` ký v2/v3, khớp sau cài đè. Kiểm LuaJIT 141 layout, 115 hợp đồng widget, 209 module và 11.786 mục CRC trước ký. Còn cảnh báo Java 8, 131 nhóm chuyển động và nền nam 64 đã biết. Trên host QA hiện hữu 5196, gói 1 tải 0 byte, tự vào phiên và về sảnh. Phát hiện nhãn LC đè tên ải (07), khôi phục anchor bố cục gốc, gói 2 `054f2692c294` tải đúng 18.443 byte. Đối chiếu đủ 58 tệp Lua cấp gốc và bản dịch với APK cộng gói đang chạy. Mở lại, vào sảnh, Tướng → Mảnh Tướng → chương 1001, nhãn tách dòng (15), Back về đúng tab rồi sảnh (16–17). Không thực hiện giao dịch, không xác nhận trận hoặc tiến độ mới.

**Git · READY_FOR_REVIEW.** Đã đẩy fast-forward từ 36f0468 lên [76a9a2f](https://github.com/EmBeHocCode/TranKyLoanThe/commit/76a9a2f7b13835b62558403a1ee2cd15c0f0db5f), gồm source [ed27fe9](https://github.com/EmBeHocCode/TranKyLoanThe/commit/ed27fe9648378ab3e421a19e44d132c52ec0b5c7), ma trận, tài liệu và checklist. Kiểm git diff --check, không xóa tệp, git ls-remote xác nhận main trùng HEAD, working tree sạch sau push. Commit ghi kết quả nghiệm thu kỹ thuật chỉ cập nhật TASKS và Checklist, SHA cuối báo trong bàn giao. Bản cài, gói dữ liệu, DB, khóa, log và ảnh kiểm chứng chỉ giữ tại máy.

**Bước tiếp theo** là chủ dự án xem xét G01. G02 chỉ được chuẩn bị danh sách gồm khóa snapshot hợp lệ, xác minh 314 route/gate còn thiếu căn cứ và kiểm shell/HUD theo [đặc tả](Docs/Goals/G02_CLIENT_SNAPSHOT_HUD.md). Cần G01 được nghiệm thu, chủ dự án kích hoạt và nguồn truy cập hợp lệ. Không khởi động G02.

<a id="g01-acceptance"></a>

## Nghiệm thu G01 · 17/12/2026 · COMPLETED

Chủ dự án xác nhận nghiệm thu **G01 — Source Structure & Git** tại [`96a7e0766dca0a8925ad802586aa89ca12416066`](https://github.com/EmBeHocCode/TranKyLoanThe/commit/96a7e0766dca0a8925ad802586aa89ca12416066). Trước khi ghi quyết định này, HEAD cục bộ và GitHub `main` cùng trỏ tới checkpoint được duyệt. Mốc `READY_FOR_REVIEW` ở trên lưu lại giai đoạn bàn giao kỹ thuật.

Đã đạt **6/6 tiêu chí kỹ thuật** gồm cấu trúc và đường dẫn, bảo toàn kiến trúc và dữ liệu, build và hồi quy trên Server và Dev, kiểm tra SQLite và phục hồi, phân công ID theo Goal, đối chiếu Git và bàn giao. [Bằng chứng kỹ thuật](#g01-evidence) và [sáu ô kiểm](Docs/Goals/Checklist.md) giữ nguyên theo phiên bản đã duyệt.

**Giới hạn nghiệm thu.** MSI Dev QA xác nhận các luồng hồi quy đã ghi ở trên. Hot Update của BASE, trận đấu trọn vẹn, giao dịch, nhận thưởng thật và tiến độ nhân vật mới chưa được xác minh. Còn cảnh báo Java 8, 131 nhóm chuyển động và nền nhân vật nam 64. Giữ nguyên trạng thái tính năng, lịch sử kiểm thử và các việc thuộc Goal sau.

**Dừng tại G01.** G02 chưa được kích hoạt. Chờ lệnh riêng của chủ dự án.

## Checkpoint · 18/12/2026 · Goal chính · Campaign deployment preflight · PARTIAL

- Giữ baseline đã xác minh: BASE `com.babeltime.sg2.zyx` 2.2.8/7775, packaged Lua `1.4.2350` với script `1.4.4199`, Hot Update BASE chưa xác minh. DEV QA `vn.trankyloan.the.localdev.qa` 0.4.2-localdev/versionCode 3, gói G02-7 SHA-256 `E8EA899F953888E9D292707BDB3F61055D025C0155203D0C986939CE52C27890`. Không coi Lua đóng gói là toàn bộ runtime.
- Tận dụng hai thread chat phụ `task-sp1` và `task-sp2` ở chế độ read-only theo quyền chủ dự án. Cả hai đã hoàn tất đối chiếu và xác nhận Battle Engine, giao dịch SQLite và blocker hợp đồng client/server. Không giao thêm subagent reconnect cũ.
- Server đã thêm `GET /api/local-dev/v1/campaign/deployment/{stageId}` gọi `CampaignService.PrepareDeployment`. Preflight kiểm ải mở, thể lực, đội hình, vị trí, catalog kỹ năng/lưới, đối thủ đã có revision và không tiêu hao dữ liệu.
- Android Bridge đã thêm `beginCampaignDeployment(int)` và `campaignDeployment()`. Lua `campaign_info.lua` gọi preflight thật từ nút Khiêu chiến, xử lý các mã lỗi chính và chỉ báo rõ “Engine trận đấu đang chờ nối dữ liệu wave”. Chưa giả lập thắng, sao, thưởng hoặc trừ thể lực.
- FEATURE_MATRIX giữ `panel:copyPanel` ở `PARTIAL`; ghi `SERVER_PREFLIGHT_WIRED` với bằng chứng source. Không nâng `UI_READY`, `LOGIC_READY`, `INTEGRATED` hay `COMPLETED`.
- Kiểm tra đã đạt: `git diff --check`, đối chiếu source route/bridge/Lua, không có reset hoặc xóa dữ liệu. Chưa build native vì máy hiện không có .NET SDK, Gradle/ADB hay LuaJIT CLI. Native MSI chưa kiểm gói mới.
- Build client bổ sung đã chạy qua `javac`, D8, aapt2 và zipalign với `--unsigned --isolated-qa`; cảnh báo Java 8 và 131 nhóm motion còn thiếu đúng như baseline. APK tạm SHA-256 `8B2F5527C850AF5B5BD7106E75169838650ED20122D923EC09BB1A889CEB8AD3`, kích thước khoảng 367 MB, đã xóa sau khi kiểm vì chưa ký/chưa cài và không dùng làm artifact nghiệm thu. Chưa có APK Dev ký mới.
- Kiểm catalog offline gần nhất `Build/MSI/V4-ef5cfd1/appearance/r39/catalog.sqlite3`: battle revision `61ba8725367f2a331da332df0c8ff5a30a33642c00e431cb54777911673d05f0`, chỉ có 1 skill và damage rules, chưa có `battleGrid`/hero attack mapping; campaign opponents có 5 stage (`100101`, `100102`, `100103`, `100105`, `100106`). Đây là bằng chứng chính xác cho `battle_grid_unverified`, không phải lỗi UI.
- Blocker tiếp theo: cần nguồn đã xác minh để tạo `WaveStart` gồm chỉ số hai phe, vị trí/lưới, kỹ năng, seed, luật sao và thưởng rơi; sau đó mới nối endpoint bắt đầu/kết quả và vòng `mở ải → chiến đấu → thưởng → lưu → vào lại`. Không bịa công thức từ fixture.

## Checkpoint · 18/12/2026 · Campaign preflight blocker mapping · PARTIAL

- `e9d4019` · `Client/src/Lua/campaign_info.lua` đã gom phản hồi lỗi của deployment preflight theo mã server. Người chơi giờ nhận được lý do cụ thể cho ải khóa, cấp chưa đủ, hết lượt, thiếu thể lực, đội hình/ô thay đổi, chủ tướng thiếu, kỹ năng chưa xác minh, catalog/grid chưa đủ và đường EXP chưa xác minh. Không mở trận giả và không tự trừ tài nguyên.
- Đã đối chiếu BASE mới nhất `com.babeltime.sg2.zyx` 2.2.8/7775, APK SHA-256 `4327e8559e81f449db116a23aa8ca22135987d4febee1f70e2c4e99caff875a4`. APK có `monster.db`, `hero.db`, `skill.db`, `fightBaseData.db` và `copy.db`, nhưng các cột payload battle bắt đầu bằng `FEFEFEFE` và không được coi là dữ liệu chỉ số/grid đã xác minh. Catalog Dev r39 chỉ có đối thủ, skill 41, damage rules và policy vị trí; chưa có battleGrid, hero attack mapping hoặc wave stats đủ để tạo `WaveStart`.
- Kiểm tra source bằng `git diff --check` và đối chiếu route/bridge/Lua. Build QA cô lập unsigned đã chạy qua javac, D8, aapt2 và zipalign; artifact tạm 403,074,301 bytes đã xóa ngay sau kiểm. Chưa ký/cài MSI vì máy hiện không có .NET SDK và ADB CLI. Thay đổi này chỉ nâng phản hồi UI, không nâng `UI_READY`, `LOGIC_READY`, `INTEGRATED` hay `COMPLETED`.
- FEATURE_MATRIX giữ `panel:copyPanel` ở `PARTIAL`, evidence cập nhật tới đoạn phân loại lỗi preflight. G04 checklist chuyển từ `NOT_STARTED` sang `PARTIAL`, còn vòng chiến đấu → thưởng → EXP → lưu → vào lại vẫn chặn bởi dữ liệu wave đã xác minh.
- Bước tiếp theo: nếu có nguồn battle hợp lệ, thêm DTO bắt đầu/kết quả và nối replay/settlement. Nếu không, tiếp tục nhánh Tướng độc lập có dữ liệu thật, không suy công thức từ payload opaque.

## Checkpoint · 18/12/2026 · Battle source contract verification · PARTIAL/BLOCKED

- Đọc và đối chiếu reader Lua gốc cho `monster`, `monster_tmpl`, `hero`, `skill`, `team`, `copy` và `copy_small`. Reader chỉ nhận row đã được native `CConfigurationManager` giải ra. SQLite tham chiếu hiện chỉ có `id` và payload `babeltime` bắt đầu bằng `FEFEFEFE`; không có decoder payload trong Lua reader.
- Xác minh contract `BaseDBReader_client`: metadata row `id=0`, column handler, `array`/`array2`/`array3`, `attr_map`, `script`, merge monster template và chuyển DTO copy. Báo cáo chi tiết tại `Docs/Reports/BATTLE_SOURCE_CONTRACT_20261218.md`.
- Không nhập payload opaque, không suy ra stats, grid, wave, seed, hero attack mapping, sao hoặc reward từ fixture. Giữ `CampaignService.PrepareDeployment` và Lua preflight ở trạng thái phản hồi trung thực.
- Kiểm tra nhẹ `Tools/test_content.py`: 21/21 đạt. Không có .NET SDK, LuaJIT CLI hoặc ADB CLI nên chưa build/cài APK mới. Không nâng trạng thái native/gameplay.
- Blocker cần nguồn export native hoặc catalog đã review có đầy đủ `WaveStart` và settlement. Phần độc lập của cây Tướng giữ nguyên để tiếp tục khi có dữ liệu hợp lệ.

## Checkpoint · 18/12/2026 · G06 Hero fragments · QA 13 · PARTIAL

- Source QA 13 3c2a3a1 đã push lên origin/main. Gói Lua 13 ký bằng pipeline hiện có, ZIP Build/G02/hero/update13.zip, SHA-256 AB3C7A127ABA75AF3F46BB55355370E0A37B84259AF271DAF0615EC11BA2A544, manifest sequence 13, base 1242bb26e66bfee90202e546ef50c6d512d00ea9db765ede603fd6fa6911bdb5, payload hash 1d5ee7987489a22355fcd6ae7ed65c9cabf669ff817deecbba10c3c83fbaecde. Lua kiểm 13 đạt 141 layout, 115 widget, 209 module, 11.789 APK CRC.
- MSI QA vn.trankyloan.the.localdev.qa với host thử 5197, DB sao Build/G02/hero/qa-progression/players.sqlite3, catalog revision 24. Xác minh mapping catalog 50001 → Đinh Nguyên 500, required=10, prototype=500, revision mảnh a25dd30c360940bc26de722c635c7384a2c1163e09944a16b1e98f05cb05a2c5.
- Luồng native đã kiểm: cấp 10 mảnh → Ghép một lần tạo instance 7, đặt ô và bố trận; cấp bản sao 20 mảnh → Ghép nhanh 2 lần, mỗi lần 10 mảnh, tạo instance 8 và 9. Hủy không gửi giao dịch. Tắt host giữa request hiện thông báo chưa tải kết quả, không gửi lại POST cũ; mở host lại và bấm kiểm tra giữ đúng dữ liệu server. Sau restart app/host, roster hiển thị Main + ba Đinh Nguyên, revision 11, hai biên nhận compose mới và mảnh 0. Bằng chứng qa13 detail/multi và multi-before.json, multi-after.json.
- Gói 13 dịch hai mô tả kỹ năng Đinh Nguyên sang tiếng Việt và ràng buộc Cách nhận theo UID, level, revision, config revision. MSI hiện Chưa Mở khi campaign/source chưa có snapshot hợp lệ. Không gọi đây là nguồn mảnh tự kiếm.
- Đã thêm ticket chống gửi lặp, invalidate snapshot cũ và đọc lại hồ sơ sau timeout/callback trễ trong owned_assets.lua; test Lua mở rộng trong Tools/verify_gameplay_formation.lua. Không xác nhận biên nhận ghép trực tiếp từ APK QA vì Java Bridge hiện chỉ trả trạng thái đọc.
- G06 vẫn PARTIAL: chưa tự kiếm mảnh từ ải, chưa có popup nhận tướng, chưa kiểm thay tướng, rút kèm trang bị và chưa nối LC hoàn chỉnh. G04 battle source vẫn BLOCKED bởi payload opaque. Gói 13 chưa thay APK Java và không đưa DB/ZIP/log vào Git.
- Đã trả MSI về host 5196, reverse tcp:5196 tcp:5196, manifest sequence 13 và giữ update12.zip làm rollback. Ảnh Build/G02/hero/qa-progression/qa12-final-boot.png và qa12-final-town.png xác nhận package QA và sảnh sau khi restart. Kế tiếp chỉ mở lại nhánh nguồn mảnh khi có drop/receipt hoặc config độc lập được chấp thuận.


## Checkpoint · 18/12/2026 · G06 formation removal · QA 13 · PARTIAL

- Dùng DB sao riêng Build/G02/hero/qa-progression/remove.sqlite3, hash SHA-256 5912EC47F8DDD2999D3CC07AD534C12EEE99DA5B13799BFD43FB7B89C33C87E8, không đổi DB QA 5196. Fixture character 6 được đặt level 30 để vượt discharge minimum level 30; roster giữ Main và ba Đinh Nguyên.
- MSI QA gói Lua 13 trên host 5197 đã mở Đội Hình → chọn Đinh Nguyên ở ô 2 → chi tiết → Gỡ. Thao tác thật xóa hero 7 khỏi main slot 2 và battle slot 6, đóng chi tiết và về sảnh. Sau kiểm SQLite revision 11 → 12, formation_remove có 1 biên nhận, Main slot 1 còn nguyên, quick_check ok và foreign_key_check rỗng. Ảnh Build/G02/hero/qa-progression/qa12-remove-{town,formation,hero-detail2,confirm,restored}.png.
- Đây là bằng chứng fixture ở cấp đủ điều kiện. Chưa đánh dấu toàn G06 vì chưa kiểm thay tướng, rút kèm trang bị, nguồn mảnh tự kiếm, popup nhận và LC đầy đủ. Host 5197 đã dừng, MSI đã trả về host 5196 với reverse tcp:5196 tcp:5196.

## Checkpoint · 18/12/2026 · G06 formation replacement persistence · QA 13 · PARTIAL

- Dùng lại fixture swap.sqlite3 trên host thử 5197 và gói Lua 13. Native đã mở Đội Hình, chọn tướng thay và hoàn tất thay qua luồng `beginPlaceHero`; đây là replacement qua endpoint đặt tướng, chưa phải kiểm endpoint `beginSwapHeroes` thuần.
- Sau force-stop rồi mở lại package `vn.trankyloan.the.localdev.qa`, app tự khôi phục phiên, vào sảnh cấp 30 và mở lại màn Đội Hình. Danh sách, bố cục và chi tiết tướng vẫn render được. Bằng chứng live gồm logcat `Device session: signed_in`, `Local authentication result: signed_in`, `Local Dev lobby loaded from server profile` và ảnh MSI formation sau restart tại `C:/GameAssets/msi-formation-after-restart.png`, được giữ ngoài repo để tránh nhân bản artifact.
- Host thử 5197 đã dừng. Reverse hiện tại là `tcp:5196 tcp:5196`; health host 5196 trả `ready`. Không thay đổi BASE hoặc DB QA 5196.
- Cập nhật này chỉ nâng lát cắt native replacement/persistence. G06 vẫn `PARTIAL`: chưa chứng minh `beginSwapHeroes` thuần, rút kèm trang bị, nguồn mảnh tự kiếm/drop, popup nhận tướng và lực chiến đầy đủ. G04 battle source vẫn bị chặn bởi payload opaque. Tài liệu checkpoint đã push tại commit `865c5da`.
