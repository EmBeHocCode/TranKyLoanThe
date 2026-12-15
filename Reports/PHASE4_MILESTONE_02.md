# Mốc 2 · Chuẩn hóa source và triển khai gameplay

## Cấu trúc đã chạy

[Solution chính](../Server/TranKyLoanThe.sln) gồm bảy project source và bốn project test. Host điều phối DI, Network, DTO và endpoint. Repository SQLite, catalog, module nghiệp vụ và công thức chiến đấu có biên riêng. Các cây source trước refactor được chuyển vào `Backups/phase4-m2-pre-refactor-source`. [Cây source](../Docs/SOURCE_STRUCTURE.md)

Checkpoint `b3ee1ff` và backup SQLite tạo trước refactor. Đã nối repo [GitHub Trận Ký Loạn Thế](https://github.com/EmBeHocCode/TranKyLoanThe) và fetch `origin/main` tại `c30f10e`. Hai lịch sử Git khởi tạo riêng. Thay đổi Mốc 2 hiện ở workspace cục bộ.

## Bằng chứng

| Ca | Kết quả |
|---|---|
| Release và kiểm tra tự động | 0 lỗi, 0 cảnh báo C#. 21/21 test gồm 18 test giữ lại và 3 test mới. Tái tạo 20 ca công thức từ LuaJIT rồi đối chiếu với .NET. [TRX](../Build/Tests/20261215-203721754) |
| Bảo toàn APK Dev 03 lúc refactor | Cùng 494 mục payload, các mục trùng byte sau khi chuyển cây source và build script. Hình, layout và animation đi theo nguồn được dùng trước đó. |
| Localhost và LAN trên MSI | Cả hai bản refactor đã đăng nhập, vào sảnh, ghi ô 1, restart server, restart Dev và đọc lại hồ sơ, roster. [Localhost](../Build/Phase4Msi-m2-local2/result.json) · [LAN](../Build/Phase4Msi-m2-lan2/result.json) |
| SQLite trước/sau | Bản sao DB thật nâng v2 → v3, cùng tài khoản, UID, hồ sơ, tiền, ô và 281 gate. Integrity và foreign keys đều sạch. DB hoạt động vẫn ở v2. [Đối chiếu dữ liệu](../Build/Phase4M2/Temp/cutover-proof/result.json) |
| Dừng MSI | Sau yêu cầu của em, dừng thao tác trên MSI. Hai ca baseline đã kết thúc trước bước chỉnh gameplay mới. Script kiểm thử đã bỏ đoạn tự mở lại app khác và yêu cầu Dev ở foreground khi chạy mặc định. |

## Gameplay đã làm tiếp

- **Đổi tên nhân vật.** Nút xác nhận trong panel sẵn có đi qua HTTP/JSON. C# tính phí từ `current_config.name_change_cost` record 1, lần đầu 0 và lần tiếp theo 100 theo ngưỡng đã đọc. Ghi tên, số lần, revision, ví và biên nhận trong cùng giao dịch. Ca đổi tên trùng, thiếu vàng, retry, concurrency và đọc lại sau restart đã đạt. [Bằng chứng config](../Config/Baseline/current-config-1.4.4199.json) · [APK đã build](../Build/Phase4M2/Dev03-profile-rename.apk)
- **Đội hình nhiều ô ở server.** Có API đọc sáu ô, kiểm cấp tối thiểu và đặt tướng sở hữu vào ô trống. Kiểm trùng prototype, quyền sở hữu, revision và retry. Regression tạo tướng bổ sung trong fixture. Đường nhận tướng thật, đổi/chuyển ô, tháo có kiểm tra trang bị và UI chọn thêm tướng vẫn mở.
- **Trạng thái chung.** Hai lát cắt gameplay mới đạt build/HTTP/SQLite theo phần được kiểm. Luồng UI đổi tên mới chưa chạy MSI. Phần còn lại của Character, Inventory, đội hình đủ nghiệp vụ, battle nguyên trận và các hệ thống khác vẫn theo [TASKS.md](../TASKS.md) và [FEATURE_MATRIX](FEATURE_MATRIX.csv).

Host cũ của phiên đang phục vụ localhost 5104. Database chính ở `Data/tranky-local.sqlite3` và `Data/config-1.4.4199.sqlite3`. Lệnh chuẩn cho source mới và chế độ fixture ở [README](../README.md).
