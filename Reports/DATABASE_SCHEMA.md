# SQLite · Local Dev Giai đoạn 2

Host chạy với DB riêng qua `--Storage:Path`. Các DB tĩnh trong client giữ vai trò cấu hình và được đọc bằng runtime hiện có. Prototype C# và Local Dev dùng chung lớp tài khoản/session của host; route mẫu về danh sách tướng, phòng, trận và thưởng bị chặn trong Local Dev.

| Bảng | Vai trò |
|---|---|
| `players` | Tài khoản của server, khóa đăng nhập duy nhất và mật khẩu băm. Các cột gameplay cũ thuộc prototype và không cấp hồ sơ hoặc đội hình cho Local Dev. Tài khoản Local Dev mới không nhận đội hình mẫu của prototype. |
| `sessions` | Server lưu bản băm của session bearer và hạn dùng. Android chỉ giữ phiên trong bộ nhớ. |
| `local_dev_characters` | Hồ sơ Local Dev, một nhân vật trên một tài khoản. Khóa unique ngăn trùng tên và nhân vật trùng. Template được ràng buộc cho hai lựa chọn đang có trong nhánh Dev. DB giữ `guide_id`, `level`, `exp`, `execution`, `copper`, `gold`, ô đội hình và revision. |
| `local_dev_schema` | Phiên bản schema cho phần Local Dev. Migration thêm các trường khởi tạo đã có từ Dev 06, giữ nguyên định danh và đội hình đã ghi. |

Đội hình ở mốc này có một thao tác lưu nhân vật chính vào ô đầu. Gửi lại cùng yêu cầu giữ nguyên trạng thái và revision. Các ô khác trả lỗi rõ ràng. Các giá trị khởi tạo được đưa sang từ Dev 06 để hiển thị hồ sơ; mốc này chưa triển khai tăng cấp, hồi thể lực, kinh tế hoặc phần thưởng.

[Migration và giao dịch](../Server/src/GameServer.Persistence/Characters/SqliteCharacterRepository.cs) · [Regression SQLite](../Server/tests/GameServer.RegressionTests/ProfilePersistenceTests.cs)
