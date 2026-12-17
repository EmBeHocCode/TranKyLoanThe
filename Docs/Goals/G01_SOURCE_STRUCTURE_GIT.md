# G01 — Chuẩn hóa source, cấu trúc và Git checkpoint

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: Không; tiếp tục từ workspace hiện tại, không clone đè
- Kết quả cần đạt: Cây source dễ bảo trì, có checkpoint chạy được và roadmap không còn xung đột thứ tự.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G01.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Kiểm tra `Client`, `Server`, `Resources`, `Config`, `Database`, `Runtime`, `Release`, `Tools`, `Scripts`, `Build`, `Docs`, `Reports` theo `Docs/TARGET_STRUCTURE.md` và cây thực tế. Không tạo thư mục rỗng để chạy theo sơ đồ.
- Giữ .NET 10, Modular Monolith, SQLite tách config/player, Cocos/Lua và Android Java Bridge; giữ một client chính, một nguồn authoritative cho từng thành phần.
- Xử lý các đường dẫn tuyệt đối bắt buộc có thể cấu hình, tham chiếu build, .gitignore, ownership, module boundaries; tách source khỏi log, cache, APK, DB vận hành, tài nguyên tham chiếu và output.
- Chỉ tách AssetCatalog, SqliteAssetRepository, LocalServer.java, formation_controls.lua hoặc thành phần lớn nếu có lợi ích cụ thể, dependency rõ và kiểm thử chứng minh; không refactor hàng loạt.
- Chuyển điều phối sang một Goal đang chạy. Sửa đúng mục ưu tiên `UI/UX First` trong TASKS.md nếu còn tồn tại; cập nhật AGENTS.md tham chiếu bộ Goal; giữ ID, lịch sử và các tiêu chí kiến trúc từ Goal cũ.
- Đối chiếu toàn bộ ID I–XIV, A1–A7, XV và các ID bổ sung có thật trong TASKS.md/FEATURE_MATRIX.csv với các Goal mới; đánh dấu ID chưa có nơi phụ trách để bổ sung vào backlog, không làm mất phạm vi. Tận dụng bảng hiện có, không tạo tracker cạnh tranh.

## 2. Thứ tự triển khai

1. Đọc Git status/branch/remote, xác định thay đổi chưa commit và phiên đang sửa. Không stash/xóa/reset thay đổi người khác. Xác định checkpoint hiện hành, ghi lại trạng thái build/test có sẵn.
2. Đối chiếu cây target với cây thật, lập danh sách thay đổi có lý do và giới hạn nhóm việc; ưu tiên lỗi đường dẫn, trùng source, dependency, build và dữ liệu runtime. Giữ nguyên cấu trúc đã đạt.
3. Nếu cần di chuyển, thực hiện từng nhóm có dependency, cập nhật reference và thử build/test tương ứng; bảo toàn dữ liệu gốc và backup. Không đụng DB vận hành.
4. Thiết lập cơ chế handoff, quyền ghi một phiên, Goal ID hiện hành và liên kết tài liệu. Chốt các ID chưa phân loại; lưu chuẩn cấu trúc hiện có thay vì nhân bản tài liệu.
5. Build server và Dev từ môi trường sạch hoặc thư mục thử riêng có dependency được phép. Kiểm DB fresh và migration/rollback bản sao; nếu MSI được phép, smoke test các luồng đã chạy trước đó, không đòi gameplay chưa có phải hoàn tất ở G01.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Đường dẫn, build, module ownership và cấu trúc được xác minh; sai khác target có lý do trong SOURCE_STRUCTURE.md.
- [ ] Không mất tiến độ, không có implementation song song hoặc dependency mới không cần thiết.
- [ ] Server build và test hồi quy phù hợp đạt; Dev build và smoke test không suy giảm chức năng đã có; ghi rõ giới hạn MSI nếu chưa được phép.
- [ ] Config DB/player DB tách biệt, dữ liệu bản sao còn nguyên, backup/rollback xác minh đối với thay đổi cấu trúc/migration nếu có.
- [ ] Tất cả requirement ID thực tế được giữ và có Goal chịu trách nhiệm hoặc backlog được chỉ rõ; TASKS/AGENTS không còn yêu cầu chạy Master Goal toàn khối đồng thời.
- [ ] Git checkpoint, push được phép và bàn giao cụ thể. Nếu workspace vốn đã đúng chuẩn, chốt bằng chứng và chỉ sửa điều phối; không kéo dài để refactor cho đẹp.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không triển khai gameplay mới, không cập nhật toàn bộ HUD, không làm GM Tool, không phân tích lại toàn bộ client hoặc sắp xếp lại file vật lý Cocos chỉ để đẹp.

## 5. Liên kết phạm vi cũ

Master Goal: tổ chức source, module, dependency, kiến trúc, Git, bảo toàn tiến độ; các phần cấu trúc I–VIII, A1–A7 theo ID thực tế. Chuẩn đích nằm trong Docs/TARGET_STRUCTURE.md và bản nguồn lưu ở Reference.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G01.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
