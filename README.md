# Trận Ký Loạn Thế

Đọc [AGENTS.md](AGENTS.md), [TASKS.md](TASKS.md) và [FEATURE_MATRIX.csv](FEATURE_MATRIX.csv) khi tiếp tục phiên. [Solution](Server/TranKyLoanThe.sln) dùng .NET SDK 10.0.405, PowerShell 7. Chạy từ `C:\GameRebuild`.

## Build và thử riêng

```powershell
./Scripts/RunTests.ps1 -Port 5107 -ArtifactsPath Build/GameplayV4/Server -LuaParity
./Scripts/BuildClient.ps1 -Destination Build/Dev-Local-check.apk -Unsigned
```

`RunTests.ps1` build Release, tạo fixture SQLite dưới `Build/Tests`, chạy HTTP rồi dừng đúng host thử. `-LuaParity` dùng WSL Ubuntu và LuaJIT. APK unsigned chỉ dùng để kiểm đóng gói. Mỗi lần build cần đường dẫn đích mới.

## Chạy client và server đồng bộ

Host đang dùng ở 5104 và DB chính vẫn V3. Source mới tự nâng DB nhân vật lên V4 khi khởi động. Để thử thủ công, chạy host trên DB riêng sau bước build. Dùng khóa Dev cục bộ theo [Client/README.md](Client/README.md) để ký APK cùng cổng.

```powershell
./Scripts/RunServer.ps1 -Environment Testing -Port 5107 -PlayerDatabase Build/Manual/players.sqlite3 -CatalogDatabase Build/Manual/catalog.sqlite3 -ArtifactsPath Build/GameplayV4/Server
./Scripts/BuildClient.ps1 -Destination Build/Dev-Local-5107.apk -ServerUrl http://127.0.0.1:5107
./Scripts/StopServer.ps1 -Port 5107
```

Giữ host chạy trong lúc thử. Chỉ chạy lệnh dừng sau ca thử. Khi được phép dùng MSI, ánh xạ localhost đúng cổng bằng ADB reverse, cài bản Dev đã ký rồi mở Trận Ký Loạn Thế Local Dev. Luôn dùng tài khoản thử. Trước khi nâng host thật cần chạy `./Scripts/BackupDatabase.ps1`, xác minh backup và chuẩn bị phục hồi đồng bộ binary, DB người chơi và config.

- [Cây source và giới hạn module](Docs/SOURCE_STRUCTURE.md)
- [Cấu hình và build client](Client/README.md)
- [Database, migration và backup](Database/README.md)
- [Cutover host V3 và rollback](Docs/SERVER_CUTOVER.md)
- [Theo dõi độ phủ UI](Docs/UI_READINESS.md)

Client đọc dữ liệu nền từ `C:\GameAssets` theo [manifest](Resources/sources.json). Ma trận ở root chỉ chứa mã và trạng thái. Dẫn chứng nằm trong `Reports/FEATURE_MATRIX.csv` cục bộ.

## Gói chạy cục bộ độc lập

Từ checkout đã commit, dùng PowerShell 7, SDK .NET 10, Python 3.11+, JDK, Android build tools và kho [tài nguyên được phép](Resources/README.md). Lệnh build tạo catalog mới trên host thử 5107, dừng host rồi đóng gói APK chưa ký. Tên đích phải mới.

```powershell
./Scripts/BuildRelease.ps1 -Name LocalCheck
./Release/LocalCheck/Scripts/RunServer.ps1
./Release/LocalCheck/Scripts/BackupDatabase.ps1
./Release/LocalCheck/Scripts/StopServer.ps1
```

Gói dùng runtime ASP.NET Core 10, PowerShell 7 và loopback 5108. Python chỉ cần cho backup khi chạy gói. Khi dùng từ thư mục khác, chạy các script bên trong gói. Không dùng APK chưa ký để cài. Không kết nối DB chính. Tệp deployment.json giữ commit, endpoint, revision và hash. Kiểm lần đầu tạo Runtime tách biệt. Phục hồi vào bản sao mới bằng cách đặt đúng cặp players.sqlite3 và catalog.sqlite3 từ cùng lần backup vào Runtime/Players và Runtime/Config trước khi chạy. Kiểm manifest, foreign key, integrity và dữ liệu sau khởi động.
