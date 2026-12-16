# Công việc cần phối hợp

Các trạng thái dưới đây chỉ áp dụng cho thao tác đang chờ. Phần lập trình và kiểm thử độc lập vẫn tiếp tục trong [TASKS.md](TASKS.md).

| Action ID | Task ID · Module | Ưu tiên · Trạng thái | Nguyên nhân và phần đã kiểm | Quyền, thao tác và kết quả mong đợi | Dependency · checkpoint · cách tiếp tục |
|---|---|---|---|---|---|
| APK-01 | A5, IX.5 · Android | P1 · DEFERRED | APK chưa ký đã qua CRC và LuaJIT. Chưa kiểm chữ ký và khả năng cập nhật trên thiết bị. | Dùng khóa Dev hợp lệ qua kho khóa cục bộ khi sẵn sàng, không gửi bí mật qua chat. Kiểm chứng fingerprint trước khi cài. | f72ddbb · xác minh đúng package, endpoint và revision, giữ bản cũ để khôi phục. Không ký gói fixture. |
| MSI-01 | IX.5, XII.14–15 · Cocos | P1 · WAITING_USER | Chưa có quyền mới thao tác MSI. Đã thử riêng widget LuaJIT và Java qua HTTP. | Chỉ khi chủ dự án xác nhận MSI rảnh và cho phép thao tác bản Dev, kiểm tra HUD, túi, đội hình, trang bị và đăng nhập. | APK-01 · 97b94f7 · chỉ chạy bản Dev được phép, không chạm game gốc. Nếu sai bản thì dừng ca thiết bị. |
| CONFIG-01 | XII.1–10, A3.2–3 · Dữ liệu thật | P1 · BLOCKED | Thiếu định mức, giá bán và sell_item_limit, open_num_limit và quy tắc số lượng rương, bảng thưởng, liên kết hero_union và đầu vào trận đã xác minh. Reader kỹ năng mới thử bằng dữ liệu tổng hợp. | Dùng bản chiếu số được phép của reader Dev hoặc tệp đã xác minh. Với kỹ năng, xem [hợp đồng reader](Database/README.md#cấu-hình-khởi-tạo-kỹ-năng). Kiểm ID, nguồn, quyền dùng và revision. | MSI-01 nếu phải chạy reader · 5cee714 · thử nhập trong DB riêng, giữ chặn giao dịch chưa đủ dữ liệu. |
| HOST-01 | A5–6, XII.13 · V4 | P1 · DEFERRED | Chưa được đổi host chính. Gói cục bộ đã thử khởi động và phục hồi trên DB test. | Khi có quyền mới, tạo backup cặp DB thật, so sánh số dòng và hash trên bản sao, thử migration và rollback trước cutover. | APK-01, MSI-01 · f72ddbb · chỉ chuyển khi phiên bản khớp và đường lui đã được kiểm. Nếu lỗi giữ host và DB cũ. |
