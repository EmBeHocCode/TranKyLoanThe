# Thành phần thiếu và điều kiện qua mốc

| Nhóm | Đang có | Phần cần xác minh hoặc triển khai sau phê duyệt |
|---|---|---|
| Client tích hợp | APK nền 1.4.4199 và bản Offline Dev 06 có chữ ký hợp lệ. Các ca thử MSI cũ xác nhận một số màn hình. | Ca thử Dev → C# qua mạng local bằng tài khoản tổng hợp. Cần xác nhận manifest, đường kết nối từ MSI và đồng ý phạm vi sửa bản Dev. Không có source đầy đủ để build lại mọi thành phần native. |
| Quy tắc và cấu hình | Lua mô phỏng, schema SQLite, JSON export và một số cấu hình runtime đã quan sát được. | 263 DB vẫn có ô bọc. Cần xác minh dữ liệu dùng cho đúng ải, kỹ năng và phần thưởng thử trước khi port công thức. Dữ liệu hoặc luật không rõ phải chặn mốc và ghi rõ. |
| Asset và animation | 17.577 PNG mở được, nhiều atlas/layout đã đọc. | 11.711 nguồn chưa có đầu ra xử lý. Kiểm tra subset được dùng trong mốc đầu, cùng ảnh, atlas, font và playback thật. 1.4.4264 chưa đủ bằng chứng dùng làm baseline. |
| Server nghiệp vụ | Demo đăng nhập, đội hình, phòng mẫu, chiến báo và SQLite thử. | Tách module theo trách nhiệm, hợp đồng cho lobby/roster/inventory/ải, lưu nhân vật, giao dịch trao thưởng, migration, backup/restore và kiểm tra restart. CSDL player tách hẳn DB cấu hình tĩnh. |
| Vận hành và chất lượng | .NET 10 SDK cục bộ, build offline solution và server độc lập, có smoke trên dữ liệu tổng hợp. | Chưa tìm thấy test project C# riêng trong prototype. Thiếu nghiệm thu Android → server, bộ test chiến đấu dựa trên Lua, quyền GM và audit log, launcher, gói khởi động và thử khi ngắt Internet. |

Đường ít công sức nhất là thử một nhánh Dev hợp lệ với server local riêng, dùng layout và runtime đang có, rồi mở rộng từng lát cắt dọc. Nếu cần chỉnh thành phần native/SDK chưa có quyền, hoặc kết quả cho thấy Dev không thể kết nối qua interface được phép, dừng ở bằng chứng đó để người dùng quyết định. [Bằng chứng client](CLIENT_ARCHITECTURE.md) · [Kiểm kê nguồn](RESOURCE_INVENTORY.csv)
