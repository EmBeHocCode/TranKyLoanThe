# Cutover Local Dev · SQLite V3

Cổng cố định `http://127.0.0.1:5104` chạy `GameServer.Host.dll` từ solution `Server/TranKyLoanThe.sln`. DB người chơi tại `Data/tranky-local.sqlite3`, DB config tại `Data/config-1.4.4199.sqlite3`. Migration v3 bổ sung bộ đếm đổi tên và biên nhận giao dịch. Không đấu nối server game bên ngoài.

## Trình tự đã xác minh

1. Build Release và test bằng `Scripts/RunTests.ps1 -LuaParity`. Chạy old host V2 trên **bản sao backup riêng** tại cổng thử, xác minh health, schema V2 và integrity.
2. Xác nhận PID đang nghe 5104 là host cũ và dùng đúng hai DB. Dừng host đó, tạo backup cuối bằng SQLite Backup API tại `Backups/phase4-v2-cutover-final`.
3. Dùng `Scripts/RunServer.ps1` khởi động host chính từ source mới trên 5104. Kiểm health, chỉ một listener game, schema người chơi V3, khóa ngoại, integrity và 281 điều kiện mở khóa.
4. So sánh toàn bộ cột chung theo từng bảng với backup. Tài khoản, UID, hồ sơ, ví, đội hình, trạng thái session tại mốc chuyển và DB Phase 2 giữ nguyên. Tiến trình đang chạy được ghi ở `Logs/GameServer-5104.json`.

Báo cáo kiểm máy này nằm ở `Build/Cutover/live-result.json` và `Build/Cutover/rollback-v2/result.json`. Build cũ và backup được giữ riêng. Bản cũ không tiếp tục nghe cổng song song.

## Phục hồi

- Phục hồi **binary V3** dùng cùng schema khi lỗi nằm ở thay đổi code. Dừng tiến trình quản lý bằng `StopServer.ps1` rồi chạy `RunServer.ps1 -ArtifactsPath Build/Cutover/rollback-v3-server`. Client loopback tiếp tục dùng 5104.
- Phục hồi **V2** là khởi động old binary bằng bản sao mới của hai DB trong backup cuối. Giữ riêng file V3 để đối chiếu. Ca đã kiểm thử xác nhận bản sao V2 chạy được. Một thay đổi ghi sau cutover cần đối chiếu riêng trước khi phục hồi điểm cũ.
