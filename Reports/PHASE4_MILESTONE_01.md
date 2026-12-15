# Giai đoạn 4 · Mốc 1 · Hồ sơ, ví, roster và ô đội hình đầu

Client vẫn sử dụng Cocos/Lua Dev 06 và adapter Java HTTP/JSON. APK Dev 03 dùng package thử `vn.trankyloan.the.localdev`. Luồng Localhost đã được trả về cổng `5104` qua ADB reverse sau khi hoàn tất ca LAN.

## Kết quả có mã chạy

| Module | C# và SQLite | Mức kiểm chứng |
|---|---|---|
| Identity / Character | Giữ `players` và `sessions`. Migration schema Local Dev 1 → 2 chạy trong transaction. Chuyển hồ sơ, số dư, protagonist và ô đội hình sang bảng chuẩn hóa. Bảng `legacy_phase2_characters` giữ dấu vết của lần chuyển. Dữ liệu đang chạy được đọc từ schema mới. | Đối chiếu trường hồ sơ/tài khoản trước và sau migration trên bản sao thật. Kiểm thử retry tạo, trùng tên, tách account và restart. Đăng nhập và vào sảnh đã chạy trên MSI. |
| Catalog | File SQLite riêng, import 281 unlock node từ bản đọc runtime đã lưu của client 1.4.4199. Hash revision tính trên tập trường đã duyệt. Bản ghi 106 trả cấp 60. Hai template khởi đầu lấy từ hợp đồng Dev 06. | Dữ liệu thật được kiểm SQLite và kiểm 281 hàng ở revision hoạt động. Test cấu hình lỗi giữ revision tốt cuối cùng. |
| Economy và Inventory | Đọc ví/tồn kho theo account. Phát thưởng nội bộ ghi số dư, stack, nguồn thưởng và ledger cùng transaction. Cùng nguồn/kỳ và payload không phát lại, payload khác trả conflict. | Hai grant chạy song song chỉ một commit, overflow rollback toàn bộ, account kia giữ nguyên. Gói thưởng trong test là fixture tổng hợp. |
| Roster và Formation | Roster đọc từ `hero_instances`. `formation_slots` dùng FK ghép để một account chỉ ghi tướng sở hữu. Giữ format hồ sơ cũ và kiểm revision trên thao tác đặt ô. Lua render protagonist từ dữ liệu roster C# bằng layout sẵn có. | MSI mở danh sách tướng, lưu ô 1, kiểm trực tiếp SQLite và đọc lại sau restart qua localhost và LAN HTTPS. Phạm vi runtime hiện là nhân vật chính và ô 1. |
| Battle và lực chiến | `LuaBattleMath` triển khai hit/crit/parry, heal, nộ, damage kênh vật lý/pháp cơ sở và tổng lực chiến dùng attr chưa làm tròn. Client chưa mở luồng chơi trận mới. | 20 ca đầu vào tổng hợp so với output LuaJIT trích từ source 1.4.4199, gồm thứ tự tag RNG của các nhánh đã port. Chưa đối chiếu nguyên trận, replay, bộ selector/buff, config trận và thuộc tính đầy đủ. |

## Bằng chứng

- **18/18 test .NET** đạt gồm 13 Unit, 1 HTTP Integration và 4 Regression. [TRX](../Build/Phase4Tests/final)
- **Localhost MSI đạt**. Đăng nhập, vào sảnh, ghi ô 1, mở lại app và đọc roster từ server. [Kết quả](../Build/Phase4Msi-attempt3/result.json) · [Đội hình sau restart](../Build/Phase4Msi-attempt3/formation-after-restart.png)
- **LAN HTTPS MSI đạt** qua `192.168.1.4:5105` với CA dành riêng cho APK thử, cùng luồng và không dùng reverse cho ca LAN. Server LAN fixture đã dừng sau ca thử. [Kết quả LAN](../Build/Phase4Msi-lan02/result.json) · [Màn Võ tướng](../Build/Phase4Msi-lan02/roster.png)
- File chạy hiện tại là `Data/tranky-local.sqlite3` với bản sao đã migrate từ `Data/phase2-msi.sqlite3`. File config riêng `Data/config-1.4.4199.sqlite3`. Cả hai đạt integrity và foreign key check. Bản Phase 2 vẫn ở schema 1 và được giữ nguyên.

## Việc còn lại theo phụ thuộc

1. Nối thêm tướng và đổi ô theo quy tắc mở khóa, định danh template và tài nguyên đã xác nhận. Mở các thao tác tiêu/ghép vật phẩm và trang bị khi có catalog tương ứng.
2. Đối chiếu quy tắc nâng cấp/chiêu mộ bằng config thật. Dùng phí, nguyên liệu và pool đã xác minh cho transaction.
3. Dựng một trận và một ải hoàn chỉnh khi có battle config, đội/quái và chiến báo chuẩn. Các hệ thống shop, nhiệm vụ, thư, sự kiện và cạnh tranh tiếp tục theo [lộ trình](phase3_1.4.4199/IMPLEMENTATION_ROADMAP.md).

[Ma trận triển khai](FEATURE_MATRIX.csv) · [Cách chạy Dev](../Client/README.md)
