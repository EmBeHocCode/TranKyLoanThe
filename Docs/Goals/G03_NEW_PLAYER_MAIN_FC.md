# G03 — Khởi tạo người chơi, Main, đội hình và lực chiến ban đầu

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G01–G02 đã nghiệm thu; có shell và catalog cần thiết
- Kết quả cần đạt: Tạo tài khoản/nhân vật mới vào thẳng Lobby, Main có thật trong ô chủ tướng, có thuộc tính/lực chiến và lưu được.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G03.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Account/auth/session: đăng ký, đăng nhập, tạo nhân vật, chọn template Main và tên, tải lại nhân vật, đăng xuất/đổi tài khoản/hết hạn/reconnect; giữ bảo mật session, không log token/mật khẩu.
- Không tutorial bắt buộc. Kiểm `guide_id=10601`, `controls.resumeGuide()` và các dependency. Không giả hoàn thành tutorial, không cấp thưởng/clear giả. Giữ tài nguyên tutorial nếu cần sau.
- Tạo profile, Main instance cấp 1 (template đã xác minh), ô Main số 1 và vị trí chiến đấu hợp lệ theo quy tắc; ví, thể lực, túi, EXP, tiến trình, unlock, catalog revision. Các chỉ số tài nguyên khởi đầu là config được xác minh hoặc authored được duyệt, không mặc định cho nhiều tướng.
- Tướng khác không cấp đại trà; ưu tiên kiếm mảnh và ghép ở G06. Các tài khoản lỗi hiện có chỉ repair theo invariant, kiểm ownership và không reset/ghi đè ô hợp lệ.
- Sửa hiện tượng Main chỉ hiện model ở Lobby, ô Main trống ở Formation, thanh LC chưa có số. Lobby/Formation/Roster/Battle lineup phải cùng dữ liệu.
- Tính lực chiến Main và tổng đội hình khởi đầu từ Attribute Engine server, không dùng component score thay tổng. Các nguồn chưa mở khóa phải có trạng thái rõ, không tự cho 0 nếu chưa biết; cơ chế đầy đủ mở rộng G07/G12.

## 2. Thứ tự triển khai

1. Kiểm source mới nhất. Điểm điều tra lịch sử tại commit 36f0468: CharacterService, SqliteCharacterRepository.Create(), InsertHeroSql, formation_slots, FormationService.PlaceStarter(), LocalDevRoutes; character_flow.lua, town_formation.lua, formation_controls.lua, formation_candidates.lua, HeroAttributes.cs.
2. Xác minh đường tạo profile → roster → formation → HUD; xác định bước Main không được đặt và mọi trigger/route liên quan. Sửa trong luồng authoritative hiện có, ưu tiên transaction tạo nhân vật + Main + formation; không thêm hệ thống song song.
3. Thiết lập trạng thái bỏ tutorial theo thiết kế game riêng, xác định điểm vào Campaign hợp lệ cho G04, không ghi thắng giả. Chuẩn hóa starter config và quy tắc sửa tài khoản thiếu ô; bảo toàn DB bằng migration thử/bản sao nếu cần.
4. Tính và đưa chỉ số/LC khởi đầu đúng sang client. Render model/chân dung/cấp/phẩm/kỹ năng/thuộc tính ở màn Formation và dữ liệu nhất quán trong Lobby/Roster.
5. Thử fresh account với các Main template hợp lệ; retry tạo, login lại, restart server thử, kiểm session isolation, ô khóa/mở và dữ liệu persistence.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Tạo nhân vật mới không cần thao tác GM/SQL; vào Lobby trực tiếp, không bị tutorial giữ lại.
- [ ] Một Main instance hợp lệ duy nhất; ô chủ tướng và bố trận được tạo đúng, client hiển thị ở Lobby và Formation; roster/DB khớp.
- [ ] Hiển thị thuộc tính và LC ban đầu từ server; không nhầm LC một thành phần với tổng.
- [ ] Tài khoản mới có ví/túi/tiến trình hợp lệ, dữ liệu starter theo catalog revision; không cấp trùng khi retry/reconnect.
- [ ] Tài khoản cũ bị lỗi được sửa an toàn trong môi trường thử; dữ liệu đang đúng không bị thay đổi.
- [ ] Fresh account native Dev (khi được phép), logout/login và restart server thử đều bảo toàn trạng thái; các ca invalid ownership, session isolation, transaction rollback đạt.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không làm trọn bộ Campaign, ghép mảnh, shop, nâng sao, PvP hoặc hoàn thiện toàn bộ hệ thống lực chiến nâng cao. Chỉ triển khai dependency tối thiểu để Main cấp đầu hoạt động đúng; không kéo dài vì nguồn thuộc tính chưa mở.

## 5. Liên kết phạm vi cũ

Gameplay First III–V; Master Goal Character, Account, Formation, Attribute Calculator, IX.5, unlock/persistence. Mốc lịch sử 36f0468 chỉ là điểm tham chiếu, không mặc định source hiện tại.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G03.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
