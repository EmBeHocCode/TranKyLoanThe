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
