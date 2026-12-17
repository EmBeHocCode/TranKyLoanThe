# G10 — Shop, Tửu Quán, chiêu mộ và giao dịch kinh tế

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G08–G09 đã nghiệm thu; nguồn tài nguyên và catalog ổn định
- Kết quả cần đạt: Mua/bán, làm mới shop, chiêu mộ và nguồn nhận qua kinh tế hoạt động thật, không chỉ xem giá.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G10.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Shop catalogs, currency, tồn kho, giá, giới hạn mua, điều kiện cấp/VIP/kỳ, refresh, quick buy, source navigation, transaction/receipts/rollback. Analyzer: xác nhận mua nhanh, làm mới cửa hàng; xử lý 22 số dư từng chưa xác minh theo source mới nhất.
- Tửu Quán/recruitment: pool, chi phí item/tiền, free count, cooldown/reset, discount, pity/milestone nếu áp dụng, server RNG, tạo hero hoặc mảnh theo rule, capacity, idempotency và history. Không bắt buộc quay để hoàn thành vòng đầu; giữ ưu tiên ghép mảnh.
- Kiểm `RecruitmentService`, `DrawSupported`, `recruitment.lua`, shop controllers, wallet, Reward, Inventory, Economy. Nếu vẫn read_only, triển khai mutation thật trước khi bật hỗ trợ.
- Các rule kinh tế dễ chỉnh bằng catalog; không giả tỷ lệ gốc, không triển khai thanh toán tiền thật trong Goal này. UI giá, xác nhận, thiếu tài nguyên, số dư, receipt, source và Back phải chính xác.

## 2. Thứ tự triển khai

1. Chốt shop/pool và giao dịch trong scope từ ma trận/Analyzer. Rà price/stock/refresh/counter rule và dependency wallet/catalog; ghi authored khi thiếu baseline.
2. Hoàn thiện mua nhanh/mua thường/làm mới/tồn kho và xử lý giá theo kỳ, phí và giới hạn. Dùng transaction chung, không trừ hai lần.
3. Hoàn thiện chiêu mộ trên server, pool/counter/RNG, trả reward thật; client animation/roster/mảnh dùng dữ liệu trả về. Chỉ bật DrawSupported khi đầy đủ.
4. Test các đường nguồn mảnh từ Tướng/Túi, shop tabs, popup, counter, duplicate request, out-of-stock, invalid pool, insufficient resource, reset/reconnect.
5. Native test dùng tài nguyên kiếm tự nhiên, kiểm trước/sau ví, tồn kho, receipt và tướng/mảnh.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Các shop/pool trong scope có giao dịch thật, nguồn nhận hợp lệ, UI/DB/receipt khớp.
- [ ] Mua nhanh và làm mới đúng phí/giới hạn; không cho giao dịch khi rule chưa có.
- [ ] Chiêu mộ free/paid bằng tài nguyên game theo rule, counter và kết quả authoritative, không nhận trùng; tỷ lệ/nguồn dữ liệu ghi rõ.
- [ ] Test ownership, insufficient funds, retry, rollback, restart và native; không tuyên bố read-only là hoàn thành.
- [ ] Không làm hỏng ghép mảnh và cân bằng tuyến đầu.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không thêm nạp tiền thật, hệ thống thanh toán, VIP quyền lợi toàn bộ, sự kiện hoặc PvP. Quyết định kinh tế lớn cần chủ dự án duyệt.

## 5. Liên kết phạm vi cũ

Gameplay First VI, VII, XI; Master Goal Economy, Shop, Recruitment. Analyzer: xác nhận mua nhanh, làm mới cửa hàng.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G10.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
