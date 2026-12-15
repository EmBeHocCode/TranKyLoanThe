# Trận Ký Loạn Thế

Mở [Server/TranKyLoanThe.sln](Server/TranKyLoanThe.sln) trong IDE. Solution dùng .NET SDK 10.0.405, vận hành trên PowerShell 7. Các lệnh sau chạy từ `C:\GameRebuild`.

```powershell
./Scripts/BuildServer.ps1
./Scripts/RunServer.ps1
./Scripts/StopServer.ps1 -Port 5104
./Scripts/RunTests.ps1 -LuaParity
./Scripts/BuildClient.ps1 -Destination Build/Dev-Local.apk
./Scripts/BackupDatabase.ps1
```

`RunServer.ps1` mặc định dùng `Config/Development.json`, port 5104 và hai database hiện tại trong `Data`. Khi một host khác đang nghe port, script báo port bận. Bản phát triển mới có thể chạy trên bản sao DB với port thử riêng. `RunTests.ps1` tự tạo fixture SQLite dưới `Build/Tests`, chạy HTTP trên port 5107 và dừng đúng tiến trình fixture. Tham số `-LuaParity` tái tạo ca chiến đấu qua WSL Ubuntu và thư viện LuaJIT đã chuẩn bị.

- [Cây source và giới hạn module](Docs/SOURCE_STRUCTURE.md)
- [Cấu hình và build client](Client/README.md)
- [Database, migration và backup](Database/README.md)
- [Cutover host V3 và rollback](Docs/SERVER_CUTOVER.md)
- [Theo dõi độ phủ UI](Docs/UI_READINESS.md)
- [TASKS.md I–XIV](TASKS.md). Ma trận bằng chứng `Reports/FEATURE_MATRIX.csv` được sinh cục bộ.

Source game và tài nguyên nền trong `C:\GameAssets` được đọc theo [manifest tài nguyên](Resources/sources.json). Nhánh `main` theo dõi `origin/main`. Snapshot source đã rà `3889dcd` dựa trên commit GitHub hiện có. Checkpoint `b3ee1ff` được giữ ở nhánh lưu trữ cục bộ `archive/phase4-local-v2`.
