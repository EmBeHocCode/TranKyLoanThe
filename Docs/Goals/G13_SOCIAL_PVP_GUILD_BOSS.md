# G13 — Bang hội, Khiêu chiến, PvP, Boss và xếp hạng

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G09–G12 đã nghiệm thu; battle và LC đáng tin cậy
- Kết quả cần đạt: Các mode cạnh tranh/xã hội thuộc scope hoạt động trên server riêng, có quyền, tiến trình và thưởng hợp lệ.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G13.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Guild membership, role/permission, join/leave, hoạt động bang và các nhánh đã xác minh; Arena/PvP, đối thủ, đội hình snapshot, lượt/season/ranking/reward; Boss/raid, schedule, HP instance, contribution và phân thưởng nếu thuộc baseline.
- Tận dụng battle engine, attributes, reward, mail, mission, economy, catalog hiện có; không dùng client-declared kết quả hoặc lực chiến để quyết định thưởng.
- Kiểm concurrency, ownership, quyền guild, stale revisions, rate/attempt limits, period reset, tie-break theo rule, idempotency và anti-duplicate settlement.
- UI/HUD/Khiêu chiến/Bang/Ranking/nguồn nhận và điều kiện mở khóa; trạng thái offline/không đủ người/không có đối thủ hợp lệ cần xử lý đúng, không tạo người chơi giả làm chứng cứ.
- Chốt các mode cụ thể từ feature matrix trước khi triển khai; chia Goal con có gate nếu cần và chủ dự án duyệt.

## 2. Thứ tự triển khai

1. Đối chiếu baseline và authored design, chốt scope/rule mỗi mode, quyền và reward; xác định dependency chung.
2. Triển khai từng module server-authoritative theo dependency và giao dịch; dùng snapshot/version cho battle và ranking.
3. Kết nối UI client, mail/claim/reward, timer/season, navigation và localization. Không hardcode kết quả.
4. Test với ít nhất các tài khoản thử độc lập cần thiết, concurrency, invalid access, tie/reset, retry/rollback, restart; fixture riêng cho load/edge cases.
5. Nghiệm thu native từng mode đã khóa và regression các mode PvE/core.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Các mode trong scope thực hiện được các thao tác chính bằng tài khoản hợp lệ; server giữ authority và quyền.
- [ ] Ranking/season/attempt/HP/contribution/reward theo rule, không trùng thưởng, không lộ dữ liệu ngoài quyền.
- [ ] UI/HUD/notification đồng bộ; negative/concurrency/restart test và native evidence có đủ.
- [ ] Goal con nếu có đã được nghiệm thu, các mode chưa có căn cứ vẫn mở blocker đúng.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không triển khai thanh toán thật, tích hợp dịch vụ game gốc, hoặc truy cập tài khoản/dữ liệu ngoài project. Không mở lại refactor G01.

## 5. Liên kết phạm vi cũ

Master Goal Guild, Arena, Ranking, Boss, battle/reward; Gameplay First XI.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G13.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
