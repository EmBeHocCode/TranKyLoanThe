# Cây source chính thức

[Chuẩn đích](TARGET_STRUCTURE.md) quy định quyền sở hữu và tiêu chí nghiệm thu. Hiện các môi trường Development và Testing ở trực tiếp trong Config để giữ đường dẫn khởi chạy. Standalone dùng Config/Server. Ví dụ tổng hợp ở Config/Gameplay/Examples tách khỏi dữ liệu vận hành. Tiến cấp dùng chung nghiệp vụ Hero khi chưa cần module độc lập. Runtime Dev giữ đường dẫn hiện hành để bảo toàn dữ liệu. Release dùng thư mục Runtime riêng. Chỉ tạo thư mục module khi có nội dung được kiểm chứng.

```text
C:\GameRebuild
├── Client/                  Cocos/Lua, Android Java Bridge và tooling build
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
│   │   └── GameServer.Modules/         Account, Character, Economy, Formation, Hero, Inventory, Equipment, Campaign, Recruitment, Missions, Shop
│   └── tests/               Unit, Integration, Regression, Battle
├── Database/                Schema, Migrations, Seeds, quy tắc fixture và backup
├── Config/                  Development, Testing và quy tắc gameplay có nguồn
├── Resources/               sources.json, Local, Baseline, Manifests. Dữ liệu riêng ngoài Git
├── Release/                 Gói theo phiên bản, không chứa DB người chơi
│   └── <bản>/Runtime/       Config, Players, Logs và Backups phát sinh khi chạy
├── Tools/                   Công cụ kiểm chứng, backup và audit đã có
├── Scripts/                 Build, start/stop, test, backup
├── Docs/                    Kỹ thuật, Goals và bản tham chiếu lịch sử
├── Reports/                 Báo cáo lịch sử, bản chiếu và bằng chứng riêng
├── Build/                   APK, .NET output, fixture và file tạm
├── Logs/                    Log và record tiến trình host do script tạo
├── Backups/                 Backup SQLite và snapshot cây trước refactor
├── Data/                    File DB đang chạy và DB thử lịch sử
├── FEATURE_MATRIX.csv       Phân công Goal và trạng thái từng tính năng
└── TASKS.md                 ID, tiến độ và checkpoint I–XIV, A1–A7, XV
```

## Biên nguồn và cách dựng lại G01

- Client có một cây gameplay ở `src/Lua` và `src/Android`. Dev và QA dùng cùng nguồn, QA chỉ đổi định danh ứng dụng và yêu cầu loopback. Runtime Cocos lấy từ APK tham chiếu đã được phép lúc build, nên không lưu thêm bản sao ở Client/Runtime. Giữ đường dẫn resource gốc để tránh làm sai atlas và tham chiếu Lua. Preview không có quyền mạng.
- Trình dựng, importer và phép thử dùng lần lượt `TRANKY_ASSET_ROOT`, thư mục `Resources/Baseline` nếu đã có, rồi `assetRoot` trong `Resources/sources.json`. Đường dẫn tương đối tính từ gốc repo. `Scripts/Common.ps1` và `Tools/content.py` xử lý quy tắc cho hai runtime. Dùng `TRANKY_ANDROID_BUILD` cho thư mục SDK đã chuẩn bị, `TRANKY_LUAJIT_PYTHONPATH` cho Lupa trong WSL, `TRANKY_ADB` và `TRANKY_ADB_SERIAL` cho script kiểm MSI cũ. Analyzer nhận `--adb`, `--conf` và `TRANKY_SNAPSHOT_ROOT`. Các script Phase 2 cần artifact lịch sử, không phải lệnh smoke cho Dev hiện hành.
- Schema và seed tĩnh do Configuration nhúng từ Database. Persistence nhúng migration và quản lý Player DB. Dùng lại các phần theo nghiệp vụ của AssetCatalog và SqliteAssetRepository, không nhân đôi SQL. LocalServer chuyển HTTP, DeviceSessionStore bảo vệ phiên, ClientUpdates kiểm gói, formation_controls điều phối các adapter con. G01 không cần tách thêm lớp hay tạo project. Tên Missions và Shop theo thư mục thật, không tạo lại bản số ít. Các module chưa có triển khai do Goal tương ứng tiếp nhận.
- Build, log, dữ liệu chạy, khóa, snapshot, gói Release và output kiểm thử ở ngoài Git. Runtime của bản độc lập sinh dưới thư mục bản phát hành để di chuyển đồng bộ với cấu hình. Dev giữ Data, Logs, Backups cũ để không đổi đích lưu của host đang chạy. Build/G01 dùng cho chứng cứ riêng, Reports/FEATURE_MATRIX.csv là dữ liệu đối chiếu cục bộ. Chỉ ma trận ở gốc giữ phân công và nghiệm thu lịch sử.

Chạy `./Scripts/RunTests.ps1 -Port 5197 -ArtifactsPath Build/G01/server -LuaParity` trên cổng thử đang rảnh. Lệnh dựng server, tạo DB thử, đối chiếu LuaJIT và chạy bốn bộ test. Xem [Client](../Client/README.md) để dựng Dev và [MSI](MSI_TESTING.md) để kiểm bản đã ký. Không chạy các script Phase 2 trên dữ liệu đang dùng.

`GameServer.Host` là composition root. Network dùng ASP.NET Core nên nằm trong Host, cùng route adapter. Modules sử dụng đối tượng ứng dụng và repository cụ thể. Domain validation nhận giá trị thuần. Persistence nhìn Protocol và Core. Catalog giữ revision và schema dữ liệu tĩnh. Battle chỉ dùng thư viện chuẩn, giữ target `netstandard2.1` để bảo toàn code kế thừa và API. Prototype được tách trong cây Battle/Preview, Local Dev duy trì danh sách route riêng.

Namespace bắt đầu bằng `TranKyLoanThe.GameServer`, sau đó là project hoặc module. File đặt theo lớp hoặc trách nhiệm. Dùng hậu tố `Service` cho điều phối nghiệp vụ, `Repository` hoặc `Reader` cho truy cập dữ liệu, `Routes` cho giao diện HTTP. Interface chỉ tạo khi cần biên cài đặt như `IPasswordHashes`. Domain giữ tên nghiệp vụ. Test dùng source solution chính và DB fixture độc lập.

Battle/Formulas xử lý đợt PvE độc lập. Campaign/Application/DirectWaveReplay chịu trách nhiệm định dạng phát lại nội bộ và lấy revision kỹ năng từ Game Config DB. Persistence/Campaign lưu bản ghi và biên nhận trong cùng giao dịch V4-015. API đọc chỉ trả diễn biến đã kiểm chứng theo chủ sở hữu.

Inventory hiện dùng repository đọc stack cùng settlement của Economy. Equipment và Campaign dùng lại transaction của SqliteAssetRepository. AssetCatalog.Content chỉ nhập template vào DB tĩnh. Client tra resource theo key và template. Chiêu mộ chưa có chính sách đã xác minh. [TASKS.md](../TASKS.md) ghi trạng thái theo từng mục.

[BuildRelease](../Scripts/BuildRelease.ps1) tạo ba file BAT gọi RunServer, StopServer và BackupDatabase trong Scripts. Config/Gameplay/revisions.json lấy từ seed của chính gói. Standalone kiểm các revision trước khi khởi tạo dữ liệu người chơi. Resources/manifest.json mô tả APK của gói. Chỉ mục thư viện ngoài APK được giữ riêng ở Resources/Manifests trong workspace. Chỉ Runtime/Config/log-level.txt là cấu hình có thể chỉnh trực tiếp. Đổi endpoint hoặc nội dung cần build gói đồng bộ mới. APK giữ hậu tố unsigned đến khi có chữ ký hợp lệ.

`Tools/resource_index.py` chiếu dữ liệu HUD cho cả build và tra cứu. `lobby_menu.lua` nối danh sách nút với controller gốc. Khi khởi động, Host kiểm revision của feature_unlocks trong Config DB rồi gửi các ID mở theo cấp cùng hồ sơ và snapshot đội hình. Đổi catalog cần khởi động lại. Dữ liệu này chỉ phục vụ hiển thị, API nghiệp vụ vẫn tự kiểm từng giao dịch. Chưa dùng phép suy diễn theo cấp cho ải hay VIP.

Quy tắc gameplay có thể đi từ JSON được duyệt qua `Tools/content.py rules`, `BuildRelease.ps1` và importer `AssetCatalog` vào DB tĩnh. Hash đã duyệt gắn với đúng tệp đầu vào. Revision từng nhóm được lưu trong seed và đối chiếu với deployment.json. Tệp JSON nguồn không được chép vào gói. Xem [thao tác đóng gói](STANDALONE.md#cấu-hình-nghiệp-vụ-đã-duyệt).

`Tools/content.py default-fashion <reader.json> <new-policy.json> --sha256 <hash-reader>` tạo riêng nhóm `defaultFashion` từ bản chiếu Dev đã đối chiếu. Tệp đích phải mới. Kiểm danh sách cặp, giới tính, phẩm, model và ảnh trước khi chạy `Tools/content.py rules <new-policy.json> --sha256 <hash-policy>`. Chỉ đưa nhóm đã duyệt vào đầu vào gameplay phù hợp. Giữ nguyên những nhóm cần có trong seed. AssetCatalog.Appearance kiểm ID công khai, cặp và revision trong Config DB. Host nạp một lần cho profile và snapshot. Client đối chiếu với reader cục bộ trước khi hiển thị. Không lưu thêm quyền sở hữu hoặc điểm thuộc tính vào Player DB từ nhóm này.

Khi khởi động bản Testing với `-ImportBaseline` và hai DB riêng, dùng `-ProfileRules <current-config.json> -ProfileRulesSha256 <hash>` cho bản chiếu đầy đủ đã duyệt. Đây là tệp khác với `-GameplayRules`. Bản cài đã có lịch bố trận hoặc rút tướng sẽ từ chối bản chiếu thiếu nhóm tương ứng. Khởi động lại với tệp đã duyệt thay vì xóa DB hay nhập lại lịch tự đặt.

FormationService dùng FormationPolicyCatalog cho hai lịch độc lập. SqliteCharacterRepository đọc đội và vị trí chiến đấu cùng snapshot. SqliteAssetRepository.Lineup ghi bố trận theo cơ chế biên nhận chung. Trên client, formation_controls giữ điều hướng, formation_candidates phụ trách đề cử, formation_unions và union_icons hiển thị duyên, battle_lineup quản lý kéo thả và lưu.

CampaignService.Deployment dùng lại snapshot đội hình trong cùng giao dịch đọc với tiến độ ải. PrepareDeployment kiểm điều kiện và gắn revision lịch ô chính, ô chiến đấu và kỹ năng. Bind xác định vị trí và chủ tướng cho các tác nhân do server cấp, giữ thứ tự đầu vào. Đây là bước nội bộ. Chỉ CampaignService.Victories mới ghi kết quả sau khi kiểm lại trạng thái trong giao dịch. Đội quái hiển thị và chỉ số tóm tắt ở sảnh không phải đầu vào để phát trận.

AssetCatalog.Campaign nhập một tài liệu chương và ghi hai revision trong Config DB. `campaign` chi phối tiến độ, kết quả và liên kết đội quái. `campaign_sweep` lưu quy tắc vé gắn với chương. Đổi vé giữ nguyên revision tiến độ. BuildRelease kiểm cả hai khi có tài liệu campaign. Xem [cách kiểm và khôi phục](../Database/README.md#kiểm-điều-kiện-càn-quét).

`GameCalendar` cung cấp chung mốc ngày cho lượt phụ bản và giới hạn dùng vật phẩm. CharacterService chỉ gắn lịch cho nhân vật mới có cấu hình phụ bản. SqliteCampaignReader đọc mốc và bộ đếm cùng snapshot. SqliteAssetRepository.Victories đổi ngày khi ghi thắng. Bộ hẹn giờ Lua yêu cầu server đọc lại lượt, không tự cấp lượt.

BuildRelease và backup_database dùng chung hàm băm cấu trúc SQLite. CharacterMigration kiểm cùng định dạng trước khi khởi động Standalone với DB đã tồn tại và sau khi tạo DB mới. Kiểm ba chỉ số phiên bản riêng cho tài khoản, nhân vật và tài sản. Môi trường Development và Testing vẫn dùng migration tăng dần.

Recruitment/Application đọc bộ đếm theo tài khoản qua SqliteRecruitmentReader. AssetCatalog.Recruitment chỉ quản lý quy tắc hiển thị VIP 0. Migration 017 lưu trạng thái theo nhân vật và nhóm, không cấp lượt mặc định. Dữ liệu thử nằm dưới Server/tests, không thuộc gói chạy.

### Thời Trang trong client chính

Từ Đội Hình, hero_visibility kiểm chủ tướng và node 67. fashion_view lấy defaultAppearance đã đối chiếu, dùng FashionProxy.init, FashionPanel và FashionItem cục bộ để xem thử. Cho phép xem danh sách và đối chiếu chỉ số của mẫu. Không gọi giao dịch từ proxy gốc. Backend chưa phát quyền dress_info hoặc xác nhận attr_dress_id. Node 186 điều khiển nút Minh Giám. Không lấy trạng thái xem thử cho hồ sơ, tính thuộc tính hoặc trận đấu.

BuildClient.ps1 nhận cặp tùy chọn -AppearanceReader và -AppearanceSha256. Dùng bản xuất appearance_catalog.request đã duyệt, có đủ bảng fashion, sound và kiểm missing của Dev 12 để dựng lại Dev 13. Android chỉ nhận tài nguyên có sẵn. Bộ dựng kiểm tên, clip và đường dẫn, bỏ qua MP3 thiếu. Không đưa bản xuất, ảnh hay DB vào Git. Giữ SHA của reader và APK trong checkpoint. Khi thêm hàm adapter Lua trả về widget hoặc model, bảo đảm chỉ trả một kết quả vào tham số cuối của API native.

### V4 wardrobe

Migration 018 stores earned rights against reward receipts and visual selection retries in the player database. Built-in looks stay in the template catalog. The separate config database pins wardrobe_rules and default_fashion. Character/Application/Wardrobe projects both the profile and formation snapshot. Only the visual slot is writable via PUT /api/local-dev/v1/profile/fashion. Expiry is checked on read and in the write transaction. Grant history is retained. Catalog mismatches require reconciliation. No public grant endpoint or attribute settlement is enabled.

### V4 · Đồng hồ thể lực và Việt hóa

Migration 021 lưu mốc hồi tại execution_clock của DB người chơi. Testing nhận -ExecutionRules và -ExecutionRulesSha256 cùng ImportBaseline. Thời gian và số dư do C# chốt trong transaction của hồ sơ, đội hình, ví, chiến thắng hoặc dùng đan. Tốc độ Cocos chỉ ảnh hưởng hoạt ảnh. Module Shop đối chiếu giá từ reader, chưa cho phép thanh toán.

Config/Localization/vi_VN.lua bổ sung cho Properties và UILang gốc. Client/Tooling/build.py đóng gói trực tiếp thành scripts/vi_VN.lua. Ưu tiên PNG Việt có sẵn. Với nút đã in chữ như public_button_quxiao, giữ nguyên ảnh và callback. Chỉ gán tiêu đề cho nút nền trống. Kiểm trên MSI cả hộp thoại mở từ sảnh và từ Hồ sơ.

### Phiên thiết bị và tiến cấp

Migration `003-account-device-session.sql` nâng riêng schema tài khoản từ 2 lên 3. Bảng sessions lưu hash mã thiết bị tùy chọn cùng hash phiên 12 giờ. Khi khôi phục, server thay phiên truy cập của đúng thiết bị trong một lệnh SQLite. Đăng xuất xóa cả hàng. Khi cần quay lại binary cũ, khôi phục bản sao DB tương ứng trước migration. Không áp migration trực tiếp lên DB vận hành trong đợt thử.

`DeviceSessionStore.java` giữ mã thiết bị đã mã hóa AES-GCM trong vùng riêng của ứng dụng, khóa thuộc Android Keystore. `LocalServer.java` chỉ chuyển kết quả và hồ sơ đã xác thực cho Lua. Tài khoản thường qua `/api/sessions` vẫn dùng phiên có thời hạn. Nếu ngoại tuyến lúc đăng xuất, mã trên máy bị xóa trước, máy chủ có thể chưa nhận được lệnh thu hồi.

`HeroEvolution.Quote` tính chuỗi bậc có thể trả từ cùng snapshot. Lua kiểm lại công thức và tổng phí trước khi hỏi xác nhận. Mỗi bậc vẫn dùng giao dịch và biên nhận tiến cấp riêng. Dừng khi chưa xác nhận, khi thay mẫu tướng, hiến tướng hoặc cần nguyên liệu mới.
