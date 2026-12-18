# Kiểm tra và nghiệm thu G01–G15

[Quy tắc chung](README.md) · [Tiến độ chi tiết](../../TASKS.md) · [Ma trận tính năng](../../FEATURE_MATRIX.csv) · [Việc cần phối hợp](../../PENDING_USER_ACTIONS.md)

[Goal chính đang thực hiện](GOAL_TranKyLoanThe.md) thay quy tắc chờ kích hoạt từng Goal. G01–G15 tiếp tục làm nhóm đối chiếu và giữ lịch sử nghiệm thu. Ưu tiên cây Tướng, đồng thời nối vòng chơi thật. Tự tiếp tục theo dependency sau mỗi checkpoint, giữ phần bị chặn ở trạng thái chưa hoàn thành.

Chỉ đánh dấu mục có bằng chứng đúng phiên bản. Theo dõi riêng UI_PACKAGED, UI_READY, LOGIC_READY, INTEGRATED và COMPLETED. Chỉ chốt toàn bộ Goal theo mục 15–16 của tài liệu chính. “—” là chưa có ngày tương ứng.

**Checkpoint thực thi 2026-12-18.** Goal chính vẫn `ACTIVE`. Campaign/Battle đã nối server deployment preflight qua Android Bridge và Lua, nhưng chưa có `WaveStart`, kết quả trận hoặc thưởng thật. Giữ G04 ở `PARTIAL`, không tự đánh dấu G02–G04 hoàn thành. Xem [TASKS.md](../../TASKS.md#checkpoint-18122026--goal-chính--campaign-deployment-preflight--partial).

## [G01 — Chuẩn hóa source, cấu trúc và Git checkpoint](G01_SOURCE_STRUCTURE_GIT.md)

- [x] G01 - Source Structure & Git

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `COMPLETED` · Bắt đầu 2026-12-17 · Hoàn thành 2026-12-17 |
| TASKS | I.1–2, II.1–8, III.1–6, IV.1–5, V.1–5, VI.5, VIII.1–5, IX.1–4, X.1–5, XI.1–13, XIII.1–6, XIV.1–4, A1.1–2, A3.1, A7 |
| Đã làm | Đối chiếu 12 vùng, gỡ đường dẫn bắt buộc, giữ QA54 và lộ trình. 126 ID bảng, XV, các mã liên quan và 3.631 ID tính năng có nơi phụ trách. |
| Còn lại | Đã đạt 6/6 tiêu chí kỹ thuật bên dưới. Không còn việc bắt buộc trong G01. |
| Giới hạn | MSI chỉ kiểm hồi quy trên Dev QA loopback 5196. Chưa xác minh Hot Update của BASE, trận đấu trọn vẹn, giao dịch, nhận thưởng thật hay tiến độ nhân vật mới. Còn cảnh báo Java 8, 131 nhóm chuyển động và nền nhân vật nam 64. Không đổi host hay DB vận hành. |
| Kiểm chứng | 6/6 tiêu chí kỹ thuật đạt. Release 155/155, LuaParity khớp, Tools 31/31, Analyzer 18/18. Dev ký v2/v3 `5f1f05b1`, gói `054f2692c294`. MSI xác nhận khôi phục phiên, thanh tải, sảnh, Mảnh Tướng, chương 1001 và Back. SQLite khớp dữ liệu qua migration, restart, phục hồi và rollback. Xem [checkpoint](../../TASKS.md#g01-evidence). |
| Git và GitHub | Đầu vào `main` tại `5d603b8`, GitHub `36f0468`. Đã đẩy [source ed27fe9](https://github.com/EmBeHocCode/TranKyLoanThe/commit/ed27fe9648378ab3e421a19e44d132c52ec0b5c7) và [checkpoint 76a9a2f](https://github.com/EmBeHocCode/TranKyLoanThe/commit/76a9a2f7b13835b62558403a1ee2cd15c0f0db5f). Đã đối chiếu SHA trên GitHub main. |
| Chủ dự án | Đã nghiệm thu G01 ngày 2026-12-17 tại checkpoint [`96a7e0766dca0a8925ad802586aa89ca12416066`](https://github.com/EmBeHocCode/TranKyLoanThe/commit/96a7e0766dca0a8925ad802586aa89ca12416066) trên `main`. |
| Kế tiếp | Goal chính mới tiếp tục từ checkpoint. Gói 6 đã có native proof cho Main → Đội Hình → Bố Trận và reopen. G04 battle/reward, G06 nguồn mảnh/ghép và G07/G12 nghiệp vụ nâng cao còn mở. |

**Đầu ra và tiêu chí nghiệm thu**

- [x] Đối chiếu 12 vùng với TARGET_STRUCTURE, sửa đường dẫn và tham chiếu build, ghi quyền sở hữu và sai khác trong SOURCE_STRUCTURE.
- [x] Giữ một client, kiến trúc .NET 10 và dữ liệu cũ. Kiểm ranh giới module, dependency, Git ignore và nguồn duy nhất cho từng trách nhiệm.
- [x] Build Server và Dev độc lập, kiểm hồi quy, tích hợp và các luồng MSI đã chạy trước đó.
- [x] Kiểm DB mới, config tách player, migration, dữ liệu trước/sau và khôi phục bản sao.
- [x] Thống nhất một Goal, một phiên ghi và phân công mọi ID.
- [x] Kiểm diff, commit, push, đối chiếu SHA GitHub và bàn giao.

## [G02 — Đối chiếu client mới nhất truy cập hợp lệ, cập nhật shell/HUD và lập backlog](G02_CLIENT_SNAPSHOT_HUD.md)

- [ ] G02 - Client Update & HUD

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `IN_PROGRESS` · Bắt đầu 2026-12-17 · Hoàn thành — |
| TASKS | II.1, II.8, IX.1–5, XII.11, A2.1–3, XV |
| Đã làm trước Goal | QA54 có thanh tải. Analyzer từng so 305 module với Dev 49, cần đối chiếu lại đúng phiên bản. |
| Còn lại | Đối chiếu phần phụ thuộc Hot Update khi có bản xuất hợp lệ. Tiếp tục kiểm native theo từng nhánh và ngưỡng mở khóa. |
| Giới hạn | Hot Update của BASE chưa được xác minh. Chỉ dùng nguồn có quyền. |
| Kiểm chứng | BASE 2.2.8 (7775), SHA-256 4327e8559e81… khớp snapshot MSI. Dev QA 5f1f05b1306e… và overlay 5 3bdebd4f23b7… đã kiểm chọn chủ tướng, chi tiết, hủy và ô khóa cấp 2. Xem TASKS.md và Build/G02/hero. |
| Git và GitHub | Chưa có checkpoint, SHA hay bản đẩy riêng của G02. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G03 cần G01–G02 được nghiệm thu, giao diện chung và catalog khởi tạo. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Xác nhận phiên bản, script, tài nguyên và checksum mới nhất được phép. Tái dùng Analyzer và kiểm không nhân đôi snapshot.
- [ ] Phân loại chênh lệch theo bằng chứng và độ tin cậy, ghi từng nhánh vào ma trận với Goal đích hoặc lý do chưa rõ.
- [ ] Kiểm manifest, phụ thuộc Lua, renderer, cache và giải phóng tài nguyên thực tế, bảo toàn atlas và timeline.
- [ ] Tích hợp màn tải, đăng nhập, chọn nhân vật, sảnh, HUD và menu cần cho G03–G07. Giữ trạng thái khóa và thông báo thiếu hỗ trợ. Đã có native slice G02 cho Đội Hình/Bố Trận trong gói 6.
- [ ] Kiểm trên MSI các đường vào, Back, kết nối lại, phông chữ, hiệu ứng và Việt hóa. Lưu ảnh theo bản dựng.

## [G03 — Khởi tạo người chơi, Main, đội hình và lực chiến ban đầu](G03_NEW_PLAYER_MAIN_FC.md)

- [ ] G03 - New Player & Main Hero

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `NOT_STARTED` · Bắt đầu — · Hoàn thành — |
| TASKS | VI.1a, VI.1b, VI.1e, VI.1f, VIII.2–3, XI.7–11, XII.1, XII.4–5, XII.14 |
| Đã làm trước Goal | QA54 đã phục hồi phiên và vào sảnh. Chưa nghiệm thu vòng tạo Main mới. |
| Còn lại | Kiểm tạo Main duy nhất, vị trí chiến đấu và tổng lực chiến (LC) ban đầu. |
| Giới hạn | Cần xác minh quy tắc khởi tạo và nguồn LC đang mở. Chưa dùng điểm thành phần làm tổng. |
| Kiểm chứng | Chưa đánh giá các tiêu chí bên dưới. Chưa có kết quả build, test hay MSI riêng của G03. |
| Git và GitHub | Chưa có checkpoint, SHA hay bản đẩy riêng của G03. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G04 cần G03 được nghiệm thu, Main và LC ban đầu hợp lệ. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Tạo tài khoản, chọn mẫu Main và tên, vào thẳng sảnh. Giữ trạng thái hướng dẫn hợp lệ và tránh thưởng giả.
- [ ] Tạo hồ sơ, một Main cấp 1, ô chủ tướng số 1, bố trận, ví, thể lực, túi và tiến trình cùng phiên bản catalog.
- [ ] Đồng bộ chỉ số và LC máy chủ giữa sảnh, danh sách tướng, đội hình và bố trận. Phân biệt nguồn khóa với nguồn chưa rõ.
- [ ] Sửa tài khoản lỗi trên bản sao theo quyền sở hữu, giữ nguyên ô đã đúng. Kiểm gửi lại yêu cầu và hoàn tác giao dịch.
- [ ] Thử các mẫu Main trên MSI bằng tài khoản mới, đổi tài khoản, hết phiên, kết nối lại và khởi động lại máy chủ.

## [G04 — Phó bản đầu tiên, Battle Engine và phần thưởng thật](G04_FIRST_BATTLE_REWARDS.md)

- [ ] G04 - First Battle & Rewards

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `PARTIAL` · Bắt đầu 2026-12-18 · Hoàn thành — |
| TASKS | VI.1c–d, VI.2c, VII.1–4, VII.2a–d, XII.9–10, A3.3 |
| Đã làm trước Goal | QA54 mở được chương 1001. Campaign deployment preflight đã nối CampaignService → HTTP → Android Bridge → Lua và kiểm tra đội hình, ô, đối thủ, thể lực, catalog. |
| Còn lại | Khóa tuyến đầu, đánh thật và lưu thưởng, phí, sao cùng tiến trình. |
| Giới hạn | Ải 100101 còn thiếu dữ liệu lưới, chỉ số wave và ánh xạ kỹ năng đã xác minh. Payload battle của APK BASE là opaque. Quy tắc tự thiết kế cần phê duyệt. |
| Kiểm chứng | Source preflight đã kiểm bằng diff và đối chiếu contract. Chưa build native hoặc kiểm MSI gói mới vì thiếu .NET SDK/ADB trong môi trường hiện tại. |
| Git và GitHub | Commit `e9d4019` đã ghi checkpoint UI mapping và được push lên GitHub `main`. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G05 cần G04 được nghiệm thu và nguồn vật phẩm kiếm được trong trận. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Chọn tuyến đầu đủ nguồn cho G05–G07, tách dữ liệu gốc, dữ liệu tự thiết kế được duyệt và fixture. Giữ chặn trận hướng dẫn chưa xác minh.
- [ ] Cho tài khoản mới vào ải trực tiếp. Máy chủ chốt bố trận, mô phỏng thắng/thua và phát lại bằng Battle Engine kiểm thử độc lập.
- [ ] Ghi phí, sao, EXP, tiền, vật phẩm, mảnh và tiến trình vào DB kèm biên nhận. Đồng bộ màn trận, thưởng và HUD.
- [ ] Thử ải khóa, thua, thiếu thể lực, sai phiên bản, gửi lại và hoàn tác. Không trả thưởng hai lần.
- [ ] Chơi tuyến đầu trên MSI bằng tài khoản G03, so dữ liệu trước và sau kết nối lại, khởi động lại.

## [G05 — Túi đồ, vật phẩm và sử dụng tài nguyên](G05_INVENTORY_ITEM_USE.md)

- [ ] G05 - Inventory & Items

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `NOT_STARTED` · Bắt đầu — · Hoàn thành — |
| TASKS | VI.1c–d, XII.2, XII.13, A2.3, A3.2 |
| Đã làm trước Goal | Đã có Túi, bộ lọc và xử lý vật phẩm theo TASKS. Cần xác nhận bằng đồ kiếm được. |
| Còn lại | Hoàn tất vòng nhận, xem, dùng, bán, mở rương và lưu hiệu quả. |
| Giới hạn | Danh sách loại rương và hiệu ứng phụ thuộc tuyến thưởng G04. |
| Kiểm chứng | Chưa đánh giá các tiêu chí bên dưới. Chưa có kết quả build, test hay MSI riêng của G05. |
| Git và GitHub | Chưa có checkpoint, SHA hay bản đẩy riêng của G05. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G06 cần G03–G05 được nghiệm thu và nguồn mảnh có thể đạt bằng chơi thật. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Đối chiếu vật phẩm sở hữu với catalog, số lượng theo lô, hạn dùng và sức chứa. Kiểm tab, icon, khung phẩm chất, chi tiết và nguồn.
- [ ] Dùng trực tiếp ít nhất một vật phẩm và mở rương nếu tuyến có rương. Ghi bằng chứng khi tuyến không có rương.
- [ ] Kiểm chọn, bán, dùng nhiều theo cấu hình. Từ chối thiếu lượng, sai chủ hoặc hiệu ứng không hợp lệ.
- [ ] Kiểm biên nhận, gửi lại không trừ trùng, hoàn tác, HUD và DB sau kết nối lại và khởi động lại trên MSI.
- [ ] Gắn mảnh, trang bị và hiệu ứng nâng cao còn phụ thuộc với G06, G07 hoặc G12.

## [G06 — Kiếm mảnh, ghép tướng, sở hữu và xếp đội hình](G06_HERO_FRAGMENTS_FORMATION.md)

- [ ] G06 - Hero Fragments & Formation

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `PARTIAL` · Bắt đầu 18/12/2026 · Hoàn thành — |
| TASKS | VI.1d–f, IX.5, XII.3–4, XII.15, A3.2 |
| Đã làm trước Goal | QA54 gói 2 đã mở Mảnh Tướng trống, tới chương 1001 và quay về đúng tab. |
| Còn lại | Tự kiếm đủ mảnh, kiểm popup nhận, kiểm `beginSwapHeroes` thuần, rút kèm trang bị và đối chiếu LC hoàn chỉnh. |
| Giới hạn | Cần nguồn mảnh/receipt thật. Fixture 5197 chỉ chứng minh ghép và persistence, không chứng minh drop. |
| Kiểm chứng | MSI QA 13, host thử 5197 và DB sao. Đã ghép 1, ghép nhanh 2 lần, Hủy, timeout, restart và Gỡ Đinh Nguyên ở cấp 30. Rút xóa main slot 2/battle slot 6, revision 11 → 12, biên nhận formation_remove. Native replacement đã chạy qua `beginPlaceHero`, sau force-stop/mở lại app vẫn khôi phục phiên, sảnh và màn Đội Hình. Bằng chứng trong TASKS.md, multi-after.json, qa12-remove-*.png, qa12-swap-*.png và logcat MSI của checkpoint này. |
| Git và GitHub | Source checkpoint `6e86bbe` đã có trên origin/main; tài liệu checkpoint replacement đang được tích hợp. Chưa nghiệm thu toàn nhánh. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G07 cần G06 được nghiệm thu, tài khoản có tướng và nguồn tài nguyên. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Chọn tướng ngoài Main và nguồn mảnh mở sớm. Tự kiếm đủ mảnh, kiểm số đếm, liên kết và càn quét nếu đủ sao, lượt, vé, thể lực.
- [x] Ghép theo công thức 10 mảnh, tạo đúng một tướng mỗi giao dịch, kiểm sức chứa, phiên bản, ghép nhanh 2 lần, Hủy, timeout và restart trên DB sao.
- [ ] Chưa có biên nhận trực tiếp từ APK QA cho trường hợp mất kết nối; cần bridge trả receipt hoặc đối chiếu server log.
- [ ] Kiểm danh sách, kỹ năng, thuộc tính, đặt, thay, đổi và rút ở ô đã mở. Đã kiểm danh sách, kỹ năng, đặt và Gỡ native, bảo toàn Main và xóa ô chiến đấu; replacement qua `beginPlaceHero` đã kiểm sau restart, còn `beginSwapHeroes` thuần, trang bị và LC đầy đủ.
- [ ] Đối chiếu LC cùng trạng thái sảnh, đội hình và DB trên MSI sau mở lại và khởi động lại.
- [ ] Đối chiếu nguồn mảnh và ghép tướng tại G06, nâng sao và tiến cấp tự động tại G07, càn quét và thưởng tại G09, thu hồi và đánh giá tại G12.

## [G07 — Trang bị, tăng trưởng tướng và vòng lặp lực chiến](G07_EQUIPMENT_PROGRESSION_FC.md)

- [ ] G07 - Equipment & Combat Power

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `PARTIAL` · Bắt đầu 18/12/2026 · Hoàn thành — |
| TASKS | VI.1e–f, VI.2a, XII.5–7, A2.3, A3.2 |
| Đã làm trước Goal | QA54 đã thử tiến cấp +2 bằng fixture và kiểm thiếu vật phẩm. Chưa xác nhận giao dịch tự nhiên trên MSI. |
| Còn lại | Đo LC trước và sau tăng trưởng có tiêu hao thật, dùng đội mạnh hơn để đánh tiếp. |
| Giới hạn | Cần định mức và nguồn LC được duyệt. Các nhánh mở muộn thuộc G12. |
| Kiểm chứng | 18/12/2026 · PARTIAL · MSI QA gói 10, Hủy và xác nhận tự động +0 → +1, lưu sau restart app và server. Chỉ 50 viên cấp thử trên DB riêng. Xem TASKS.md. |
| Git và GitHub | Source db6324b. Xem lịch sử main cho tài liệu nghiệm thu từng phần. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G08 cần G07 được nghiệm thu và cơ chế vật phẩm, tướng, trang bị đã kiểm. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Kiếm trang bị, EXP và nguyên liệu từ G04–G06, kiểm cấp trần và EXP dư.
- [ ] Mặc, tháo, cường hóa, tinh luyện, nâng cấp, tiến cấp đơn hoặc tự động và nâng sao theo phạm vi. Đối chiếu phí, mở khóa và biên nhận.
- [ ] Dùng chung thứ tự tính, điều kiện, làm tròn, trọng số, giới hạn và phiên bản thuộc tính cho LC tướng, đội, HUD và trận.
- [ ] Thử sai chủ, thiếu vật phẩm, yêu cầu lặp, hoàn tác, thay đội và tháo đồ. Ghi phần cần chuyển G12.
- [ ] Đo trước/sau trên MSI, vượt ải tiếp theo, kiểm kết nối lại và khởi động lại.

## [G08 — Catalog, công cụ thêm nội dung và dữ liệu dễ chỉnh sửa](G08_CONTENT_TOOLS_CONFIG.md)

- [ ] G08 - Content Tools & Config

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `NOT_STARTED` · Bắt đầu — · Hoàn thành — |
| TASKS | III.3, VIII.1–5, XII.12, A2.1–3, A3.1–3, A4.1–2 |
| Đã làm trước Goal | TASKS ghi công cụ nhập, xuất, kiểm dữ liệu và ví dụ thử. Chưa nghiệm thu đủ ba ví dụ trong game. |
| Còn lại | Xác minh toàn bộ quy trình thêm nội dung qua cấu hình và phục hồi phiên bản. |
| Giới hạn | Chỉ dùng tài nguyên có quyền và quy tắc tự thiết kế đã được duyệt. |
| Kiểm chứng | Chưa đánh giá các tiêu chí bên dưới. Chưa có kết quả build, test hay MSI riêng của G08. |
| Git và GitHub | Chưa có checkpoint, SHA hay bản đẩy riêng của G08. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G09 cần G07–G08 được nghiệm thu và quy trình nhập catalog dùng lại được. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Nối tài nguyên, mã mẫu, ánh xạ và quy tắc tới kiểm tra, nhập, Game Config DB, phiên bản và đồng bộ client/server.
- [ ] Kiểm manifest, định dạng, hash, phụ thuộc, thiếu, hỏng, trùng và tùy chọn hiển thị trong từng ngữ cảnh có hỗ trợ.
- [ ] Thêm một vật phẩm dùng được, một tướng ghép được và một trang bị mặc được qua công cụ hiện có. Kiểm render và thao tác thực.
- [ ] Thử nhập, xuất, từ chối ID, tham chiếu hoặc phiên bản sai, seed, migration, sao lưu và rollback mà vẫn giữ dữ liệu người chơi.
- [ ] Ghi hướng dẫn CLI và nguồn dữ liệu theo module. Tách dữ liệu mẫu thử khỏi bản phát hành.

## [G09 — Mở rộng phó bản, chiến đấu và càn quét](G09_CAMPAIGN_DUNGEON_SWEEP.md)

- [ ] G09 - Campaign & Dungeon

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `NOT_STARTED` · Bắt đầu — · Hoàn thành — |
| TASKS | VI.2c–d, VII.2a–d, VII.3–4, XII.9–10, A3.3 |
| Đã làm trước Goal | Ma trận trước G01 có bản đồ và thử nghiệm lượt, replay riêng. Chưa nghiệm thu các tuyến mở rộng. |
| Còn lại | Đưa các tuyến PvE, càn quét và lịch làm mới đã chọn vào vòng chơi thật. |
| Giới hạn | Cần xác minh bảng rơi, đối thủ, lưới và phí từng chế độ. Chưa khẳng định tương đương máy chủ gốc. |
| Kiểm chứng | Chưa đánh giá các tiêu chí bên dưới. Chưa có kết quả build, test hay MSI riêng của G09. |
| Git và GitHub | Chưa có checkpoint, SHA hay bản đẩy riêng của G09. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G10 cần G08–G09 được nghiệm thu, catalog và nguồn tài nguyên ổn định. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Chốt chương, ải, phụ bản, đối thủ và điều kiện cấp, ải trước, LC. Dùng quy trình cấu hình G08.
- [ ] Kiểm Battle Engine độc lập với nhiều đợt, kỹ năng, hiệu ứng, lượt, RNG, làm tròn, kết quả và replay qua các phiên bản.
- [ ] Ghi phí vào trận, thắng/thua, sao, tiến trình, vật phẩm rơi và quà mốc theo giờ máy chủ. Kiểm giới hạn và yêu cầu lặp.
- [ ] Kiểm càn quét đơn, nhóm, nhanh cùng vé, thể lực, số lượt, nguồn mảnh, điều kiện khóa và điều hướng.
- [ ] Chơi từ tuyến đầu sang tuyến mới trên MSI, so ảnh, log và DB sau kết nối lại, khởi động lại. Chạy hồi quy G04–G07.

## [G10 — Shop, Tửu Quán, chiêu mộ và giao dịch kinh tế](G10_SHOP_RECRUITMENT_ECONOMY.md)

- [ ] G10 - Shop & Recruitment

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `NOT_STARTED` · Bắt đầu — · Hoàn thành — |
| TASKS | VI.1c, VI.2b, VI.2e, XII.2, XII.8, A3.2–3 |
| Đã làm trước Goal | Dev 49 từng xem cửa hàng và chọn mua cục bộ. Chưa chứng minh thanh toán hay chiêu mộ. |
| Còn lại | Kiểm giao dịch mua, bán, làm mới, chiêu mộ và biên nhận. |
| Giới hạn | Cần rà lại 22 số dư chưa rõ và phê duyệt giá, tỷ lệ. Không bao gồm nạp tiền thật. |
| Kiểm chứng | Chưa đánh giá các tiêu chí bên dưới. Chưa có kết quả build, test hay MSI riêng của G10. |
| Git và GitHub | Chưa có checkpoint, SHA hay bản đẩy riêng của G10. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G11 cần G08–G10 được nghiệm thu, phần thưởng và giao dịch ổn định. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Khóa cửa hàng, nhóm chiêu mộ, nguồn tiền, giá, tồn kho, kỳ và điều kiện cấp hoặc VIP.
- [ ] Xử lý mua thường, mua nhanh, bán và làm mới. Đối chiếu xác nhận, phí và giới hạn với máy chủ.
- [ ] Chiêu mộ miễn phí hoặc dùng tài nguyên game theo RNG máy chủ, kiểm lượt, giảm giá, mốc, bảo đảm nếu có, sức chứa và lịch sử.
- [ ] Thử sai chủ, thiếu tiền, hết hàng, nhóm sai, gửi lại, đặt lại theo kỳ, hoàn tác và khởi động lại.
- [ ] Kiểm trên MSI bằng tài nguyên tự kiếm, đối chiếu ví, DB, biên nhận, tướng hoặc mảnh, điều hướng và hồi quy tuyến ghép.

## [G11 — Nhiệm vụ, thành tựu, quà, hoạt động, sự kiện, VIP và thư](G11_MISSIONS_EVENTS_MAIL_VIP.md)

- [ ] G11 - Missions & Activities

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `NOT_STARTED` · Bắt đầu — · Hoàn thành — |
| TASKS | VI.3a–e, XII.11, XII.13, A3.3, XV |
| Đã làm trước Goal | Đã có một phần điều kiện hoạt động trong TASKS. Chưa kiểm toàn vòng nhận quà. |
| Còn lại | Nối hành động, tiến trình, quà, quyền VIP và hộp thư với máy chủ. |
| Giới hạn | Cần khóa danh sách sự kiện, lịch và quyền VIP được duyệt. |
| Kiểm chứng | Chưa đánh giá các tiêu chí bên dưới. Chưa có kết quả build, test hay MSI riêng của G11. |
| Git và GitHub | Chưa có checkpoint, SHA hay bản đẩy riêng của G11. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G12 cần G07–G11 được nghiệm thu cùng nguồn nhận và tiêu hao có thể kiểm. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Khóa luật nhiệm vụ, thành tựu, lịch ngày, tuần và mở máy chủ. Chỉ cập nhật từ hành động thành công.
- [ ] Kiểm quà cấp, quà tiến trình, hoạt động và VIP theo điều kiện, quyền, giới hạn kỳ và biên nhận.
- [ ] Xác minh chủ thư, đọc, xóa, hết hạn và nhận đính kèm một lần qua hệ thống thưởng.
- [ ] Đồng bộ HUD, hẹn giờ, chấm đỏ, thông báo, điều hướng và Việt hóa. Kiểm trước, đúng và sau mốc giờ máy chủ.
- [ ] Trên MSI, chơi thật để nhận quà và thư, kiểm sai quyền, yêu cầu lặp, hoàn tác và lưu sau khởi động lại.

## [G12 — Hệ thống tăng lực chiến nâng cao và các nhánh Tướng còn thiếu](G12_HERO_ADVANCED_SYSTEMS.md)

- [ ] G12 - Advanced Hero Systems

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `NOT_STARTED` · Bắt đầu — · Hoàn thành — |
| TASKS | VI.1e–f, VI.2a, IX.5, XII.3–7, XII.11, A2.3 |
| Đã làm trước Goal | Có kiểm thử riêng về thời trang, Minh Giám và tiến cấp. Dev 49 đã xem một số nhánh Thu hồi. |
| Còn lại | Hoàn tất vòng đời từng nguồn thuộc tính nâng cao và thao tác Tướng còn chặn. |
| Giới hạn | Gate 51 cần qua 100510. Cần đối chiếu đúng SHA mã Thu hồi và dữ liệu sở hữu hợp lệ. |
| Kiểm chứng | Chưa đánh giá các tiêu chí bên dưới. Chưa có kết quả build, test hay MSI riêng của G12. |
| Git và GitHub | Chưa có checkpoint, SHA hay bản đẩy riêng của G12. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G13 cần G09–G12 được nghiệm thu, mô phỏng trận và LC đáng tin cậy. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Khóa danh sách nguồn đã xác minh như duyên, trợ trận, kỹ năng, thời trang, bảo vật, thiên phú. Nghiệm thu từng Goal con nếu đã được duyệt.
- [ ] Kiểm nguồn nhận, quyền, trang bị, nâng cấp, tiêu hao, hết hạn, hiệu quả và lưu trạng thái từng hệ thống.
- [ ] Xử lý thu hồi, tái sinh, hoàn trả, tẩy luyện và đánh giá theo điều kiện. Đối chiếu kết quả nâng sao và tiến cấp tự động của G07. Giữ Main, đội và trang bị.
- [ ] Đo từng nguồn và tổ hợp nguồn trong cùng bộ tính LC, so HUD với trận khi kích hoạt, thay đổi hoặc hết hạn.
- [ ] Kiểm MSI về mở khóa, model, hiệu ứng, Việt hóa, quyền, yêu cầu lặp, làm mới, hoàn tác và hồi quy tuyến đầu.

## [G13 — Bang hội, Khiêu chiến, PvP, Boss và xếp hạng](G13_SOCIAL_PVP_GUILD_BOSS.md)

- [ ] G13 - Guild & PvP

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `NOT_STARTED` · Bắt đầu — · Hoàn thành — |
| TASKS | VI.4a–d, VII.4, XII.9, XII.11, XII.13 |
| Đã làm trước Goal | TASKS đã định danh các module. Chưa nghiệm thu các chế độ trên máy chủ riêng. |
| Còn lại | Chốt chế độ xã hội, PvP và Boss, xác minh quyền và giao dịch đồng thời. |
| Giới hạn | Cần đủ tài khoản thử độc lập, lịch và luật phân giải hòa, xếp hạng, phân thưởng. |
| Kiểm chứng | Chưa đánh giá các tiêu chí bên dưới. Chưa có kết quả build, test hay MSI riêng của G13. |
| Git và GitHub | Chưa có checkpoint, SHA hay bản đẩy riêng của G13. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G14 cần G02–G13 được nghiệm thu và quyết định rõ về các trở ngại còn lại. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Chốt chế độ và Goal con được duyệt. Kiểm vào, rời, vai trò, quyền và hoạt động bang.
- [ ] Máy chủ chốt đối thủ, đội hình, kết quả, lượt, mùa và xếp hạng. Quản lý lịch, HP và đóng góp Boss.
- [ ] Đối chiếu thưởng, thư, thông báo, giới hạn và quyền dữ liệu. Ngăn nhận lặp hoặc dùng phiên bản cũ.
- [ ] Thử đồng thời, sai quyền, hòa, đổi kỳ, mất mạng, thiếu người, hoàn tác và khởi động lại bằng các tài khoản độc lập.
- [ ] Nghiệm thu từng chế độ và Goal con trên MSI, kiểm HUD, mở khóa, thông báo và hồi quy PvE.

## [G14 — Hoàn thiện cây tính năng client, HUD mới, tài nguyên và Việt hóa](G14_FULL_CLIENT_FEATURE_PARITY.md)

- [ ] G14 - Full Client Integration

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `NOT_STARTED` · Bắt đầu — · Hoàn thành — |
| TASKS | II.1, IX.4–5, XII.11–13, A2.1–3, XV |
| Đã làm trước Goal | Có ma trận, Analyzer và quan sát MSI theo từng bản. Chưa kiểm đủ nhánh theo snapshot G02. |
| Còn lại | Khép từng nhánh trong phạm vi đã khóa và chốt ứng viên phát hành. |
| Giới hạn | QA54 còn thiếu UI_recruit_goodHero, 131 nhóm chuyển động và nền nam 64. Cần xác minh lại theo snapshot được phép. |
| Kiểm chứng | Chưa đánh giá các tiêu chí bên dưới. Chưa có kết quả build, test hay MSI riêng của G14. |
| Git và GitHub | Chưa có checkpoint, SHA hay bản đẩy riêng của G14. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | G15 cần G01–G14 được nghiệm thu, ứng viên phát hành cố định và mọi trở ngại phát hành đã có quyết định. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Đối chiếu cây cha/con, đường vào ẩn, menu, tab, hộp thoại và cài đặt với chênh lệch G02. Gắn bằng chứng và bốn trục trạng thái từng nhánh.
- [ ] Tích hợp Lua, giao diện, API, DB, mở khóa, thông báo và điều hướng. Kiểm hành động thật trên MSI theo SHA bản dựng.
- [ ] Kiểm manifest, renderer, cache, model, hiệu ứng, phông và âm thanh theo ngữ cảnh. Giữ nguyên atlas, pivot, timeline và nguồn được phép.
- [ ] Việt hóa tập trung, kiểm tên, mô tả, dấu, biến định dạng, mã màu, ngắt dòng, hình có chữ và vùng chạm.
- [ ] Chốt nghiệm thu các Goal con, phân loại phần thiếu quyền hoặc bằng chứng, khóa ứng viên phát hành và ghi bản mới vào chu kỳ sau.

## [G15 — Đóng gói release độc lập và nghiệm thu tổng thể](G15_RELEASE_FINAL_ACCEPTANCE.md)

- [ ] G15 - Release & Acceptance

| Theo dõi | Ghi nhận |
|---|---|
| Trạng thái | `NOT_STARTED` · Bắt đầu — · Hoàn thành — |
| TASKS | X.1–5, XI.1–13, XII.13, XIII.1–6, XIV.3–5, A5, A6, A7, XV |
| Đã làm trước Goal | V4-017 từng kiểm checksum và phục hồi qua HTTP. Đây là bằng chứng lịch sử của A5–A6. |
| Còn lại | Khóa ứng viên, dựng gói sạch, thử độc lập và bàn giao kết quả toàn phạm vi. |
| Giới hạn | Cần quyền ký, tài nguyên hợp lệ và môi trường đích. HOST-01 về triển khai thật vẫn cần quyền riêng. |
| Kiểm chứng | Chưa đánh giá các tiêu chí bên dưới. Chưa có kết quả build, test hay MSI riêng của G15. |
| Git và GitHub | Chưa có checkpoint, SHA hay bản đẩy riêng của G15. |
| Chủ dự án | Chưa nghiệm thu. |
| Kế tiếp | Không có Goal tiếp theo trong lộ trình này. Chỉ mở chu kỳ bảo trì khi chủ dự án quyết định. |

**Đầu ra và tiêu chí nghiệm thu**

- [ ] Khóa commit, snapshot, catalog và danh sách tính năng. Đối chiếu I–XIV, A1–A7, XV và toàn ma trận với bằng chứng hoặc ngoại lệ được duyệt.
- [ ] Dựng sạch gói độc lập gồm Server, APK ký, cấu hình, catalog, manifest, Runtime, công cụ và hướng dẫn. Kiểm SHA, endpoint, phiên bản và loại dữ liệu riêng, fixture, bí mật.
- [ ] Khởi tạo DB mới trên môi trường sạch, kiểm migration, cấu hình sửa được, sao lưu, phục hồi, rollback và hướng dẫn đổi mạng, thêm nội dung.
- [ ] Chạy hồi quy toàn phạm vi và MSI từ tài khoản mới qua Main, trận, thưởng, dùng đồ, ghép, đội hình, nâng cấp, LC, hệ thống mở rộng, mất mạng và đăng nhập lại.
- [ ] Bàn giao phiên bản, bằng chứng, ngoại lệ và GitHub đã xác minh. Giữ gói phát hành cục bộ, không tự triển khai host chính.
