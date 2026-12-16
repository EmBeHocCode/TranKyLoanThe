# Nguồn tài nguyên

[sources.json](sources.json) là đường dẫn dùng khi build. `C:/GameAssets/base.apk` và `assets` là nguồn tham chiếu. `exported/res` và `exported/ui_layouts` là dữ liệu đã xử lý. `TRANKY_ASSET_ROOT` cho phép chọn vị trí kho hợp lệ khác. Cấu trúc repo giữ manifest và source; APK, SQLite, nguồn lớn và khóa thử nghiệm nằm ngoài Git.

## Thêm template vào các cơ chế đã hỗ trợ

1. Dùng biến môi trường TRANKY_ASSET_ROOT, kế đến Resources/Baseline nếu có, cuối cùng là sources.json. Tài nguyên bổ sung riêng đặt dưới Resources/Local với đường dẫn gameImage/icon tương ứng. Không ghi đè file baseline. File gốc và các manifest chi tiết không đưa lên Git.
2. [Ví dụ thử](../Config/Gameplay/Examples/loadout.fixture.json) khai báo item thường 19999, tướng 900001 và trang bị 179999. Mỗi template cần key duy nhất, ảnh đúng loại, tên và chất lượng. bagType định tuyến túi, prototypeId định danh dòng tướng, equipType định tuyến ô trang bị. [Ví dụ thưởng](../Config/Gameplay/Examples/rewards.fixture.json) chỉ dành cho Testing, cần chương, lượt và kết quả server hợp lệ. Việc nhập template không cấp quyền sở hữu.
3. Từ repo, dùng thư mục thử mới. Export có thể chọn --module item, hero hoặc equipment. SQL chỉ nhận câu INSERT literal vào content_input theo mẫu exporter, không chạy SQL tùy ý.

```powershell
New-Item -ItemType Directory Build/ContentExample
python Tools/content.py import Config/Gameplay/Examples/loadout.fixture.json Build/ContentExample/content.json
python Tools/content.py validate Build/ContentExample/content.json
python Tools/content.py export Build/ContentExample/content.json Build/ContentExample/all.sql
python Tools/content.py export Build/ContentExample/content.json Build/ContentExample/hero.csv --module hero
./Scripts/BuildClient.ps1 -Unsigned -Destination Build/ContentExample/game.apk -ServerUrl http://127.0.0.1:5107 -ContentPack Build/ContentExample/content.json
python Tools/content.py manifest Build/ContentExample/game.apk Build/ContentExample/manifest.local.json
```

4. Sau khi build server, chạy RunServer.ps1 với -Environment Testing -Port 5107 -ImportBaseline -ContentPack Build/ContentExample/content.json và hai đường dẫn DB mới dưới Build. Truyền đường dẫn tuyệt đối của rewards.fixture.json qua Catalog__VerifiedFragmentRules riêng cho tiến trình thử. Dừng bằng StopServer.ps1 -Port 5107. Khi revision header thiếu hoặc lệch, server trả 409. SHA-256 dùng để so khớp, không thay chữ ký hay kiểm quyền.
5. Nội dung tự phát triển dùng origin authored. Chỉ gói fixture mới được dùng số liệu thử. Chưa có cơ chế cho kỹ năng mới hoặc animation mới chỉ bằng ba loại template này. Giao diện Túi và Đội hình dùng display.bag và display.formation. Hỗ trợ scale, offset, anchor, crop, size và aspect fit/fill/stretch trên widget tương thích. Hình gốc không đổi. Camera, nhân vật ở sảnh và trận đánh còn cần tích hợp riêng.
