# G11 — Nhiệm vụ, thành tựu, quà, hoạt động, sự kiện, VIP và thư

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G08–G10 đã nghiệm thu
- Kết quả cần đạt: Người chơi có mục tiêu, tiến trình, nguồn thưởng định kỳ và mailbox hợp lệ.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G11.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Mission/daily/achievement: trigger từ sự kiện gameplay authoritative, progress, claim, conditions, daily/weekly/server-open reset và red dots; không ghi progress giả.
- Quà cấp/quà tiến trình, Activity/event schedule, reward tables, giới hạn lượt/period, điều kiện unlock, thời gian server, nhận một lần. VIP chỉ theo entitlement game riêng đã duyệt, không suy quyền từ UI; không bắt buộc thanh toán thật.
- Mailbox, attachment claim, expiry, đọc/xóa và quyền sở hữu, receipt; tránh nhận lại khi retry. Phần thưởng dùng Reward/Inventory/Economy hiện có.
- Tích hợp HUD/menu/tabs/popup, timer, chấm đỏ, thông báo, điều hướng, Việt hóa và trạng thái khóa. Giữ dữ liệu theo catalog revision và nguồn authored/verified.
- Phạm vi từng mode phải khóa từ FEATURE_MATRIX và report; không thêm vô hạn vì có sự kiện mới trong lúc Goal chạy.

## 2. Thứ tự triển khai

1. Chốt rule/event list từ baseline, Analyzer, TASKS. Xác định trigger và điều kiện, phân biệt server-open/day/period/timezone.
2. Kết nối event gameplay đã có vào mission/activity/achievement, progression, claim/reward/receipt; test không trigger khi thao tác thất bại.
3. Triển khai quà, mailbox và VIP entitlement phù hợp; giữ một nguồn timer/config, không duplicate counters.
4. Nối UI/HUD/notification; kiểm mốc trước/đúng/sau, expiry, timezone, reconnect, repeat claim và rollback.
5. Native test bằng tiến trình chơi thật, nhận quà/mail, nhìn số lượng và chấm đỏ đổi đúng; ghi các sự kiện mới phát hiện vào backlog Goal sau hoặc phiên bản sau.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Nhiệm vụ và thành tựu trong scope tiến triển từ hành động thật, có claim hợp lệ và phần thưởng chính xác.
- [ ] Quà/hoạt động/VIP/mail trong scope có rule, lịch, entitlement, claim, expiry và persistence; không cấp trùng.
- [ ] UI/HUD/timer/chấm đỏ/điều hướng nhất quán với server; localization phù hợp.
- [ ] Kiểm period boundary, invalid ownership, retry/rollback, native và restart.
- [ ] Không dùng fixture làm bằng chứng nhận quà thật từ chơi tự nhiên.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không triển khai thanh toán thật, quảng bá, spam, PvP, bang hoặc các mode ngoài scope đã khóa. Không làm lại Shop/Inventory.

## 5. Liên kết phạm vi cũ

Master Goal Mission, Achievement, Activity, VIP, Mail, Unlocks; Gameplay First XI. Các tính năng theo baseline/report phải được đối chiếu.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G11.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
