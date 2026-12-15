# Trạng thái phát triển · Giai đoạn 4, tiếp tục Mốc 2

## Client gameplay · 16/12/2026

- Client chính đã nối màn chọn tướng, điều kiện mở sáu ô và menu phụ Túi. Roster trả prototype và bậc tiến hóa để client đọc cùng config hero gốc. [Client](../Client/README.md)
- Backend thêm thay tướng phụ vào ô đang có tướng với revision và ID tướng cũ. Kiểm ownership, prototype, replay và tính toàn vẹn qua restart trên fixture độc lập. Suite Release đạt 21 test, tái tạo đủ 20 ca chiến đấu LuaJIT. [Test .NET](../Build/Tests/20261215-213141880) · [Ca HTTP/SQLite](../Build/Phase4Gameplay/HTTP-cfb0297a/result.json)
- Bản APK gameplay cùng package Dev khớp byte 6 layout đội hình, đạt CRC 1.442 mục và giải mã ảnh qua thư viện đọc PNG cho 925 chân dung. Ca LuaJIT gọi callback gốc cho khóa, đặt, đổi, thay, stale và đóng màn. Bản kiểm đóng gói chưa ký do phiên làm việc thiếu biến ký. Chưa cài bản mới hay thao tác MSI. Host đang vận hành ở cổng 5104 vẫn chạy binary V3 trước thay đổi. [APK kiểm đóng gói](../Build/Phase4Gameplay/TranKyLoanThe-Local-Dev-20261216-final-unsigned.apk)
- IX.5 vẫn PARTIAL. Chờ kiểm Cocos, nguồn nhận tướng thật, Bố trận, hiệu ứng và config nghiệp vụ của các module còn lại. Các trường duyên, aura, tương tác trang bị và tháo tướng từ Lua gốc cần thêm dữ liệu trước khi mở giao dịch. [Checklist](../TASKS.md)

- Host chính `GameServer.Host` đang chạy trên cổng 5104, DB người chơi chính đã lên V3. Đối chiếu backup, dữ liệu và rollback V2 trên bản sao đều đạt. [Cutover](../Docs/SERVER_CUTOVER.md)
- IX.5 giữ trạng thái PARTIAL. APK preview dùng cùng Cocos và chứa 3.915 layout byte gốc. 2.900 có phụ thuộc khớp tĩnh và 1.015 còn mục phải đối chiếu. Visual, Lua controller và chạy animation cần ca riêng. [UI readiness](../Docs/UI_READINESS.md)
- Backend thêm đổi chỗ tướng phụ cho hai ô đang có tướng, chặn slot chính, stale revision, sai tướng và replay lặp. Đã build Release, 21 test đạt và tái tạo 20 ca LuaJIT. Không thao tác MSI theo yêu cầu. [Checklist](../TASKS.md)
- GitHub main đã nhận snapshot source `3889dcd` qua fast-forward; Git checkpoint đời cũ nằm trong nhánh lưu trữ cục bộ. DB, APK, tài nguyên gốc, backup và khóa ký ở ngoài repository.

## Lịch sử · Giai đoạn 4, Mốc 2

- **Workspace.** Solution .NET 10 chính thức ở Server/TranKyLoanThe.sln. Cây Server/src, Server/tests, cấu hình, schema/migration, build và backup đã tách. [Cây source](../Docs/SOURCE_STRUCTURE.md)
- **Nghiệm thu refactor.** MSI localhost và LAN qua restart cả app lẫn server với Dev 03 baseline. Bản APK build lại giữ 494 mục payload. Suite mới nhất đạt 21 test và tái tạo 20 ca LuaJIT. [Báo cáo Mốc 2](PHASE4_MILESTONE_02.md)
- **Gameplay đã làm tiếp.** API đổi tên và transaction ví dùng phí baseline 0/100. API đội hình đọc sáu ô và cho đặt tướng sở hữu vào ô mở còn trống. HTTP/SQLite đạt, APK gameplay mới đã build. Ca UI mới tạm dừng theo yêu cầu về MSI. [Checklist I–XIV](../TASKS.md)
- **Dữ liệu và Git.** Checkpoint b3ee1ff, backup trước refactor. Migration v3 đã đối chiếu trên bản sao DB thật, host cũ và Data chính vẫn giữ v2. origin/main đã fetch c30f10e, thay đổi mốc 2 ở local. [Đối chiếu DB](../Build/Phase4M2/Temp/cutover-proof/result.json)

## Lịch sử · Giai đoạn 4, Mốc 1

- **Mốc 1 đã chạy trên MSI.** Đăng nhập, tải sảnh, mở roster gốc, ghi nhân vật chính vào ô 1 và đọc lại sau khi mở app chạy qua localhost và LAN HTTPS. Dev đang dùng localhost cổng 5104. [Biên bản nghiệm thu](PHASE4_MILESTONE_01.md)
- **SQLite.** Migration Local Dev v2 bảo toàn tài khoản, UID, hồ sơ, ví, tiến trình và slot của bản sao Phase 2. DB config 1.4.4199 tách riêng và có 281 node mở khóa đã nhập. [Migration](../Server/src/GameServer.Persistence/Migrations/CharacterMigration.cs) · [Catalog](../Server/src/GameServer.Configuration/ConfigCatalog.cs)
- **Test.** 18/18 .NET đạt. C# đối chiếu 20 trường hợp với output LuaJIT từ source gốc dùng đầu vào tổng hợp. Các phép tính đã port nằm trong LuaBattleMath. Combat đầy đủ, replay và luật gameplay còn phụ thuộc config/fixture. [Test](../Build/Phase4Tests/final)
- **Phần còn lại.** Nền ví và túi đã có API đọc, quyền sở hữu và phát thưởng nội bộ qua transaction. Đội hình đang hỗ trợ protagonist ô 1. Tiếp tục trang bị, tiến triển và đội hình nhiều tướng theo dữ liệu đã xác nhận. [Ma trận hiện tại](FEATURE_MATRIX.csv)

## Lịch sử · Giai đoạn 3

- Đã quét client nền 1.4.4199 và xuất 11 báo cáo bắt buộc, cùng chỉ mục module, Lua, UI, resource, schema và callsite. 49 thao tác có ghi chú đối chiếu tay. [Danh mục](phase3_1.4.4199/GAME_FEATURES.md)
- Tiêu chí kết nối đã cập nhật. MSI App Player chỉ cần truy cập được server thử qua localhost hoặc LAN gia đình. Ca ngắt Internet Windows ở Giai đoạn 2 được giữ trong lịch sử và đã bỏ khỏi điều kiện nghiệm thu. Loopback qua ADB reverse đã kiểm chứng ở Giai đoạn 2. LAN chưa kiểm chứng.
- Nền tiếp tục là Cocos/Lua Dev 06 và server C# .NET 10 + SQLite theo Modular Monolith. Đã lập thiết kế schema, contract và ràng buộc transaction. [Lộ trình](phase3_1.4.4199/IMPLEMENTATION_ROADMAP.md)
- 10 kiểm tra công thức Lua tách biệt đạt với tham số kiểm thử. Parity battle đầy đủ còn cần config đọc hợp lệ và fixture có chiến báo. Giai đoạn 3 tạo báo cáo và công cụ phân tích, giữ nguyên code gameplay. [Battle](phase3_1.4.4199/BATTLE_FORMULAS.md)

## Lịch sử · Giai đoạn 2

- Tạo repo Git cục bộ trong `C:\GameRebuild` và nhánh Dev có application ID riêng `vn.trankyloan.the.localdev`. Giữ nguyên APK, source và bản cài của dự án cũ. Bản tích hợp dùng payload cố định; cơ chế đồng bộ snapshot cũ vẫn thuộc Dev 06. Asset và engine build được tham chiếu từ `C:\GameAssets`; APK, DB, log và dữ liệu lớn bị bỏ qua trong Git.
- APK chạy layout, Java/Cocos và Lua của nhánh Dev hiện có, nối bằng `HttpURLConnection` chỉ tới `127.0.0.1:5097` qua ADB reverse. Mạng app chỉ cấp cleartext cho loopback. Local Dev C# yêu cầu binding loopback và DB riêng, lọc route khỏi prototype battle. Session và snapshot chỉ nằm trong bộ nhớ Android. Các thao tác ghi nhân vật/đội hình đi qua C# và SQLite, không dùng `LocalAccounts` trong APK thử.
- Đã build Release với .NET 10, chạy sáu test trong ba dự án Unit, Integration và Regression. Nội dung test gồm kiểm tra tên, HTTP có xác thực, đọc lại profile, chống ghi lặp và tách dữ liệu hai tài khoản. APK đã xác minh chữ ký v2/v3.
- Đã thao tác trên MSI cho đăng ký, đăng nhập, tạo nhân vật, vào sảnh, mở hồ sơ, đưa nhân vật chính vào ô 1 và đọc lại sau restart. Ca ngắt Internet hoàn toàn còn chờ: hai cửa sổ thử chưa phát hiện Windows mất tuyến. MSI và mạng đã được trả về thiết lập trước ca thử. [Báo cáo kiểm thử](PHASE2_TEST_REPORT.md)
- Chưa triển khai gameplay hàng loạt. Hồ sơ cấp thấp và ô đội hình đầu là lát cắt thử. Các hệ thống đổi tên, khung, hồi thể lực, tướng bổ sung, ải, combat và thưởng không được đánh dấu là đã chuyển. Đối chiếu chiến đấu còn thiếu fixture. [Rà battle](PHASE2_BATTLE_REVIEW.md) · [Ưu tiên assets](PHASE2_RESOURCE_PRIORITY.csv)
