# Công việc cần phối hợp

Các trạng thái dưới đây chỉ áp dụng cho thao tác đang chờ. Phần lập trình và kiểm thử độc lập vẫn tiếp tục trong [TASKS.md](TASKS.md).

| Action ID | Task ID · Module | Ưu tiên · Trạng thái | Nguyên nhân và phần đã kiểm | Quyền, thao tác và kết quả mong đợi | Dependency · checkpoint · cách tiếp tục |
|---|---|---|---|---|---|
| APK-01 | A5, IX.5 · Android | P1 · DEFERRED | APK chưa ký đã qua CRC và LuaJIT. Chưa kiểm chữ ký và khả năng cập nhật trên thiết bị. | Dùng khóa Dev hợp lệ qua kho khóa cục bộ khi sẵn sàng, không gửi bí mật qua chat. Kiểm chứng fingerprint trước khi cài. | 2e87589 · xác minh đúng package, endpoint và revision, giữ bản cũ để khôi phục. Không ký gói fixture. |
| MSI-01 | IX.5, XII.14–15 · Cocos | P1 · WAITING_USER | Chưa có quyền mới thao tác MSI. Đã thử riêng widget LuaJIT và Java qua HTTP. | Chỉ khi chủ dự án xác nhận MSI rảnh và cho phép thao tác bản Dev, kiểm tra HUD, túi, đội hình, trang bị và đăng nhập. | APK-01 · 97b94f7 · chỉ chạy bản Dev được phép, không chạm game gốc. Nếu sai bản thì dừng ca thiết bị. |
| CONFIG-01 | XII.1–10, A3.2–3 · Dữ liệu thật | P1 · BLOCKED | Thiếu định mức, bảng thưởng và đầu vào trận đã xác minh. Dữ liệu tổng hợp chỉ dùng để thử kỹ thuật. | Dùng bản chiếu số được phép của reader Dev hoặc tệp cấu hình đã được xác minh. Đối chiếu ID, nguồn, quyền dùng và revision. | MSI-01 nếu phải chạy reader · 2474911, 97b94f7 · thử nhập trong DB riêng, giữ chặn giao dịch chưa đủ dữ liệu. |
| HOST-01 | A5–6, XII.13 · V4 | P1 · DEFERRED | Chưa được đổi host chính. Gói cục bộ đã thử khởi động và phục hồi trên DB test. | Khi có quyền mới, tạo backup cặp DB thật, so sánh số dòng và hash trên bản sao, thử migration và rollback trước cutover. | APK-01, MSI-01 · 2e87589 · chỉ chuyển khi phiên bản khớp và đường lui đã được kiểm. Nếu lỗi giữ host và DB cũ. |
