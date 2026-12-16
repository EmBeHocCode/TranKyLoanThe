# Trận Ký Loạn Thế · gói kiểm thử cục bộ

Cần Windows, PowerShell 7 với pwsh.exe trong PATH, ASP.NET Core Runtime 10 và Python 3.11 trở lên cho sao lưu, phục hồi. Không cần SDK hay kho tham chiếu khi chạy. Dùng bản sao riêng có quyền ghi. Không dùng chung Runtime giữa các gói.

1. Đối chiếu SHA-256 deployment.json với giá trị từ bên bàn giao tin cậy. Tệp này ghi commit, endpoint, phiên bản, schema, revision catalog và hash của thành phần bất biến. Hash hỗ trợ kiểm tra tính toàn vẹn. APK Gameplay-unsigned.apk chưa ký, chưa cài, chưa nghiệm thu MSI. Loopback của Android cần kết nối Dev được cho phép riêng tới máy chủ.
2. Chạy StartServer.bat. Khi khởi động, script kiểm tra gói và endpoint, sao chép seed vào Runtime/Config lần đầu và khởi tạo Runtime/Players. Trước khi mở DB người chơi, server kiểm tra mã phiên bản, schema và từng bảng config với seed. Nếu khác, giữ nguyên cả hai DB và phục hồi cặp đã kiểm chứng sang bản sạch cùng phiên bản. Đọc URL trong deployment.json và kiểm tra GET /health. Log nằm trong Runtime/Logs.
3. Muốn đổi độ chi tiết log, ghi đúng một giá trị Information, Warning, Error hoặc Critical trong Runtime/Config/log-level.txt. Đổi có hiệu lực ở lần chạy kế tiếp. Không sửa file đã băm. Dùng StopServer.bat để dừng đúng tiến trình của gói.
4. Chạy BackupDatabase.bat sau khi dừng để giữ cặp DB nhất quán. Công cụ đối chiếu SHA-256 của seed, schema và dữ liệu từng bảng cấu hình trước khi công bố bản sao và trước khi khôi phục. Nếu có sai lệch, thư mục đích mới sẽ không xuất hiện. Giữ lại DB hiện tại để đối chiếu. Lưu cả thư mục con mới trong Runtime/Backups cùng manifest.json ở nơi riêng. Không đưa dữ liệu này lên Git.
5. Để phục hồi, dùng bản sao sạch của cùng bản phát hành và chắc chắn chưa có Runtime. Từ PowerShell trong gói mới, chạy lệnh bên dưới với đường dẫn tuyệt đối tới lần sao lưu. Script kiểm hash, phiên bản, revision, integrity và khóa ngoại trước khi đặt cặp DB vào Runtime. Chạy lại StartServer.bat, kiểm hồ sơ và tiến trình. Giữ nguyên gói trước đó để có thể quay lại.

```powershell
./Scripts/BackupDatabase.ps1 -RestoreFrom 'D:\Backups\BanThu'
```

### Kiểm tra cấu trúc trước khi dùng lại Runtime

Gói lưu `accountSchema`, `playerSchema`, `assetSchema` và `playerSchemaSha256` trong deployment.json cùng Config/Gameplay/revisions.json. SHA-256 bao gồm định nghĩa bảng, chỉ mục, view và trigger do ứng dụng tạo, loại trừ dữ liệu người chơi và đối tượng nội bộ SQLite. Host đọc và kiểm DB đã có trước khi chạy migration. Công cụ backup và restore kiểm các giá trị này trên bản sao.

Nếu thấy `Incompatible player schema` hoặc `Player schema differs from the release`, giữ nguyên Runtime. Kiểm đúng thư mục gói và bản sao lưu của nó. Dù cùng V4, hai DB có thể khác migration bổ sung. Dùng quy trình nâng cấp riêng trên bản sao nếu cần chuyển phiên bản.

## Thay đổi nội dung hoặc kết nối

Dùng checkout sạch tại commit phù hợp. Đặt tài nguyên được phép trong Resources/Local. Định nghĩa template theo Resources/README.md và dùng Tools/content.py import, validate để tạo pack có origin authored. Thay đổi quy tắc thuộc catalog phải qua importer và test tương ứng. Không sửa trực tiếp seed, không nhập fixture và không đổi revision bằng tay.

Tạo một bản mới bằng lệnh dưới đây, bỏ -ContentPack khi dùng baseline. Thay cổng bằng cổng loopback trống khác 5104. Script sử dụng cùng URL cho APK và máy chủ. Đổi IP sang LAN cần cấu hình Dev HTTPS, chứng chỉ và build đồng bộ cho hai đầu. Bản Standalone này chỉ cho phép 127.0.0.1.

```powershell
./Scripts/BuildRelease.ps1 -Name LocalNext -LocalPort 5112 -ContentPack Build/ContentExample/authored.json
```

Không chuyển dữ liệu thật sang gói khác revision nếu chưa thử migration và rollback trên bản sao. Lệnh phục hồi ở trên chỉ dành cho cùng deployment.json.

### Cấu hình nghiệp vụ đã duyệt

Ở checkout nguồn, có thể truyền thêm `-GameplayRules <tệp JSON>` và `-GameplayRulesSha256 <64 ký tự hex>` cho BuildRelease. Dùng hash lưu khi duyệt nội dung. Nguồn phải có `version` khớp baseline, `origin` là `baseline` hoặc `authored` và chỉ các nhóm đã hỗ trợ trong [hướng dẫn về DB trong kho nguồn](https://github.com/EmBeHocCode/TranKyLoanThe/blob/main/Database/README.md). Không dùng tệp quan sát, fixture hoặc đầu ra reader chưa duyệt. Nhãn nguồn và hash không tự chứng minh quyền sử dụng hay tính chính xác của dữ liệu.

Kiểm trước bằng `python Tools/content.py rules <tệp JSON> --sha256 <hash đã duyệt>`. Lệnh kiểm cấu trúc nhóm, nguồn và hash. Khi build, C# đối chiếu lại hash trên chính byte nhập, kiểm ID và điều kiện nghiệp vụ bằng importer hiện có. Bản đóng gói chứa quy tắc trong seed SQLite, chỉ ghi hash, nguồn và danh sách nhóm trong deployment.json. Khi thay đổi quy tắc, tạo gói mới và thử trên DB riêng. Standalone không nhận tham số nhập quy tắc lúc khởi động.

### Nâng cấp kiểm thử V4-016 sang V4-017

Áp dụng cho hai gói có cùng revision nội dung, catalog và baseline. Chỉ dùng dữ liệu thử. Giữ riêng bản gốc, gói cũ và backup đã đối chiếu SHA-256.

1. Khôi phục cặp backup bằng script của đúng gói cũ vào thư mục mới và giữ bản này cho rollback. Sao chép Runtime vừa khôi phục sang một thư mục trống dưới Build.
2. Dùng Scripts/RunServer.ps1 của workspace với Environment Testing, cổng thử riêng, đường dẫn PlayerDatabase và CatalogDatabase của bản sao, ArtifactsPath trỏ đến đúng build tạo gói đích. Không nhập thêm catalog. Kiểm tra health rồi dừng host thử.
3. Đối chiếu playerSchemaSha256 với gói đích, kiểm integrity_check, foreign_key_check và so sánh hai chiều toàn bộ bảng cũ. Hai bảng recruitment_counters và recruitment_rules phải trống với gói chưa có config chiêu mộ.
4. Sao chép cặp DB đã kiểm vào Runtime chưa tồn tại của một bản gói đích riêng. Kiểm tra khởi động và health. Khi rollback, dừng bản mới rồi mở bản phục hồi ở bước 1. Không dùng chung thư mục dữ liệu hoặc sửa manifest để đổi phiên bản.

Đã kiểm trên gói 3b04e8d và e8183f6. Không dùng quy trình này khi revision nội dung đã đổi hoặc đã có ghi mới cần hợp nhất.
