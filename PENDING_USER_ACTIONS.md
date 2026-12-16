# Công việc cần phối hợp

Các trạng thái dưới đây chỉ áp dụng cho thao tác đang chờ. Phần lập trình và kiểm thử độc lập vẫn tiếp tục trong [TASKS.md](TASKS.md).

| Action ID | Task ID · Module | Ưu tiên · Trạng thái | Nguyên nhân và phần đã kiểm | Quyền, thao tác và kết quả mong đợi | Dependency · checkpoint · cách tiếp tục |
|---|---|---|---|---|---|
| APK-01 | A5, IX.5 · Android | P1 · COMPLETED | Dev V4 ký v2/v3 bằng khóa hiện có. Khớp chứng thư bản cài trước và SHA-256 sau cập nhật. | Đã cấp quyền Dev. Các bản sau vẫn kiểm package, chứng thư và endpoint. | ef5cfd1 · APK cũ cất riêng tại Build/MSI/V4-ef5cfd1/previous-dev.apk. Không ký fixture. |
| MSI-01 | IX.5, XII.14–15 · Cocos | P1 · IN_PROGRESS | Đã cấp quyền MSI cho bản Dev. Đăng ký, đăng nhập, tạo nhân vật với người dùng, sảnh, túi, đội hình, tướng, chương 1001, cửa sổ ải và lưu vị trí chiến đấu đã chạy. | Không chờ quyền. Tạm tránh MSI khi người dùng thao tác. | APK-01 · ef5cfd1 · đã kiểm SQLite và HTTP sau restart 5169. Còn kiểm lại MSI khi không có người cùng thao tác, kéo đổi ô và nhiều tướng. |
| CONFIG-01 | XII.1–10, A3.2–3 · Cấu hình | P1 · PARTIAL | Reader Dev 1.4.4199 trên MSI đã xuất dữ liệu. Đã nhập 15 nhóm được kiểm, gồm EXP, trang bị, cường hóa và dữ liệu kỹ năng giới hạn. Lịch sáu vị trí đã dùng trên MSI. | Tiếp tục kiểm từ reader được phép. Chưa đủ nguồn xác minh quà lên cấp, bộ đếm và trọng số rút, quy đổi battleGrid, chỉ số trận, phần thưởng rơi và tiến trình hướng dẫn. | MSI-01 · ef5cfd1 · xem RESEARCH_REQUESTS.md tại C:/GameAnalysis/OfflineReference và TASKS.md. Không suy luận kết quả hoặc cấp thưởng. |
| HOST-01 | A5–6, XII.13 · V4 | P1 · DEFERRED | Chưa được đổi host chính. Gói cục bộ đã thử khởi động và phục hồi trên DB test. | Khi có quyền mới, tạo backup cặp DB thật, so sánh số dòng và hash trên bản sao, thử migration và rollback trước cutover. | APK-01, MSI-01 · e8183f6 · chỉ chuyển khi phiên bản khớp và đường lui đã được kiểm. Nếu lỗi giữ host và DB cũ. |
