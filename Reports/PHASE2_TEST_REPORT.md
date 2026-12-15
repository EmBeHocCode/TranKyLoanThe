# Báo cáo kiểm thử · Giai đoạn 2

**Phạm vi kiểm chứng:** đăng ký/đăng nhập thử, tạo nhân vật, tải hồ sơ, lưu nhân vật chính vào ô 1 và đọc lại qua MSI → HTTP/JSON → C# → SQLite. Chưa nghiệm thu gameplay chiến đấu, thay toàn bộ đội hình, lên cấp hay nhận thưởng.

| Bài kiểm thử | Kết quả quan sát |
|---|---|
| Build và test Windows | .NET 10 build sạch. 6/6 test qua trên ba project riêng gồm 4 Unit, 1 Integration và 1 Regression. Integration dùng host loopback và database fixture riêng. |
| APK và giao diện | Bản Local Dev 02 có package thử riêng, chữ ký v2/v3 hợp lệ. APK gốc và APK Dev 06 trùng fingerprint với audit Giai đoạn 1. |
| Ghi từ MSI | App Cocos đăng ký/đăng nhập qua API server, tạo hồ sơ thử, vào sảnh, bấm Bố trận và nhận xác nhận sau khi server lưu. SQLite đọc được dòng `uid=1`, `template_id=1`, `formation_slot=1`, `revision=2` và trả `integrity_check=ok`. |
| Khởi động lại | Khởi động lại server từ DB cũ, cài cập nhật riêng Local Dev 02 và mở lại app. Đăng nhập và mở hồ sơ/sảnh vẫn đọc được nhân vật trên C#. |
| Cắt đường tới server | Bỏ riêng ADB reverse của Local Dev, lần đăng nhập cho `server_unavailable`. Khi phục hồi reverse, cùng tài khoản đăng nhập được ngay. Không có SQLite tài khoản trên Android để fallback. |

Ảnh và kết quả đối chiếu: [mở hồ sơ sau restart](../Build/localdev-profile-restart.png) · [bấm lưu đội hình](../Build/localdev-formation-saved.png) · [tệp kết quả .NET](../Build/Phase2Tests) · [kiểm tra APK](PHASE2_ARTIFACT_VERIFICATION.json).

## Ngắt Internet Windows

**Chưa đạt nghiệm thu ngắt Internet hoàn toàn.** Chế độ máy bay và tắt dữ liệu di động vẫn để lại tuyến eth0 mà Android đánh dấu VALIDATED. Hai cửa sổ thử đều kết thúc mà không ghi nhận Windows mất hết tuyến mặc định IPv4/IPv6. Chị đã khôi phục trạng thái mạng MSI ban đầu (airplane 0, Wi-Fi 0, mobile data 1), bỏ reverse của cổng thử 5097 và dừng các host fixture. [Kết quả ca đầu](PHASE2_OFFLINE_ATTEMPT01.json) · [Kết quả ca thứ hai](PHASE2_OFFLINE_RESULT.json)

Runner verify_offline_msi.py dùng DB fixture Data/phase2-msi.sqlite3 và tự khởi động host trên cổng 5097, nên cần cổng còn trống. Cung cấp TRANKY_OFFLINE_RUN_ID duy nhất, TRANKY_MSI_FIXTURE_USERNAME và TRANKY_MSI_FIXTURE_PASSWORD cho tài khoản thử đã lưu ô 1. Runner ghi trạng thái mạng trước và sau thao tác và kiểm tra toàn vẹn SQLite. [Runner offline](../Tools/verify_offline_msi.py) · [Bằng chứng SQLite sau restart](PHASE2_PERSISTENCE_EVIDENCE.json)

## Hạn chế chức năng

Luồng này đọc hồ sơ nhân vật mới do server tạo và lưu được vị trí nhân vật chính đầu tiên. Không triển khai hoặc gán trạng thái hoàn tất cho nhiều tướng, đổi khung, đổi tên, hồi thể lực, PvE, thưởng và chiến đấu. Dữ liệu khởi tạo lấy theo Offline Dev 06 đã có. [Cấu trúc dữ liệu](DATABASE_SCHEMA.md) · [Phân tích Battle](PHASE2_BATTLE_REVIEW.md)
