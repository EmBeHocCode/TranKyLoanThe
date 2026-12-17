# G15 — Đóng gói release độc lập và nghiệm thu tổng thể

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G01–G14 đã nghiệm thu; mọi blocker ảnh hưởng release được giải quyết hoặc chủ dự án phê duyệt loại trừ rõ
- Kết quả cần đạt: Bản release game hoàn chỉnh trong scope đã duyệt, có thể chạy trên máy sạch và bảo trì/cập nhật độc lập.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G15.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Tận dụng BuildRelease, BuildServer/Client, RunServer, StopServer, BackupDatabase, RunTests, script hiện có. BAT chỉ launcher PowerShell, không implementation song song.
- Target `Release/<version>/`: Server/GameServer.Host.dll (+ dependencies), Client/Gameplay.apk, Config/Server & Gameplay, Database/catalog.sqlite3, Resources/manifest.json, Runtime/{Players,Config,Logs,Backups}, Scripts, Tools, deployment.json, StartServer.bat, StopServer.bat, BackupDatabase.bat, README.md. Điều chỉnh tên thực tế có lý do.
- Fresh Player DB, config DB, schema/migrations/seeds, authorized resources, version/source commit/binaries/catalog/resource manifests, checksum immutable vs editable config. Không bỏ integrity để cho sửa config. Không đóng gói fixture, DB thật, credential, backup hoặc tài nguyên không có quyền.
- Hướng dẫn đổi IP/port, localhost/LAN/VPS, cập nhật config và content, backup/restore, rollback, dependency máy mới, logging. Chỉ thử isolated; triển khai host chính cần quyền riêng.
- Full regression: server-authoritative, transactions, auth/session/ownership, build clean, native UI/UX, fresh-account loop, feature unlock, PvE/social nếu thuộc scope, localization, restart, mất kết nối. Đối chiếu toàn bộ I–XIV, A1–A7, XV và ma trận.
- Tạo release checklist và báo cáo final; nếu ký APK, MSI hoặc môi trường đích chưa kiểm, ghi rõ chưa đạt mục liên quan, không gọi full deployment accepted.

## 2. Thứ tự triển khai

1. Khóa commit, catalog revision, client snapshot, target feature list và môi trường; đối chiếu ID chưa đạt, yêu cầu release và quyền sử dụng tài nguyên.
2. Build từ clean workspace với dependency hợp lệ; tạo package bằng script hiện có; verify manifest/checksum/version/endpoint/catalog compatibility.
3. Khởi động trên môi trường sạch cô lập, init DB mới, test config sửa được, backup/restore và rollback; kiểm không phụ thuộc DB/research/temp/local path ngoài tài nguyên được cung cấp.
4. Chạy full regression và fresh account trên đúng APK/server. Đi hết Main → ải → thưởng → dùng item → kiếm mảnh → ghép → đội hình → trang bị/nâng cấp → FC → tiến trình, logout/restart; kiểm các hệ thống mở rộng thuộc scope.
5. Rà package và Git, tài liệu vận hành, blocker và acceptance; không tự deploy production. Chốt version và bàn giao owner.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Build clean, package hoạt động độc lập, APK đúng chữ ký/endpoint/catalog; dependency và SHA/revision được ghi.
- [ ] Init player DB mới và load config DB, migrations/rollback/backup/restore được kiểm; không dữ liệu thật/fixture/secret trong release.
- [ ] Fresh-account native acceptance và regression toàn scope đạt, test fixture phân biệt rõ; không dùng GM để giả lập luồng tự nhiên.
- [ ] Tất cả ID Master Goal thực tế được đối chiếu: đạt, hoặc ngoại lệ được chủ dự án duyệt với ảnh hưởng rõ. Không coi ngoại lệ là đã hoàn thành tính năng.
- [ ] Tài liệu chạy trên máy mới, đổi config, thêm nội dung, backup/restore và rollback đủ; không cần temp research workspace.
- [ ] Checkpoint commit/push an toàn, release package lưu local đúng nơi; không push binary/APK vào repo trái quy tắc. Không gọi final accepted nếu còn gate bắt buộc.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không tự triển khai host chính, không migration DB thật, không tạo Goal vô hạn cho các update sau mốc freeze. Vấn đề phát sinh sau release vào chu kỳ bảo trì mới.

## 5. Liên kết phạm vi cũ

Master Goal release structure, BuildRelease, final acceptance, I–XIV, A1–A7, XV, localization và toàn scope còn lại.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G15.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
