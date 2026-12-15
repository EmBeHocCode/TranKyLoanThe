# Cây source chính thức

```text
C:\GameRebuild
├── Client/                  Cocos/Lua Dev 03, Android HTTP adapter và tooling build
├── Server/
│   ├── TranKyLoanThe.sln     Solution chính
│   ├── Directory.Build.props, Directory.Packages.props, global.json
│   ├── src/
│   │   ├── GameServer.Host/            Bootstrap, Network, Endpoints, Preview
│   │   ├── GameServer.Core/            GameFault
│   │   ├── GameServer.Protocol/        DTO tài khoản, hồ sơ, đội hình, ví và túi
│   │   ├── GameServer.Persistence/     SQLite, migration, repository, preview cũ
│   │   ├── GameServer.Configuration/   Catalog và revision
│   │   ├── GameServer.Battle/          Formulas, Prototype
│   │   └── GameServer.Modules/         Account, Character, Economy, Formation, Hero
│   └── tests/               Unit, Integration, Regression, Battle
├── Database/                Schema, Migrations, Seeds, quy tắc fixture và backup
├── Config/                  Development, Testing và quy tắc gameplay có nguồn
├── Resources/               Manifest tham chiếu, source Lua và resource ngoài repo
├── Tools/                   Công cụ kiểm chứng, backup và audit đã có
├── Scripts/                 Build, start/stop, test, backup
├── Docs/                    Tài liệu kỹ thuật
├── Reports/                 Nghiệm thu, audit cũ và FEATURE_MATRIX
├── Build/                   APK, .NET output, fixture và file tạm
├── Logs/                    Log và record tiến trình host do script tạo
├── Backups/                 Backup SQLite và snapshot cây trước refactor
├── Data/                    File DB đang chạy và DB thử lịch sử
└── TASKS.md                 Checklist I–XIV và trạng thái gameplay
```

`GameServer.Host` là composition root. Network dùng ASP.NET Core nên nằm trong Host, cùng route adapter. Modules sử dụng đối tượng ứng dụng và repository cụ thể. Domain validation nhận giá trị thuần. Persistence nhìn Protocol và Core. Catalog giữ revision và schema dữ liệu tĩnh. Battle chỉ dùng thư viện chuẩn, giữ target `netstandard2.1` để bảo toàn code kế thừa và API. Prototype được tách trong cây Battle/Preview, Local Dev duy trì danh sách route riêng.

Namespace bắt đầu bằng `TranKyLoanThe.GameServer`, sau đó là project hoặc module. File đặt theo lớp hoặc trách nhiệm. Dùng hậu tố `Service` cho điều phối nghiệp vụ, `Repository` hoặc `Reader` cho truy cập dữ liệu, `Routes` cho giao diện HTTP. Interface chỉ tạo khi cần biên cài đặt như `IPasswordHashes`. Domain giữ tên nghiệp vụ. Test dùng source solution chính và DB fixture độc lập.

Inventory hiện dùng repository đọc stack cùng settlement của Economy. Thiết bị, chiêu mộ, phó bản và module khác sẽ có thư mục khi có phần nghiệp vụ thực. [TASKS.md](../TASKS.md) ghi trạng thái theo từng mục.
