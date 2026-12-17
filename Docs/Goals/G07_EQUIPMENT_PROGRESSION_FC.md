# G07 — Trang bị, tăng trưởng tướng và vòng lặp lực chiến

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G06 đã nghiệm thu; tài khoản có tướng và nguồn tài nguyên
- Kết quả cần đạt: Tự kiếm đồ/EXP/nguyên liệu, nâng cấp, thấy chỉ số và lực chiến thay đổi thật; đánh tiếp được bằng đội hình mạnh hơn.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G07.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Tận dụng HeroProgression, HeroAttributes, HeroEvolution, EquipmentService, catalog, repository và controller đang có. Hoàn thiện cấp Main/cấp tướng/EXP, giới hạn, EXP dư, tăng cấp, tiến cấp, nâng sao nếu áp dụng giai đoạn đầu, trang bị thường, mặc/tháo/cường hóa/tinh luyện thuộc phạm vi đã khóa.
- Các nhánh Analyzer có bằng chứng chặn: nâng sao, tiến cấp tự động. Tích hợp thao tác single/auto đúng rule, kiểm vật phẩm/tiền/cost và level gate. Nếu tính năng mở ở giai đoạn nâng cao, ghi rõ phần dependency sang G12 thay vì tuyên bố đạt.
- Hệ thống thuộc tính chung: base/growth/flat/percent/conditional/final, trang bị, skill đã xác minh, nguồn đã mở; thống nhất thứ tự, làm tròn, weights, cap, revision. Không sử dụng riêng component FC như tổng HUD.
- HUD lực chiến, chi tiết tướng, Formation và Battle Engine cùng dùng snapshot authoritative. Thay đổi level/gear/formation phải cập nhật giá trị liên quan và persistence. Các nguồn duyên/trợ trận/thời trang/thiên phú nâng cao mở rộng G12.
- Nguồn EXP item, trang bị và nguyên liệu phải có đường nhận hợp lệ qua G04–G06 hoặc nguồn đầu game được khóa; không phụ thuộc GM.

## 2. Thứ tự triển khai

1. Chọn tuyến nâng cấp có dependency đầy đủ và catalog revision; rà cơ chế đã có, formulas và Lua/config. Xác định nguồn nào đã verified và nguồn authored được duyệt.
2. Hoàn thiện giao dịch tăng cấp/tiến cấp/nâng sao ở phạm vi đầu game, mặc/tháo/cường hóa/tinh luyện áp dụng, consume resource qua transaction/receipt.
3. Nối Attribute Engine, roster/formation/HUD và battle input; sử dụng chung source, cache invalidation/revision; xử lý trường hợp nguồn chưa xác minh, không điền giả.
4. Test biến thiên thuộc tính theo trước/sau cho từng thao tác, test cấp giới hạn, thiếu vật phẩm, invalid ownership, retry, rollback, reconnect/restart.
5. Chơi tài khoản từ G03 (hoặc tài khoản fresh đi cùng tuyến) kiếm tài nguyên, nâng cấp, đo LC trước/sau và vượt ải tiếp; không dùng fixture cho native gate.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Kiếm và mặc trang bị thật, dùng EXP/nguyên liệu, nâng cấp tướng và gear ít nhất theo tuyến đã khóa.
- [ ] Chi phí/EXP, ownership, level gate, tăng/giảm thuộc tính đúng quy tắc; tháo đồ hoặc đổi đội hình tính lại đúng.
- [ ] LC từng tướng và tổng đội hình nhất quán giữa UI/HUD/DB-derived snapshot/Battle Engine, không fake.
- [ ] Tài khoản tự tiến triển, đánh tiếp ải, reconnect và restart giữ dữ liệu; có bằng chứng trước/sau trên Dev MSI.
- [ ] Các thao tác tiến cấp/nâng sao/auto thuộc scope đã có native acceptance hoặc được ghi chưa đạt nếu thiếu dependency; các cơ chế nâng cao có Goal đích rõ.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không hoàn thiện toàn bộ hệ thống bổ trợ cuối game, PvP, bang, shop, thu hồi phức tạp. Không coi hoàn tất vòng đầu là hoàn thành Master Goal.

## 5. Liên kết phạm vi cũ

Gameplay First IV, VI–VIII; Master Goal Attribute Engine, Combat Power, Hero, Equipment, Progression, resource render, Battle Engine. Analyzer: nâng sao và tiến cấp tự động.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G07.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
