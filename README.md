# Trận Ký Loạn Thế
!!!Src game dựng lại chưa hoàn thiện !!!

Tiếp tục từ [TASKS.md](TASKS.md), [quy trình Goal](Docs/Goals/README.md), [Checklist](Docs/Goals/Checklist.md), [AGENTS.md](AGENTS.md) và [ma trận](FEATURE_MATRIX.csv). [Solution](Server/TranKyLoanThe.sln) dùng .NET SDK 10.0.405 và PowerShell 7. Chạy lệnh từ thư mục gốc repo. Xem [đường dẫn và phân quyền](Docs/SOURCE_STRUCTURE.md).

## Build và thử riêng

```powershell
./Scripts/RunTests.ps1 -Port 5107 -ArtifactsPath Build/GameplayV4/Server -LuaParity
./Scripts/BuildClient.ps1 -Destination Build/Dev-Local-check.apk -Unsigned
```

`RunTests.ps1` build Release, tạo fixture SQLite dưới `Build/Tests`, chạy HTTP rồi dừng đúng host thử. `-LuaParity` dùng WSL Ubuntu và LuaJIT. APK unsigned chỉ dùng để kiểm đóng gói. Mỗi lần build cần đường dẫn đích mới.

## Chạy client và server đồng bộ

Mặc định Development dùng 5104. Kiểm tra phiên bản trước khi dùng DB có sẵn vì source có migration tự động. Chỉ chạy thử trên DB riêng. Dùng khóa Dev cục bộ theo [Client/README.md](Client/README.md) để ký APK cùng cổng.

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
./Scripts/BuildRelease.ps1 -Name LocalCheck -LocalPort 5112
./Release/LocalCheck/Scripts/RunServer.ps1
./Release/LocalCheck/Scripts/StopServer.ps1
./Release/LocalCheck/Scripts/BackupDatabase.ps1
```

Cổng mặc định 5108, ví dụ trên dùng 5112. Gói cần ASP.NET Core 10, PowerShell 7 và Python 3.11+ cho sao lưu, khôi phục. Đọc [hướng dẫn trong gói](Docs/STANDALONE.md) để kiểm tra hash, đổi mức ghi log và phục hồi vào bản sao sạch. Chỉ có APK chưa ký. Giữ nguyên dữ liệu vận hành.
