# Trận Ký Loạn Thế · gói kiểm thử cục bộ

Cần Windows, PowerShell 7 với pwsh.exe trong PATH, ASP.NET Core Runtime 10 và Python 3.11 trở lên cho sao lưu, phục hồi. Không cần SDK hay kho tham chiếu khi chạy. Dùng bản sao riêng có quyền ghi. Không dùng chung Runtime giữa các gói.

1. Đối chiếu SHA-256 deployment.json với giá trị từ bên bàn giao tin cậy. Tệp này ghi commit, endpoint, phiên bản, schema, revision catalog và hash của thành phần bất biến. Hash hỗ trợ kiểm tra tính toàn vẹn. APK Gameplay-unsigned.apk chưa ký, chưa cài, chưa nghiệm thu MSI. Loopback của Android cần kết nối Dev được cho phép riêng tới máy chủ.
2. Chạy StartServer.bat. Khi khởi động, script kiểm tra gói và endpoint, sao chép seed vào Runtime/Config lần đầu và khởi tạo Runtime/Players. Đọc URL trong deployment.json và kiểm tra GET /health. Log nằm trong Runtime/Logs.
3. Muốn đổi độ chi tiết log, ghi đúng một giá trị Information, Warning, Error hoặc Critical trong Runtime/Config/log-level.txt. Đổi có hiệu lực ở lần chạy kế tiếp. Không sửa file đã băm. Dùng StopServer.bat để dừng đúng tiến trình của gói.
4. Chạy BackupDatabase.bat sau khi dừng để giữ cặp DB nhất quán. Lưu cả thư mục con mới trong Runtime/Backups cùng manifest.json ở nơi riêng. Không đưa dữ liệu này lên Git.
5. Để phục hồi, dùng bản sao sạch của cùng bản phát hành và chắc chắn chưa có Runtime. Từ PowerShell trong gói mới, chạy lệnh bên dưới với đường dẫn tuyệt đối tới lần sao lưu. Script kiểm hash, phiên bản, revision, integrity và khóa ngoại trước khi đặt cặp DB vào Runtime. Chạy lại StartServer.bat, kiểm hồ sơ và tiến trình. Giữ nguyên gói trước đó để có thể quay lại.

```powershell
./Scripts/BackupDatabase.ps1 -RestoreFrom 'D:\Backups\BanThu'
```

## Thay đổi nội dung hoặc kết nối

Dùng checkout sạch tại commit phù hợp. Đặt tài nguyên được phép trong Resources/Local. Định nghĩa template theo Resources/README.md và dùng Tools/content.py import, validate để tạo pack có origin authored. Thay đổi quy tắc thuộc catalog phải qua importer và test tương ứng. Không sửa trực tiếp seed, không nhập fixture và không đổi revision bằng tay.

Tạo một bản mới bằng lệnh dưới đây, bỏ -ContentPack khi dùng baseline. Thay cổng bằng cổng loopback trống khác 5104. Script sử dụng cùng URL cho APK và máy chủ. Đổi IP sang LAN cần cấu hình Dev HTTPS, chứng chỉ và build đồng bộ cho hai đầu. Bản Standalone này chỉ cho phép 127.0.0.1.

```powershell
./Scripts/BuildRelease.ps1 -Name LocalNext -LocalPort 5112 -ContentPack Build/ContentExample/authored.json
```

Không chuyển dữ liệu thật sang gói khác revision nếu chưa thử migration và rollback trên bản sao. Lệnh phục hồi ở trên chỉ dành cho cùng deployment.json.
