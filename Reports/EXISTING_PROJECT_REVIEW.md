# Rà soát dự án Trận Ký Loạn Thế hiện có

## Thành phần và mức kiểm chứng

| Thành phần | Hiện trạng và quyết định tái sử dụng |
|---|---|
| `client/offline-native` | Nhánh Dev dùng runtime Cocos, layout gốc và cầu nối Java/Lua cục bộ. Có source Java/Lua, công cụ build, đồng bộ phát triển và APK Dev 06. Bằng chứng cũ ghi tạo nhân vật, vào sảnh, và kiểm thử hồ sơ/ba tab khung ở snapshot được ghi tên. Có thể dùng làm nền đánh giá Android, còn kết nối C# chưa thử. |
| `client/lua` | Có cầu nối thao tác phó bản và tài liệu Lua. Là dấu vết điểm nối. Chưa có bằng chứng cầu nối chạy xuyên qua C# từ APK Dev. |
| `client/android`, `client/web`, `client/offline-android` | Có các bản preview Android/WebView và web phục vụ demo API. Giữ làm tài liệu và đối chiếu hợp đồng mẫu. Không chọn làm mặt client chính. |
| `src/BattleCore`, `src/OfflineTrial` | BattleCore nhắm `.NET Standard 2.1` và chiến đấu mẫu `arena-1` với ba tướng demo. OfflineTrial nhắm .NET 10, SQLite có giao dịch và mã lượt chống ghi lặp. Tái sử dụng cách test, cấu trúc báo cáo và mẫu giao dịch sau khi rà. |
| `server/TranKyLoanThe.Server` | ASP.NET Core .NET 10, API /health và nhóm /api; có DI, session, GameStore, WAL, schema version 2 và phòng thử. Đây là đầu vào tốt cho thiết kế host/persistence. Contract HTTP/JSON tách biệt giao thức Cocos gốc. |

## Kiểm thử mới

- Dùng **.NET SDK cục bộ 10.0.405 và runtime 10.0.16**. `dotnet` trên PATH chỉ thấy runtime 8 và chưa thấy SDK. Restore từ cache NuGet local và build Release **0 cảnh báo, 0 lỗi** cho solution offline và csproj server riêng, từ bản sao source nhỏ trong `Build/Audit`.
- OfflineTrial dùng SQLite mới. Lượt đầu lưu trận mẫu **34 sự kiện**, trừ thể lực một lần. Gửi lại cùng mã lượt trả chiến báo cũ và giữ nguyên số dư. Tiến trình độc lập đọc lại chiến báo. SQLite qua kiểm tra toàn vẹn.
- HTTP chỉ bind `127.0.0.1` với cổng do hệ thống cấp. Hồ sơ tổng hợp qua đăng ký, đăng nhập, chọn server mẫu và đổi tên. Hai hồ sơ tổng hợp xếp đội hình, mở phòng, đánh trận mẫu và gọi lại kết quả mà không nhân thưởng. Sau khi restart, tên, đội hình, số dư và replay còn nguyên; SQLite schema 2 qua kiểm tra.
- APK Dev 06 qua CRC và `apksigner verify` với chữ ký v2/v3. Bằng chứng runtime Android trong báo cáo này là lịch sử sẵn có. Lượt audit hiện tại không cài APK, không truy cập dữ liệu ứng dụng trên MSI và chưa chạy luồng Android kết nối server. Bài test C# không mở dịch vụ game bên ngoài, nhưng Windows chưa được thử ở trạng thái ngắt Internet hoàn toàn. [Kết quả smoke test](audit_smoke.json) · [Kiểm thử tạo nhân vật/sảnh trước đây](../../GameAssets/reports/kiem_thu_offline_nhan_vat_sanh.md) · [Kiểm thử hồ sơ trước đây](../../GameAssets/reports/kiem_tra_menu_ho_so_offline.md)

## Chất lượng và giới hạn

Bản prototype đã có các điểm có thể giữ gồm kiểm tra đầu vào, version schema, giao dịch và khả năng thử idempotency. API và GameStore còn gom nhiều trách nhiệm, logic demo có dữ liệu và luật cố định. Chỉ kiểm chứng được ba tướng mẫu và một trận thử. Không thấy test project C# riêng hoặc Git trong cây dự án hiện tại. Việc mở rộng nên đưa use case và persistent store ra khỏi route HTTP, bổ sung fixture theo phiên bản cấu hình, cơ chế chống lặp và regression cho thao tác đã có. Các lỗi callback scene, timer, UTF-8 và múi giờ đã tái hiện trên Lua nền ở audit trước. [Báo cáo lỗi Lua](../../GameAssets/reports/audit_1.4.4199_2026-12-16/logic_checks.csv)

Tệp mới và log thử nằm ngoài cây gốc. Source thử được sao chép giới hạn vào `Build/Audit/source-copy`; bản SQLite tổng hợp nằm trong `Build/Audit/smoke`. Đây là bản đối chiếu để kiểm tra chất lượng, chưa phải cây source chính thức. [Công cụ smoke](../Tools/audit_smoke.py)
