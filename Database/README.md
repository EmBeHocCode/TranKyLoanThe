# Database

| Nhóm | Đường dẫn hoặc source |
|---|---|
| Player DB đang dùng | `Data/tranky-local.sqlite3` |
| Config DB 1.4.4199 | `Data/config-1.4.4199.sqlite3` |
| Bản Phase 2 | `Data/phase2-msi.sqlite3` |
| Fixture | `Build/Tests` và `Build/Phase4M2/Temp` |
| Backup | `Backups` |

`Migrations` chứa SQL chạy theo phiên bản trong `GameServer.Persistence`. Phần account dùng `PRAGMA user_version`. Phần nhân vật dùng `local_dev_schema`. Cả hai giữ luồng nâng từ Phase 2. Migration nhân vật v3 thêm số lần đổi tên và biên nhận trừ vàng theo revision. [Runner migration](../Server/src/GameServer.Persistence/Migrations/CharacterMigration.cs)

`Schema` và `Seeds` chứa SQL catalog. Hai template starter đã có của Dev 06 nằm trong seed riêng. 281 gate gốc được import có revision. [Cấu hình record 1](../Config/Baseline/current-config-1.4.4199.json) ghi các trường đã đối chiếu trên Dev. Catalog giữ phí đổi tên và cấu hình ô đội hình tách khỏi state của người chơi.

`GameServer.Persistence` giữ repository, kết nối bật foreign keys và transaction. Tạo nhân vật, cập nhật đội hình, phát thưởng và đổi tên có biên transaction riêng. Test dùng DB tạm, xem các ca tại [RegressionTests](../Server/tests/GameServer.RegressionTests).

`Scripts/BackupDatabase.ps1` dùng SQLite Backup API đọc nhất quán các trang kể cả WAL. Sau backup kiểm integrity, foreign keys và ghi SHA-256 vào manifest. Host chính đã chạy DB V3 sau khi kiểm clone và backup. [Trình tự cutover và rollback](../Docs/SERVER_CUTOVER.md)

## Nhân vật V4

[Migration 005](Migrations/005-character-head-frames.sql) tạo bảng quyền sở hữu khung theo nhân vật và chỉ mục duy nhất cho khung đang trang bị. Không có hàng đang trang bị tương ứng `head_frame=0`. Tài khoản cũ không tự nhận khung. API chỉ chọn khung đã có hoặc gỡ khung. Ghi lựa chọn và tăng revision trong một transaction.

Đã chạy V4 trên bản sao của DB chính. Trước khi chuyển host thật, lưu bản sao V3 bằng SQLite Backup API và kiểm khôi phục. Muốn quay lại V3 cần dùng binary cũ với bản sao V3 cùng thời điểm, giữ DB V4 riêng để đối chiếu các giao dịch phát sinh. Không hạ số version thủ công.

[Migration 006](Migrations/006-owned-assets.sql) giữ `local_dev_schema=4` và thêm `asset_schema=1`. Trang bị có ID, revision và chủ sở hữu. Loại trang bị 1–4 gắn với vị trí đội hình, đổi tướng cập nhật người mặc trong cùng transaction. Rút tướng trả đồ về túi nếu đủ chỗ. Thiếu hạn mức trong `character_bag_limits` thì không tự cấp dung lượng. Biên nhận theo nhân vật và mã yêu cầu bảo vệ thao tác ghép, mặc, tháo và rút tướng khi gửi lại.

[Catalog tài sản](Schema/asset-policy.sql) tách khỏi dữ liệu người chơi. `-ImportBaseline` đọc các cột chỉ mục công khai ở chế độ chỉ đọc. Liên kết sản phẩm chưa có định mức không được phép ghép. Chỉ dùng `Catalog:VerifiedFragmentRules` với bản chiếu số đã kiểm duyệt riêng cho 1.4.4199. Không có API nhận cấu hình hoặc tự cấp tài sản. Giữ fixture tổng hợp ở thư mục test, không dùng cho môi trường vận hành.

[Migration 007](Migrations/007-bag-expansion.sql) bổ sung `bag_progress` và `bag_expansions` trên V4. Nhóm `bags` đã duyệt phải có đủ túi 1 và 2, dòng VIP 0, số ô cơ sở, phần cộng VIP, bước, giới hạn và các bậc giá. Chỉ khởi tạo hạn mức còn thiếu. Hạn mức cũ không có lịch sử mua được giữ nguyên và không được báo giá. API `POST /api/local-dev/v1/inventory/expand` đối chiếu số lượt, revision hồ sơ, revision giá và số dư trước khi trừ vàng. Giao dịch lưu cả số dư sau mua và biên nhận.

Bản chiếu có `fragmentGroups` chỉ thay nhóm khai báo đủ 160 mảnh tướng, 52 mảnh trang bị hoặc 50 mảnh thường. Kiểm lại liên kết của nhóm giữ lại với chỉ mục nền. Bản chiếu cũ không khai báo nhóm vẫn dùng quy tắc thay thế toàn bộ định mức đã duyệt. Không tự nhập kết quả từ client.

Nhóm `growth` của bản chiếu lưu trong `growth_rules` ở DB config. Hoạt động 2 kiểm node, `open_lv` và cấp nhận. Dùng `reward_after` khi `LocalDev:ServerOpenTime` (yyyyMMddHHmmss) sau mốc phân tách. Không tự chọn thời điểm mở server. Bảng `reward_grants` hiện có giới hạn một lần mỗi nhân vật và cấp thưởng. Ghi biên nhận, tài sản và revision trong cùng transaction. Không cần migration người chơi sau 007 cho phần này.

[Migration 008](Migrations/008-hero-evolution.sql) ghi lịch sử tiến cấp và số dư bạc trong hero_evolutions. Vật phẩm và tướng tiêu hao được ghi trong asset_changes cùng biên nhận. Không tái sử dụng ID tướng đã tiêu hao. GET và POST /api/local-dev/v1/roster/evolution sử dụng nhóm evolution từ bản chiếu số được duyệt trong DB config. Đối chiếu template, bậc, mã quy tắc và phiên bản. Chỉ ghi khi đủ đúng số bản sao hợp lệ. Khi thêm trợ trận, tẩy luyện hay trạng thái khóa riêng phải bổ sung bộ lọc trước khi cho tiêu hao. Chưa bật dữ liệu thật.

Nhóm `attributes` lưu theo SHA-256 trong `attribute_rules` của DB config. Chỉ nhập bản chiếu số đã duyệt, kiểm ID với hero, hero_interface, affix, herogift và item_arm. API roster và formation/snapshot cùng tính từ một ảnh chụp dữ liệu sở hữu cho mỗi lần đọc. inventory/owned trả chỉ số cơ bản khi biết cấp trang bị. Cấp 0 có nghĩa riêng theo ArmItem. NULL là dữ liệu chưa biết. Không ghi chỉ số dẫn xuất vào DB người chơi. WeightedRaw chỉ gồm những nguồn đã hỗ trợ.

[Migration 009](Migrations/009-hero-levels.sql) thêm lịch sử cấp và EXP vào DB V4. GET `/api/local-dev/v1/roster/level-check` trả điều kiện tổng EXP và danh sách phương án thanh toán riêng. POST `/api/local-dev/v1/roster/level-up` nhận heroId, mode, revision, configRevision, requestId và costIndex khi có phương án thay thế. Server đọc lại chủ sở hữu, cấp, giới hạn và số dư trong transaction, lưu thay đổi kho, tướng, lịch sử và biên nhận cùng nhau.

Chỉ thêm `levels.payments` sau khi đã kiểm chứng. Mỗi dòng xác định templateId, level, currentExp trong cấp, mode (single hoặc auto), targetLevel, itemsOnly=true và itemCost theo mã vật phẩm. Mặc định tổng EXP phải khớp ngưỡng đích. Chỉ cho phép dư dưới trần khi grantedExp đã duyệt bằng tổng EXP vật phẩm và chưa chạm cấp kế tiếp. HeroInfo.updateLevel cộng phần tăng vào tổng cũ. API giữ exp tích lũy và trả thêm grantedExp cho giao dịch mới. Biên nhận cũ giữ nguyên. Thiếu định mức thì chỉ đọc. Reader client không tạo định mức.

Với nhiều công thức đã duyệt cho cùng một thao tác, khai báo `alternativeCosts` là danh sách các map cùng dạng với `itemCost`. Server thử công thức chính trước, sau đó lần lượt từng công thức thay thế. Mọi công thức phải cấp đúng cùng lượng EXP, không lặp nhau. Không ghép các công thức và không dùng số lượng trong lô có thời hạn. Khi có nhiều công thức, phản hồi có `costIndex` bắt đầu từ 0. Client gửi lại đúng chỉ số trong POST. Server chọn lại từ kho trong giao dịch, từ chối nếu chỉ số thay đổi. Trường này vắng mặt với config cũ để giữ biên nhận đã lưu. GET còn trả `heroId` dạng chuỗi và `templateId` để đối chiếu với màn hình.

Không thay đổi ngưỡng tích lũy của tướng có trong catalog đang hoạt động khi nhập lại. Cho phép nối thêm cấp và điền các ô 0 dự phòng ở cuối. Thay đổi các ngưỡng đã dùng cần phương án migration riêng. Các giá thử ở Build không được dùng cho dữ liệu thật.

Cấp ban đầu của trang bị có thể khai báo riêng bằng `initialLevel` trong phần thưởng loại 4 của hoạt động 2 hoặc công thức ghép đồ. Bảng `fragment_equipment_levels` nối với phiên bản công thức. Thiếu bằng chứng thì giữ NULL. Cấp 0 và NULL khác nhau. Không cập nhật hồi tố đồ đã có, không đổi hash của biên nhận cũ khi trường mới vắng mặt.

[Migration 010](Migrations/010-equipment-reinforcement.sql) thêm lịch sử tăng cấp trang bị vào V4. GET `/api/local-dev/v1/equipment/reinforcement?equipmentId=…` báo giới hạn, phí và phương án. POST cùng đường dẫn nhận equipmentId, equipmentRevision, mode, revision, configRevision và requestId. Trừ bạc, cập nhật cấp, lưu số dư và biên nhận trong cùng transaction. Giữ nguyên chủ và ô đang mặc.

Nhóm `reinforcement` có factor từ level_limit dòng 1, templateCurves nối item_arm với en_id và curves ánh xạ cấp hiện tại đến phí dương đầu tiên của en_lv_N. Reader không xuất outcomes. Chỉ dùng kết quả xác định riêng đã duyệt theo templateId, level, mode và targetLevel. Single lấy phí cấp hiện tại, multi cộng từng cấp trước đích. Chưa xác minh RNG gốc. Thiếu kết quả thì không ghi. Nhóm attributes.arms có thể thêm strengthGifts theo cấp và mã herogift. Chỉ cộng attri_ids vào tướng đang mặc ở đội hình, tách khỏi baseAttributes trong túi.

[Migration 011](Migrations/011-equipment-refinement.sql) lưu cấp và EXP tích lũy riêng trong `equipment_refinement`, lịch sử trong `refinement_history`. GET và POST `/api/local-dev/v1/equipment/refinement` dùng revision hồ sơ, trang bị và cấu hình. Server xác minh chủ, node 22, giới hạn và vật liệu trước khi trừ kho, ghi tiến trình và biên nhận trong một transaction. Thưởng chỉ cộng khi mặc.

Bản chiếu reader chỉ cung cấp số liệu. Cần chính sách `manualItemsOnly=true` đã duyệt để dùng nguyên liệu thủ công hoặc `payments` khớp đúng EXP cho nút 1/10. Chưa xác minh chi phí gốc, cách xử lý EXP vượt trần và VIP dương. Chỉ thử với cấu hình tổng hợp tách riêng.

## Quyền khung và vật phẩm trực tiếp trên V4

Trong growth, type 35 dùng một khung sự kiện có ID trong avatar_box và frameClass 3. Type 995 dùng cho hiển thị. UserData.addActHeadFrameId đổi khung trùng qua recycle_item. Chỉ tính tiền hoặc stack được hỗ trợ. Thiếu quy đổi thì chặn cả mốc. Đọc khung và revision cùng snapshot, xác minh lại revision dưới khóa ghi. Không suy ra quyền VIP hay Top King từ ID.

GET `/api/local-dev/v1/inventory/bag` trả revision, useRevision, useMax và batch. POST `/api/local-dev/v1/inventory/use` nhận templateId, count, revision, configRevision bằng useRevision và requestId. Bảng config direct_use_rules dùng nhóm directUse đã duyệt. Chế độ fixedUnrestricted chỉ dành cho vật phẩm cố định có điều kiện cấp, limitUse, useBagIds và các giới hạn thời gian đã kiểm chứng. BagItemProxy.calcuUseMax đặt trần 99.999 cho nhánh thường. Không tự cấp quy tắc từ ID. Chưa có danh sách phần thưởng thật.

Tận dụng bảng V4 hiện có. Trừ kho trong asset_changes, ghi biên nhận asset_receipts và cộng tiền hoặc vật phẩm thường qua reward_grants và economy_entries cùng transaction. Chưa hỗ trợ EXP và quà ngẫu nhiên.

Với mode `choice`, rewards là danh sách có thứ tự. BagItemPanel chuyển ô đầu thành choiceIndex 0. Giới hạn số hộp bằng giá trị nhỏ nhất của số lượng sở hữu, bagInputLimit và selectMaxNum nếu có. useBagIds 1 và 2 tương ứng túi tướng và trang bị. Kiểm khi đọc và kiểm lại dưới khóa ghi. Tướng và trang bị ghi từng instance trong asset_changes. Chỉ dùng prototype hoặc cấp trang bị do cấu hình cung cấp. Gửi lại cùng requestId với lựa chọn khác bị từ chối. Các tham số tùy chọn được bỏ khi null để giữ tương thích với biên nhận cũ.

Reader theo tham chiếu từ quà tăng cấp, mốc chương, ghép mảnh và hộp chọn. choiceCandidates không kích hoạt phát quà. Chưa có bảng trả thưởng gốc được duyệt.

### V4 · 012-inventory-timing.sql

- inventory_lots giữ chủ sở hữu, mẫu, số lượng, thời điểm nhận và hạn tuyệt đối theo giây Unix, liên kết reward_grants. Lô hết số lượng vẫn giữ lịch sử. Nguồn cấp hiện có gồm quà tăng cấp và sản phẩm ghép cần delayDays. Không gộp với inventory_stacks hay tự đặt ngày cho stack cũ.
- GET inventory/bag trả level, serverTime, lotId, acquiredAt, expireTime, unlockAt, dailyLimit, dailyRemaining và useBlock. POST inventory/use chọn đúng lotId nếu có. SQLite ghi trừ đúng lô, asset_changes, biên nhận và thưởng cùng transaction. Giờ lấy từ server. Chặn khi expireTime nhỏ hơn giờ hiện tại. Không suy ra hạn từ trường time hiển thị.
- item_daily_uses tính một lượt mỗi biên nhận dùng đơn với dailyLimit và limitUse=true, cộng theo nhân vật và mẫu, đổi ngày lúc 00 giờ UTC+8. Chưa xác minh cách tính cho batch hoặc choice nên từ chối hai kết hợp đó khi nạp config. Không xóa lượt ngày cũ. Các trường mới không có giá trị được bỏ khỏi dấu nhận diện yêu cầu cũ.

### Kho nguyên liệu trên V4 đến 012

GET `/api/local-dev/v1/roster/materials?heroId=…` đọc một snapshot SQLite theo nhân vật sở hữu tướng. `owned` là tổng đang giữ, `held` là phần đủ điều kiện tiêu hao. Hai trường là chuỗi số nguyên. Tướng chính, tướng mục tiêu, tướng ra trận, đã đầu tư hoặc mặc đồ không được dùng làm nguyên liệu. Vật phẩm theo lô chỉ được tính vào tổng sở hữu cho đến khi xác minh thứ tự tiêu hao. API không cấp quyền chi, không thay đổi số dư và không yêu cầu migration mới. Khi ghi vẫn kiểm lại điều kiện trong transaction.

### Số bộ mảnh và sức chứa

GET `/api/local-dev/v1/inventory/owned` trả `sets` dạng chuỗi nguyên theo số mảnh chia lấy phần nguyên cho định mức. Thiếu định mức thì giá trị là null. `freeSlots` chỉ tính cho túi tướng và trang bị có giới hạn đã xác minh. Tướng đang ra trận vẫn chiếm ô. Trang bị đã mặc không chiếm ô trong túi. 0 nghĩa là đầy, null nghĩa là chưa biết hoặc không áp dụng. Client giữ giới hạn chọn 99.999 của BagFragmentCompose. Khi ghi, server kiểm lại phiên bản hồ sơ, công thức, nguyên liệu và số ô trong transaction. Không thay đổi schema hoặc dữ liệu hiện có.

### V4 · 013 · Tiến độ và mốc phụ bản

GET `/api/local-dev/v1/campaign` đọc nhân vật của phiên trong một snapshot. Chỉ tạo `campaign_state` khi tạo nhân vật. Hồ sơ cũ thiếu dữ liệu trả `progress_unavailable`. Không suy diễn từ cấp nhân vật. `campaign_chapters` giữ số ải đã qua theo thứ tự gốc. Với hồ sơ chưa có lịch ngày, `campaign_attempts` hết hạn hoặc thiếu vẫn trả số lượt null.

### V4 · 016 · Lượt ngày của nhân vật mới

Chỉ nhân vật tạo khi đã có catalog campaign mới được gắn `campaign_daily_windows`, revision và ba chương khởi đầu. Migration không cấp lượt cho hồ sơ cũ. Giờ tính từ server, mốc 00 giờ UTC+8 theo Config.startSecondPerDay và TimeManager. Độ trễ thông báo giao diện không thay đổi hạn thanh toán. Đó là chính sách của server cục bộ dựa vào client, chưa xác minh máy chủ gốc.

GET trả `serverTime` và `attemptsValidUntil` theo Unix giây. Khi chưa có bộ đếm trong ngày, chỉ ải đã mở ngoài hướng dẫn được chiếu hạn mức catalog. Đọc không ghi DB. Khi ghi thắng, kiểm cùng hạn với lúc chuẩn bị, từ chối trận qua mốc ngày, ghi hoặc làm mới bộ đếm và trừ một lượt trong giao dịch chung. Retry biên nhận giữ kết quả cũ. Mốc ngày đã ghi không được chạy ngược. Đổi ngày giữ sao, lịch sử và ví. Còn thiếu xử lý trận thua và mua thêm lượt.

Catalog tĩnh lưu phần `campaign` theo SHA-256 trong `campaign_rules`. Kiểm ID chương, ải, điều kiện và vật phẩm khi nhập. Thiếu quy tắc trả `campaign_unverified`. Sai revision hoặc tiến độ không khớp thì ngừng tính. Chưa có API ghi kết quả trận hoặc nhận thưởng sao chương. Trước khi đổi bản cần sao lưu riêng cả hai DB và thử phục hồi cùng binary, config và APK đã ký.

Bộ đọc Dev chỉ thu thập hộp có đường dẫn từ quà tăng cấp, ghép vật phẩm và mốc chương được chọn. `directObservations`, `randomObservations`, `choiceCandidates` và `incompleteBoxes` là bằng chứng cục bộ. `sources` giữ ID mốc, công thức hoặc ID hộp cha với chỉ số lựa chọn tính từ 0. Mỗi mẫu chỉ đọc một lần kể cả khi có vòng lặp. Nguồn quan sát không phải biên nhận cấp vật phẩm. Không nhập các trường này thành quy tắc trả thưởng hoặc suy ra xác suất.

POST `/api/local-dev/v1/campaign/claim` chỉ nhận chapters, revision, claimRevision và requestId. Server kết hợp revision của chương, quy tắc dùng hộp và node 62. Chỉ hiện claimRevision khi đủ mốc, ải bắt buộc đã qua, hộp có chính sách fixedUnrestricted và số chương nằm trong campaignChapters đã duyệt. Không tự thêm trường này từ Lua. Hộp chọn và hộp chờ ngày không thể dùng tự động.

Dùng lại schema 013. Một transaction kiểm chủ sở hữu, tăng chỉ số mốc, ghi reward_grants theo chương, dùng đúng một hộp rồi ghi biên nhận. Lỗi sức chứa hoặc giới hạn ngày hoàn tác cả giao dịch. Item con cần thời gian chờ có lô riêng. Cấu hình từ chối vòng lặp và đích thiếu quy tắc. Tướng, trang bị chỉ tạo theo định mức đã duyệt. Không gộp quà vượt chương với quà sao.

### Kết quả thắng do server cấp

[Migration 014](Migrations/014-campaign-victories.sql) thêm campaign_victories vào V4. Không suy ra sao từ số ải đã qua. Trong một transaction, kiểm chủ sở hữu, revision, sáu ô đội hình, điều kiện mở, lượt còn hạn và thể lực trước khi cập nhật tiến độ và ghi biên nhận. Phí thắng chỉ áp dụng khi chưa thu phí trước trận. Tinh anh cần xác nhận riêng số ải đã qua. Giao dịch mới băm SHA-256 của digest chiến báo kèm trạng thái cuối đợt, không dùng hash để xác thực thắng thua.

GET `/api/local-dev/v1/campaign/victories/{stageId}` trả tối đa 20 kết quả của nhân vật hiện tại. Không nhận kết quả từ client. Chưa có nguồn kết quả trận thật. Bản thử dùng dữ liệu tổng hợp và khôi phục bằng bản sao trước migration.

### Đội quái hiển thị theo ải

Chỉ bật `-OpponentReader` cho bản Dev cần đọc team.db và monster.db. Cạnh `gameplay_catalog.request`, tệp `campaign_opponents.request` chứa cùng mã hex thường 32 ký tự, một LF, rồi tối đa 128 ID ải khác nhau phân cách bằng dấu phẩy, không xuống dòng cuối. Giới hạn 3.072 byte. Nếu một dòng sai, bỏ cả nhóm và ghi `campaignOpponentsUnavailable`.

Kiểm nguồn và quyền trước khi lấy `version` và `campaignOpponents` từ JSON kết quả. Xem mẫu tổng hợp trong `Server/tests/GameServer.RegressionTests/Fixtures/opponent-reader.fixture.json`. Reader dùng cặp đầu của team_id, giữ thứ tự monsters và các vị trí 3, 6, 9, 2, 5, 8. Không suy ra thứ tự tấn công, sóng quái hoặc cấp kỹ năng.

Nhập sau hoặc cùng campaign. Gộp các đợt đọc theo stageId trước khi thay thế để giữ đủ tập ải hiện hành. Server kiểm ID qua team, monster, monster_tmpl và skill, kiểm xung đột, gắn revision với campaign. GET `/api/local-dev/v1/campaign/opponents/{stageId}` chỉ trả đội của ải đã mở cho nhân vật đăng nhập. Đổi campaign làm dữ liệu khác revision hết hiệu lực. Không khởi tạo trận hoặc cấp thưởng qua đường đọc này.

### Cấu hình khởi tạo kỹ năng

Mảng tùy chọn `battleSkills` chứa các bản ghi số theo ID. Mỗi dòng cần `id`, `type` (1, 2, 3 hoặc 5), danh sách ID `before`, `after`, `children`, hệ số `phases` và các cặp [chỉ số 1–30, giá trị] trong `initial`, `growth`. Giữ thứ tự và phần tử lặp trong các danh sách. Tổng hệ số phải bằng 10.000 nếu có. Thiếu `executeCount` dùng 9.999. Xem ca thử tổng hợp trong OwnedAssetTests.

Game Config DB lưu `battle_skill_rules` theo SHA-256 sau khi sắp xếp dòng theo ID. Kiểm ID qua chỉ mục skill và buffer, yêu cầu đủ kỹ năng con và toàn bộ ID của revision đang hoạt động trước khi thay thế. Không truyền biểu thức hay mã thực thi. Chưa có bộ định nghĩa thật được duyệt.

Reader giữ `heroAttackObservations` riêng cho tướng có liên kết trong tập kỹ năng yêu cầu. Hàng thiếu kỹ năng liên quan hoặc sai loại được đếm trong `heroAttackSkipped`. Chỉ sau khi duyệt mới đưa vào nhóm `battleHeroes` cùng `battleSkills`. Mỗi hàng cần templateId, prototypeId, common loại 2 và angry loại 1, có thể có awakeCommon và awakeAngry cùng loại tương ứng. Khi thay revision phải giữ đủ tướng, prototype và liên kết thức tỉnh đã có. Kiểm prototype với template tự tạo, mảnh, thuộc tính và tiến bậc trước khi commit, kể cả khi các nhóm nhập riêng.

Nếu nhóm này đang hoạt động, bước Bind cần trạng thái từng tướng từ server. Thiếu trạng thái thì dừng với `hero_skill_state_unverified`. C# xử lý quy tắc HeroInfo cấp kỹ năng 1 theo thứ tự thức tỉnh, thay thế, Tinh Hồn của chủ tướng và hợp kích. Đạt tối đa vàng hoặc ám kim bỏ nhánh thức tỉnh. Tối đa ám kim bỏ cả hợp kích. Kiểm lại kỹ năng trước khi trừ lượt. Chưa có nguồn trạng thái thật cho các nhánh này. Chọn đúng ID không đồng nghĩa engine hỗ trợ mọi hiệu ứng của kỹ năng.

Trong bản Dev build với `-SkillReader`, tệp `battle_skills.request` đặt cạnh `gameplay_catalog.request` cần cùng mã hex thường 32 ký tự, một LF rồi các ID thập phân cách nhau bằng dấu phẩy, không có LF cuối. Giới hạn 3.072 byte và 256 ID sau khi thêm con. Mã phải mới cho mỗi lần xuất. Bản mặc định không mang bảng skill hay module đọc bổ sung.

Chỉ dùng các bản ghi đã được cấp quyền. Đầu ra chung `gameplay-catalog-<mã>.json` giữ mảng rỗng và số lặp. Nếu sai cấu trúc một dòng, bỏ cả nhóm và ghi `battleSkillsUnavailable`. Mã không khớp sẽ bỏ qua yêu cầu. Trước khi nhập riêng, kiểm nguồn rồi lấy đúng hai trường `version` và `battleSkills`. Chưa xác minh reader native. Không dùng bản chiếu số để suy luận điều kiện Lua.

Với kỹ năng loại 3, chỉ thêm `trigger` khi cả `trigger_condition_lua` và `act_success_lua` đều là chuỗi rỗng tường minh. Các trường số gồm `condition` dương, `damageType` không âm, `revive` và `motion` bằng 0 hoặc 1, `roundLimit` không âm nếu có (mặc định 100.000). Motion biểu thị có ID, gồm cả ID 0 theo Lua. Reader bỏ khối trigger nếu chưa đủ căn cứ. C# từ chối xử lý cả sự kiện trước khi lấy số ngẫu nhiên nếu trong nhóm có kỹ năng kích hoạt thiếu khối này.

Khối `trigger.target` theo bảng target của fightBaseData gồm `id`, `type` 1 hoặc 2, `area` 1–4 hoặc 7–10, `removeCaster` 0 hoặc 1, `special` 0–21, `number` tùy chọn và `range` rỗng hoặc 81 số nhị phân. Chỉ dùng ID 101 mặc định nếu trường phạm vi có mặt và rỗng. Một ID phải có cùng định nghĩa trong toàn bộ lần nhập. Không tự suy ra quy tắc từ ID. Bản Dev -SkillReader kèm cả skill.db và fightBaseData.db. Bản mặc định không đóng gói hai bảng này.

`trigger.opposeDebuff` là kết quả kiểm điều kiện Lua. Khi reader xác nhận dùng bộ chuyển đổi mặc định, ô rỗng thành nil nên xuất 0, giá trị số kể cả 0 đều cho kết quả 1. Nếu thiếu bằng chứng, bỏ trường này. Khi đang bị cấm kích hoạt mà thiếu dữ liệu, server dừng trước khi lấy số ngẫu nhiên. Số lượt né bắt buộc chỉ nhận đầu vào đã xác minh. Không lấy giá trị chưa đọc được làm số lượt vô hạn.

Chỉ dùng trạng thái từng trận. Không ghi bộ đếm vào Player DB. BindRanges chọn một lần theo thứ tự đầu đợt và giữ đúng đối tượng vai trò. Thiếu phạm vi sẽ chặn bước này. Hệ thống gọi phải cung cấp thứ tự chủ sở hữu, dữ liệu đội đối thủ, trạng thái buff và RNG. Kiểm thử dùng đội tổng hợp. Chưa tự tạo các đầu vào này từ trận thật.

### Mục tiêu của kỹ năng chủ động

Kỹ năng loại 1 và 2 có thể khai báo `target` cùng cấu trúc với `trigger.target`. Reader đọc `target_id` tường minh, không thay bằng 101 khi thiếu. Khi nhập, các kỹ năng chủ động và kích hoạt dùng chung chỉ mục target và phải thống nhất định nghĩa cho mỗi ID. Catalog cũ không có trường mới giữ nguyên revision.

Đợt PvE tự chọn mục tiêu cần đủ quy tắc cho mọi kỹ năng, vị trí chiến đấu 0–24, cờ chủ tướng, nguồn chỉ số và bộ sinh số của đợt. Tính lại theo HP, nộ và tướng còn sống trước mỗi chiêu. Server chỉ chấp nhận phản ứng nội bộ theo đúng ID và thứ tự đã chọn. Chưa hỗ trợ chọn xác, quân sư, thay mục tiêu bằng buff hoặc chọn ngẫu nhiên qua hai cột chưa rõ thứ tự.

### Kỹ năng nộ trong lượt PvE

Với kỹ năng loại 1, có thể cung cấp đồng thời `channel` và `rageCost` là hai số nguyên không âm. Reader Dev chỉ xuất khi cả hai trường gốc có giá trị số. Thiếu cả hai vẫn đọc được catalog cũ và giữ mã SHA-256 cũ. Từ chối cặp thiếu một trường, giá trị âm hoặc khai báo cho loại khác. Không xếp hành động có kỹ năng nộ chưa rõ chi phí hoặc kênh.

Ngưỡng vào hàng đợi là 100. Kênh 3 yêu cầu máu của phe dùng kỹ năng không vượt 80%. Khi có mục tiêu và vượt kiểm tra trạng thái, áp dụng phí thấp hơn giữa chi phí kỹ năng và mức thay thế đã xác minh nếu có. Giới hạn lượt dùng được tính ở bước điều phối trước đó. Chưa dùng dữ liệu hiển thị đội quái để suy ra chỉ số, máu hoặc nộ ban đầu.

### Buff có hiệu lực ngay

Nhập `battleBuffs` cùng `battleSkills` trong một revision. Khi có nhóm buff, phải đủ chính xác tập ID trước và sau kỹ năng. Kiểm `id` ở buffer, `effectState` ở buff_condition. Không cho thay thế nhóm đã duyệt bằng bản thiếu ID. Định dạng cũ chỉ có danh sách kỹ năng vẫn đọc được.

Hiện chỉ nhận bản chiếu số đã rà soát cho `effectTrigger=0`. Các trường cần có gồm jingli, banCommon, banAngry, banTrigger, force và durations theo thứ tự [số vòng, trọng số]. Giới hạn ở trạng thái cơ bản 1, 4, 5, 9, 10, 13 và né 163. Với 163, cần unlimited bằng 1 hoặc unlimited bằng 0 kèm charges. Ví dụ tổng hợp ở VerifyBattleImport trong OwnedAssetTests. Reader Dev chưa tự xuất nhóm này.

| sameCastType | Cách xử lý trong nhóm trạng thái đã hỗ trợ |
|---|---|
| 1 | Cùng tồn tại độc lập. |
| 2 | So theo prototype, priority rồi tích baseCount và số vòng còn lại. Loại ứng viên có ưu tiên thấp nhất, khi bằng nhau xét khóa lớn nhất trước. Phải biết prototype của tất cả bản ghi và số đếm của ứng viên có thể hòa ưu tiên. |
| 3 | Cùng ID thì tăng baseCount và nạp lại thời hạn. |
| 4 | Cùng ID tối đa limit bản. Chỉ thay nếu thời hạn mới dài hơn bản ngắn nhất, hòa thời hạn cũ thì chọn khóa nhỏ nhất. |
| 5 | Cùng ID thì tăng thời hạn. Cả 3 và 5 đều đặt về 2 nếu thời hạn ban đầu bằng 1. |

BuffImmunity nhận trạng thái miễn nhiễm có sẵn theo type, specialImmune, ID hiệu ứng, ID buff và danh sách bẩm sinh. Khi truyền null, bên gọi phải đã xét miễn nhiễm. Chưa xử lý tiêu hao lượt miễn nhiễm, biểu thức động, kích hoạt theo sự kiện, điều kiện xóa khác hoặc thay đổi thuộc tính. Không dùng dữ liệu thử để bật giao dịch thật.

### Phát lại một đợt PvE trực tiếp

[Migration 015](Migrations/015-campaign-replays.sql) bổ sung bảng tùy chọn theo battle_id, không tạo lại báo cáo từ số sao cũ. Bản ghi do server tự tính gồm đầu vào, seed, revision kỹ năng, biến động từng lượt và chuỗi RNG. Ghi cùng transaction thắng ải. Digest gắn với ID trận và trạng thái cuối. Cần sao lưu cả hai DB, bao gồm các revision kỹ năng cũ.

Lịch sử trả thêm hasReplay để chỉ sự hiện diện của bản ghi. GET /api/local-dev/v1/campaign/replays/{battleId} nhận UUID dạng D và chỉ trả lượt đã tái tính khớp cho chính chủ. Trả 404 nếu không có bản ghi của tài khoản, 409 nếu digest hoặc kết quả tái tính sai. Không gửi seed, dữ liệu gốc của đơn vị hoặc cấu hình nội bộ. Không có API nhận phán quyết hay cấp thưởng từ replay. Đầu vào trận và sao hiện chỉ thử bằng dữ liệu tổng hợp.

### Hệ số PvE cho kỹ năng trực tiếp

Trong bản Dev có `-SkillReader`, yêu cầu đọc kỹ năng trực tiếp có thể trả thêm `attack` và nhóm `battleDamage` từ hàng 1 của `fightBaseData.battle_config`. Chỉ giữ nhóm này cùng `version`, `battleSkills` và `battleBuffs` tương ứng sau khi xác minh nguồn. Nếu có `battleDamageUnavailable`, không dùng giá trị mặc định. Giữ nguyên revision cũ.

- `critical`, `parry`, `hit` theo thứ tự số chia dương, số chia đối kháng, ngưỡng dưới, ngưỡng trên. Bạo kích và trúng có thêm hai giới hạn tuyệt đối. `physical` và `spell` mỗi nhóm hai hệ số. `commonTeam` và `rageTeam` tra theo số đích bắt đầu từ 1.
- `floatingDamage`, `environmentLimit`, `shatterDefense`, `dodgeReduction` giữ nguyên đơn vị trong bảng. Thiếu hệ số của đích đang xét sẽ chặn tính sát thương khi có cộng thêm từ đội.
- `attack` giữ `damageType` cùng các cờ 0 hoặc 1 cho `skipDodge`, `skipCrit`, `skipParry`, `special`, `replaceBase`. Hai cờ cuối phản ánh điều kiện Lua, kể cả số 0 hiện diện trong dòng gốc. Không chạy biểu thức từ bảng.

Catalog dùng cùng revision với kỹ năng và buff. Nhập lại thiếu nhóm đã có hoặc thiếu kỹ năng trực tiếp đã dùng sẽ hủy transaction. Dữ liệu kiểm thử tổng hợp chỉ dùng trong test. Chưa xác minh native hoặc dùng để trả thưởng.

### EXP chủ tướng sau thắng ải thường

Trường `stage.normalPlayerReward` lấy từ `strongh.normal_player_reward`. Thiếu giá trị sẽ chặn chuẩn bị và quyết toán. Giá trị 0 tường minh cho phép thử lượt và thể lực không kèm EXP. Khi giá trị dương, chuẩn bị trận trả về `LevelRevision` của `hero_exp` và `ProjectedVictory`. Ghi thắng kiểm lại revision và tính lại trong giao dịch. Gửi lại đúng biên nhận đã lưu không yêu cầu catalog còn hoạt động. Dùng `levels.playerLevelLimit` từ `current_config.current_version_lv_limit`, tra đường EXP bằng template chủ tướng và `exp_id`. Chưa có quy tắc EXP tinh anh được xác minh.

`quote.playerExp` trong GET campaign là chuỗi thập phân bằng cấp hiện tại nhân thưởng thường, trước giới hạn cấp. Lua chỉ hiển thị khi khớp với reader. Số thực nhận nằm trong kết quả ghi thắng. Đọc thông tin ải không cấp EXP.

### Kiểm điều kiện càn quét

Reader xuất `campaign.sweepItemId` từ `current_config.sweep_item` khi có ID hợp lệ. Import đối chiếu mẫu vật phẩm gốc hoặc item đã kiểm trong content pack. Thiếu ID chưa đủ căn cứ để cho càn quét miễn vé.

Importer tách `sweepItemId` trước khi băm dữ liệu chương. `campaign_sweep_rules` gắn revision vé với revision chương và ID vé có thể null. Mỗi lần nhập campaign chuyển cả hai revision trong cùng transaction. Khi bỏ trường vé, importer chọn lại chính sách chưa biết ID. Bản ghi cũ có ID nhúng tiếp tục được đọc khi chưa có khóa `campaign_sweep`. Không tự chuyển tiến độ của bản cũ từng băm chung cả ID vé. Cần thử trên bản sao trước khi thay catalog.

GET campaign trả `configRevision` và `sweepRevision` riêng. Liên kết sai hoặc hash vé lệch sẽ bỏ thông tin vé. Để quay lại, nhập lại tài liệu đã duyệt và đối chiếu hai khóa trong revisions.json cùng `campaign_opponents`. Khi quy tắc chương thực sự thay đổi, vẫn chặn tiến độ lệch phiên bản.

GET campaign đọc vé, thể lực, sao và lượt của cùng nhân vật trong một transaction. `quote.sweepLabel` là số ghi trên nút. `quote.sweep` kiểm nút 46 rồi 45, thể lực, ba sao và vé cho lần gửi đầu. `quote.quickSweep` dành cho ải thường có hạn mức 99, kiểm nút 288, ba sao rồi thể lực. Chỉ áp dụng ngưỡng cấp trong lịch mở đã kiểm revision. Chỉ có vé theo lô thì trả `ticket_unverified`. Chưa xác minh bảng rơi, sức chứa túi theo từng vật phẩm và cách trả thưởng nên dừng ở `drops_unverified`. Không có thao tác trừ vé hay cấp thưởng trong các kiểm tra này.

Trong transaction V4-014, kiểm chủ tướng cùng template, cấp và tổng EXP với nhân vật. Cộng hệ số ải nhân cấp trước trận, giới hạn tổng EXP tại ngưỡng cấp tối đa. Lưu đồng thời `characters`, `hero_instances`, lượt, thể lực và biên nhận. API lịch sử đọc `progress.level`, `progress.exp` và `progress.appliedExp` trực tiếp từ biên nhận cùng chủ sở hữu. Không tự suy ra EXP cho lịch sử cũ. Khi đổi revision chương, thử đối chiếu tiến độ trên bản sao trước, không sửa revision người chơi để bỏ qua kiểm tra.

### Bán vật phẩm thường

Trong catalog gameplay, `itemSales.limit` là số dòng tối đa một giao dịch từ `current_config.sell_item_limit`. Mỗi dòng `items` cần `templateId` duy nhất thuộc item_normal hoặc item_direct, `sell=1`, `currencyType=1` và `unitPrice` nguyên dương. Reader Dev chỉ chiếu một bộ `1|0|giá` cho bạc. Kiểm nguồn và giới hạn trước khi nhập. Quy tắc lưu trong `item_sale_rules` của DB config, kích hoạt bằng `active_config.item_sales`.

GET `inventory/bag` cung cấp revision và giá. POST `inventory/sell` chỉ nhận ID, số lượng dự kiến của cả chồng, hai revision và mã yêu cầu. Server đối chiếu từng chồng trong cùng transaction với ledger, biên nhận và số dư. Không bán lô có thời hạn, không định giá thay cho dòng thiếu dữ liệu. Không cần migration DB người chơi.

### Mở nhanh rương cố định

Reader Dev xuất `oneClickObservations` từ cờ đầu `bag_type=2|1` và `current_config.open_num_limit`. Quan sát không kích hoạt giao dịch. Sau khi đối chiếu, nhập `oneClickBoxes` gồm `limit` nguyên dương và `templateIds` duy nhất cùng nhóm `directUse`. Chỉ nhận fixedUnrestricted có limitUse=false, không có ngày chờ hoặc giới hạn ngày. Cả hai nhóm dùng chung revision. Catalog cũ dạng mảng vẫn đọc được và giữ nguyên hash. Nhập lại directUse riêng sẽ tắt mở nhanh.

Trong bản Dev, GET `inventory/bag` trả các chồng thường có thể dùng hết theo thứ tự ID của túi, tối đa limit loại. POST `inventory/open-boxes` nhận `stacks` theo đúng thứ tự vừa xem, `revision`, `configRevision` và `requestId`. Server kiểm lại trong transaction rồi dùng quy tắc thưởng hiện có. Mỗi loại có một dòng cấp thưởng riêng dưới một biên nhận chung. Kiểm sức chứa khi cấp và hoàn tác cả nhóm nếu thất bại. Số lượng, thứ tự và phần thưởng máy chủ gốc chưa được xác nhận. Không áp dụng cho lô, hộp chọn hoặc rương ngẫu nhiên.

### Duyên tướng trong catalog chỉ số

Đối chiếu `unionObservations` của reader Dev trước khi nhập. `attributes.heroes[templateId].unionIds` giữ thứ tự liên kết của tướng. `attributes.unions[id]` dùng chung cho các tướng, chứa `type`, `members` và `additions` là danh sách cặp ID chỉ số và giá trị. Không tự tải từ ID. Khi nhập lại phải giữ đủ các liên kết đã xác minh. Không thêm trường vào bản cũ khi không dùng duyên.

Loại 1 cần toàn bộ use_ids. Loại 4 cần groupUserId ra trận và đủ conditionNum trong members lấy từ condition_ids. Đội chính đưa cả templateId và prototypeId vào tập đối chiếu. Loại 2 dùng ít nhất một trang bị thường trong use_ids trên chính tướng. Thứ tự cộng theo HeroAttrInfo là trang bị trước rồi đến tướng. Chưa hỗ trợ thần binh, trợ chiến hoặc ô bạn đồng hành.

API roster và formation/snapshot trả `evaluatedUnionIds` và `activeUnionIds` trong attributes. ID ngoài tập đã đánh giá chưa có kết luận. Các giá trị thuộc thành phần chỉ số đã xác minh, chưa đại diện toàn bộ lực chiến.

### Đặt, thay và đổi ô chính

Snapshot trả configRevision của lịch mở sáu ô. Java chuyển giá trị này vào yêu cầu đặt hoặc đổi ô. Client cũ có thể bỏ trường này, khi đó server vẫn kiểm lịch hiện hành. Khi lịch thay đổi hãy đọc lại snapshot.

Trong asset_receipts, khóa formation-<revision trước ghi> thuộc từng nhân vật. Một revision chỉ có thể thực hiện một lần thay đổi. Kiểm loại lệnh, nội dung, lịch và ô hiện tại trước khi chấp nhận retry ngay sau ghi. Biên nhận ghi cùng transaction với đổi ô, liên kết trang bị và revision. Trường hợp mất biên nhận của bản cũ hoặc có thay đổi khác sau đó phải đọc lại snapshot. Đặt cùng tướng ở cùng ô với revision hiện tại và không yêu cầu thay ai giữ nguyên dữ liệu.

### Bố trận chiến đấu

Khi có dữ liệu được duyệt, nhập `battleGrid` cùng `battleSkills` và `battleDamage`. Sáu số nguyên khác nhau trong khoảng 0–24 là vị trí bên mình trên lưới chiến đấu 5×5, theo thứ tự ô panel 3, 6, 9, 2, 5, 8. Thay bảng tạo revision kỹ năng mới. Không bỏ bảng đã kích hoạt khi thay bộ quy tắc. Hiện chưa có bảng quy đổi đã xác minh cho 1.4.4199. Không suy ra từ thứ tự hành động hoặc công thức chọn hiệu ứng.

Trước khi ghi chiến thắng, server đối chiếu tướng, ô, cấp mở và revision trong giao dịch của người chơi. Có bố trận lưu hoặc lịch mở ô mà thiếu bảng thì chặn thanh toán. Biên nhận cũ vẫn đọc được. GET replay trả thêm `positions` gồm actor, enemy, position và cell theo revision trận. Ô đối phương và ô chưa xác minh của bản ghi cũ có giá trị null. ID sở hữu của tướng chỉ nằm trong dữ liệu nội bộ.

FormationProxy đọc arrangement và max_hero từ current_config. Bản chiếu Dev đặt hai chuỗi này trong lineupObservation để đối chiếu riêng. Chỉ sau khi duyệt mới đưa vào fields của bản cấu hình nhân vật được đăng ký. Mỗi phần tử arrangement là cấp mở và vị trí cách nhau bằng |, các phần tử cách nhau bằng dấu phẩy. Hiện chỉ hỗ trợ sáu vị trí của FormationPanel. Thiếu lịch thì snapshot không có bố trận khả dụng và API ghi trả arrangement_unverified. Không suy ra lịch từ battle_number_limit.

GET formation/snapshot trả formation.lineup gồm configRevision và cells theo thứ tự 3, 6, 9, 2, 5, 8 của FormationData. ID tướng dạng chuỗi, ô trống là null. POST formation/lineup nhận requestId, revision hồ sơ, configRevision của bố trận và heroes là sáu ID nguyên 64 bit theo thứ tự trên, dùng 0 cho ô trống. Kiểm đúng tập tướng đã ra trận, bắt buộc nhân vật chính, không trùng và không ở ô khóa. Lưu mode battle trong formation_slots bằng giao dịch có biên nhận. Không đổi trang bị hoặc mode main. Khi thay hoặc rút tướng, bỏ vị trí của tướng cũ. Đề xuất ô trống trên Dev chưa được ghi cho đến khi quay lại và nhận phản hồi thành công.

### Thông tin ải và chi phí thể lực

Trong campaign_rules, StageRule nhận thêm entryCost từ stamina_cost_lose và requiredLevel từ level_require. Cả hai tùy chọn, bỏ qua khi null để giữ cách tuần tự hóa catalog cũ. Không thay schema. EntryCost phải nằm trong đoạn từ 0 tới winCost. Reader chỉ xuất quan sát hợp lệ. Cần kiểm bản nhập trước khi thay revision có tiến trình người chơi.

GET `/api/local-dev/v1/campaign` trả quote cho ải đã mở có winCost, trừ ải hướng dẫn. Số dư execution, lượt chưa hết hạn, sao và cấp nằm cùng snapshot SQLite. WinRemainder là phần chênh lệch còn lại sau phí ban đầu theo CopyProxy. Nếu thiếu phí ban đầu thì không suy ra phí bằng 0. Nhãn sweepLabel tuân theo BaseCopyInfoSprite. Khi không đủ một lượt, nhãn có thể vẫn khác 0. Kiểm affordable độc lập với nhãn. Mọi trường đều chỉ phục vụ hiển thị.

Chưa thu trước trận. Phát trận và ghi thắng từ engine yêu cầu cả entryCost và requiredLevel. Server kiểm lại cấp, phiên bản, đội hình và lượt trong transaction trước khi trừ toàn bộ phí thắng đúng một lần. Đường kiểm thử kết quả cũ không có sơ đồ bố trận vẫn đọc catalog đời trước. Không cộng thêm entryCost. Chưa có chứng cứ về giao dịch phía server khi thua hay hủy giữa trận. Không dùng báo giá hoặc kết quả do client khai để trừ phí.

## Trạng thái chiêu mộ

[Migration 017](Migrations/017-recruitment-counters.sql) bổ sung recruitment_counters theo nhân vật và nhóm. GET `/api/local-dev/v1/recruitment` yêu cầu đăng nhập và nhân vật. Thiếu catalog trả 503. Thiếu bộ đếm, lệch revision hoặc thời điểm trong tương lai thì trường display là null và có mã trạng thái theo nhóm. Không có thao tác cấp lượt hoặc rút tướng. Đến hạn chỉ đưa đồng hồ về 0.

Nhóm config `recruitment` lưu trong recruitment_rules. Chỉ hỗ trợ VIP 0 và ID 1, 2 của bảng raffle. Thứ tự pools không làm đổi revision. Giữ nguyên thứ tự intervals vì mốc xuất hiện trước thắng khi cùng khoảng cách. Giá trị beforeMilestone là số lần trước lần đạt mốc, 0 ứng với lần tiếp theo. DisplayQuality dùng cho hiển thị. Không dùng trường này để suy ra vật phẩm, tướng hay xác suất. File recruitment.fixture.json dưới Server/tests chỉ dùng kiểm thử. Thiếu chính sách thực thì giữ drawSupported=false.

`recruitment.costs` là danh sách tùy chọn theo poolId. Mỗi nhóm có single, multi và firstDiscount tường minh. Mỗi loại dùng item dạng templateId và quantity, có thể thêm token. Nhóm cao cấp có thể khai báo multi.firstToken khi có giảm giá. GET trả single rỗng khi đang miễn phí, nếu không thì ưu tiên item đủ số lượng rồi mới xét token. Multi không áp dụng lượt miễn phí. IfFirstDiscount chỉ là giá có điều kiện, chưa xác nhận quyền hưởng. Owned là chuỗi số thập phân cộng lượng trong túi, không biểu thị số lượng được phép chi tiêu. Bộ đếm gắn với hash quy tắc bỏ phần costs. ConfigRevision là hash đầy đủ. Khi thiếu nguồn phí chỉ trả thông tin bộ đếm đã xác minh.

Bộ nhập chiêu mộ nhận tên trường camelCase và số JSON đúng kiểu. Kiểm tra bản ghi lưu sẵn trước khi kích hoạt lại một revision. Nếu cùng mã nhưng khác nội dung, giao dịch bị hủy và giữ bản đang hoạt động. Khi đọc, server kiểm tra client_build, source_kind và SHA-256 của chuỗi JSON đã lưu theo UTF-8. Nếu lệch, GET trả 503 recruitment_unverified cho nhân vật hợp lệ. Dùng bản sao đã kiểm chứng để khôi phục, không sửa hash cho khớp nội dung lỗi. Đây là kiểm tra tính nhất quán, quyền sử dụng và tính xác thực của đầu vào vẫn phải được xác minh riêng.

## Mốc V4 ngày 17/12/2026 · EXP và mở khóa

EXP tích lũy và phần cộng thực tế dùng Int64 trong hồ sơ và biên nhận. Hai cột exp của characters và hero_instances đã dùng INTEGER, không cần đổi schema. Không đổi cách tính, không cấp EXP khi xem trước. Đường 1 của hai template chính đạt 3.118.388.695 tại cấp 230. Dữ liệu này khác định mức cấp tướng đồng hành và không cấp quyền tự nhận quà.

ConfigCatalog xác minh toàn bộ revision function_node cho cả lịch HUD và tra cứu từng node. Nếu dữ liệu đã lưu không khớp, từ chối kích hoạt lại. Không chiếu điều kiện ải hay VIP thành cấp. Bản nhập có require_mission_id khác rỗng bị từ chối đến khi có quy tắc nhiệm vụ đã xác minh. Bản xuất hiện tại có 270 điều kiện cấp và 11 điều kiện ải. Phân loại này chỉ dựa trên các trường đã xuất.

Reader Dev đã xuất 15 nhóm được kiểm và nhập riêng. Vị trí chiến đấu lưu mode battle, tách mode main. Bảo toàn 9 cặp arrangement trong quan sát gốc, chỉ dùng 6 vị trí thuộc attack_sep_list theo thứ tự 3,6,9,2,5,8. Không suy ra lưới PvE từ các cặp này. Xem checkpoint trong TASKS.md để tra hash và giới hạn.
