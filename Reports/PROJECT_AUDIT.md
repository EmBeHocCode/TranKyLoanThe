# PROJECT AUDIT · Trận Ký Loạn Thế · Giai đoạn 1

**Kết luận xin duyệt:** giữ Offline Native Dev làm nhánh kiểm thử Cocos/Lua và lấy prototype C# hiện có làm nguồn đối chiếu. Triển khai lát cắt đầu tiên chỉ sau khi phê duyệt đường kết nối từ bản Dev tới localhost, quyền sử dụng các thành phần cần thiết và hợp đồng API thử. APK phát hành là bản tham chiếu. [Kiến trúc client](CLIENT_ARCHITECTURE.md) · [Đánh giá dự án hiện có](EXISTING_PROJECT_REVIEW.md) · [Thành phần thiếu](MISSING_COMPONENTS.md)

## Kiểm kê trực tiếp ngày 16/12/2026

Rà đệ quy **164.101 tệp** và **4.535 thư mục** trong `C:\GameAssets`, khoảng **42,41 GiB logic**, gồm cả đầu ra và ảnh đĩa làm việc. Cây dự án cũ có **220 tệp**, gồm 166 tệp dưới thư mục build `bin/obj/out` và 54 tệp bên ngoài các thư mục đó. Kiểm kê ảnh đĩa ở mức đường dẫn và kích thước. Giữ nguyên ảnh đĩa làm việc, backup MSI, APK và dự án cũ. Tại đầu lượt chạy, ổ C còn khoảng 102,53 GiB. [Kiểm kê CSV](RESOURCE_INVENTORY.csv) · [Số liệu và fingerprint](audit_facts.json)

| Nhóm | Kết quả |
|---|---|
| APK nền | 63.682 mục tệp, CRC đọc toàn bộ không lỗi. Toàn bộ mục khớp tên, kích thước và CRC với lượt rà trước. Launcher APK gốc là `newsdk.activity.UserAgreementActivity`. |
| Mã client và tài nguyên | 9.005 tệp Lua đọc được, 53.763 game resource, 11 tệp native đã biên dịch và 2 tệp DEX. Danh mục tĩnh trước đó có 305 thư mục module, 200 vị trí nút và 281 điều kiện mở. Các số mục UI có thể trùng chức năng. |
| Kiểm chứng PNG | Đọc lại SHA-256 của **17.577/17.577 PNG V2**, tất cả khớp lần mở pixel bằng Pillow. Đối chiếu nguồn ghi **4.334 PNG nguyên bản khớp từng byte** và **13.243 nguồn bọc có PNG đã đọc được**. [Đối chiếu mới](png_reverification.json) · [Kiểm tra PNG theo nguồn](../../GameAssets/reports/audit_1.4.4199_2026-12-16/png_source_class.csv) |
| Độ đầy đủ assets | Trong `assets/res`, 42.052 nguồn có 47.138 đầu ra hiện hữu; 11.711 nguồn chưa có đầu ra xử lý và 263 DB xuất một phần. 265/269 DB vượt kiểm tra SQLite. Atlas, animation và UI cần đối chiếu phụ thuộc và playback. [Chi tiết theo tệp](../../GameAssets/reports/audit_1.4.4199_2026-12-16/bao_cao.md) |
| APK Dev | Dev 06 có 494 tệp, chạy nhánh ARM64, package riêng và chữ ký v2/v3 hợp lệ. Hai thư viện ARM64 trùng từng byte với bản nền. DEX chính của APK nền hiện diện dưới tên `classes2.dex` trong Dev. Manifest Dev không khai báo `INTERNET`. |

`RESOURCE_INVENTORY.csv` biểu diễn hai phạm vi bằng cột `scope`. Dòng `workspace` là tệp vật lý; dòng `base_apk` là mục trong APK. Các trường định dạng, phân loại và trạng thái xuất kế thừa lần kiểm chứng gần nhất, có đối chiếu với định danh mục trong APK. Không cộng hai phạm vi để suy ra kích thước ổ đĩa. Cây `exported` còn chứa APK Dev, báo cáo, bản sao thô và các đầu ra cũ, nên số tệp vật lý ở đó khác số nguồn chuyển đổi.

## Khả thi và kiến trúc đề xuất

```text
Android Dev hợp lệ (Cocos/Lua, layout sẵn)
    │ API local của dự án
    ▼
GameServer.Host (.NET 10 / ASP.NET Core)
    ├── GameServer.Application + Domain / Modules
    ├── GameServer.Network / Protocol
    ├── GameServer.Configuration → bảng tĩnh theo phiên bản, chỉ đọc
    ├── GameServer.Battle → mô phỏng và battle report
    ├── GameServer.Persistence → SQLite player riêng, migration và backup
    └── GameServer.GM → quản trị local, xác thực riêng và audit log
```

Đề xuất **Modular Monolith**. Host loopback gọi use case qua DI; module nối với SQLite qua interface lưu trữ. SQLite dùng giao dịch ghi ngắn, khoá nghiệp vụ bằng ID thao tác và ràng buộc duy nhất cho phần thưởng. Fix lỗi scene, timer, UTF-8 theo ca tái hiện có sẵn chỉ khi bước tích hợp đi qua các luồng đó. Bản demo Windows chứng minh SDK, host, SQLite, lưu trận mẫu và đọc lại sau restart hoạt động. Khả năng dùng giao diện và runtime Cocos có bằng chứng trên Dev. Giao tiếp từ Android tới C#, dữ liệu trận tương đương Lua và chạy khi Windows ngắt Internet vẫn là các mốc mở. [Vòng đời .NET 10 LTS](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) · [Giao dịch Microsoft.Data.Sqlite](https://learn.microsoft.com/dotnet/standard/data/sqlite/transactions) · [Giới hạn async của SQLite](https://learn.microsoft.com/dotnet/standard/data/sqlite/async)

Đường ít công nhất là dùng **HTTP/JSON riêng của dự án cho bản Dev**, nếu người dùng duyệt sửa bản Dev và kiểm chứng đường kết nối MSI. Cách này giảm phụ thuộc vào AMF3 của APK phát hành trong lát cắt đầu. Dev 06 hiện không có quyền mạng trong manifest, nên tích hợp đòi hỏi một build Dev mới và kênh local được phép. [Quyền mở socket Android](https://developer.android.com/reference/android/Manifest.permission#INTERNET) Chưa đánh giá nhánh thay engine hoặc client mới. Native engine/SDK đầy đủ không có trong dữ liệu được rà, nên khả năng tự build lại mọi thành phần từ source là chưa chứng minh. [Chi tiết ranh giới client](CLIENT_ARCHITECTURE.md)

## Roadmap và cổng nghiệm thu

| Sau phê duyệt | Bằng chứng cần có trước khi mở rộng |
|---|---|
| 1. Ghim nền 1.4.4199 và subset asset cho luồng mở app → sảnh | Có manifest đầu vào, đúng hình/font/layout và bản Dev thử vẽ được trên MSI. Bảng tính năng chỉ ghi những gì có bằng chứng. |
| 2. Thử một API local giữa Dev và C# | Dùng tài khoản tổng hợp, kiểm tra route từ MSI, chứng minh tổ hợp Dev → localhost → SQLite. Nghiệm thu bằng health và đọc lại hồ sơ. |
| 3. Hoàn thiện lát cắt chiến đấu | Dữ liệu tướng, đội hình, ải và thưởng có nguồn rõ. So chiến báo Lua/C# theo seed và fixture. Thử gửi lại, restart và replay. |
| 4. Mở rộng module và GM | Mỗi module có use case, dữ liệu lưu, test lỗi và trạng thái trong feature matrix. GM local có xác thực, audit log và scope quản trị rõ. |
| 5. Đóng gói và thử ngắt Internet | Khởi động đơn giản, health check, backup/restore, regression từ đăng nhập đến lưu chiến báo. Thử trực tiếp client và server khi Windows ngắt Internet. |

Mốc kỹ thuật tiếp theo trước khi cam kết gameplay là một proof tích hợp nhỏ, dự kiến **1–2 phiên 60 phút** sau khi có phê duyệt và đủ quyền trên bản Dev. Chưa ước lượng thời gian hoàn thiện toàn bộ tính năng vì còn thiếu fixture chiến đấu, cấu hình và trạng thái các module theo phiên bản.

**Trạng thái bàn giao:** hoàn tất Giai đoạn 1. Đã build và chạy lại prototype trên bản sao riêng. Chờ phê duyệt nhánh Dev Cocos/Lua + HTTP local + .NET 10/SQLite trước khi thay đổi client hoặc bắt đầu triển khai kiến trúc chính thức. [Smoke test](audit_smoke.json)
