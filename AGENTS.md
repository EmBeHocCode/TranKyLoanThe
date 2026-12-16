# Trận Ký Loạn Thế

- Đọc [chuẩn kiến trúc](Docs/TARGET_STRUCTURE.md) cùng checkpoint cuối TASKS.md và PENDING_USER_ACTIONS.md khi mở nhóm việc hoặc sau khi thu gọn ngữ cảnh.
- Tiếp tục I–XIV trong TASKS.md. Tra FEATURE_MATRIX.csv ở root, Docs/SOURCE_STRUCTURE.md và đúng phần báo cáo giai đoạn 3–4 liên quan. Reports/FEATURE_MATRIX.csv chỉ lưu bằng chứng cục bộ. Tránh audit lại, refactor diện rộng, project và công cụ thừa.
- Duy trì một client gameplay Cocos/Lua. Dùng lại runtime, Lua, controller, layout, HUD, menu, animation, điều hướng và điều kiện mở khóa từ nguồn được phép của 1.4.4199. Giữ màn hình khi thiếu backend, báo rõ thao tác chưa hỗ trợ. Preview chỉ dùng thử UI.
- Server/TranKyLoanThe.sln dùng .NET 10, Modular Monolith và SQLite tách config khỏi người chơi. C# quyết định trạng thái. Ưu tiên Character → Economy → Inventory → Hero → Formation → Equipment → Progression → Recruitment → Battle → Campaign → ma trận còn lại.
- Dựa vào Lua và config đã xác minh. Kiểm ownership, revision, transaction, retry, migration và rollback. Dùng fixture riêng và ghi rõ giới hạn. Giữ dữ liệu gốc, DB vận hành và backup. Không vượt bảo vệ tài nguyên, gọi server game ngoài hoặc thao tác MSI khi chưa được phép.
- Test có trọng tâm khi sửa, regression khi chốt mốc. Tránh lặp build/test cùng input. Ghi rõ UI_PACKAGED, UI_READY, LOGIC_READY và INTEGRATED theo bằng chứng. Cập nhật TASKS.md và ma trận, nêu điểm nghẽn và việc kế tiếp.
- Đối chiếu commit, APK, binary, schema và config trước triển khai. Commit theo nhóm. Chỉ push source, schema, config mẫu và tài liệu được phép lên EmBeHocCode/TranKyLoanThe. Loại APK, assets gốc, DB, backup, bí mật và build khỏi Git. Không viết lại lịch sử.

## Nội dung và bàn giao

- Phần bổ sung A1–A7 trong TASKS.md đi cùng I–XIV. Chốt nghiệp vụ trước khi đổi cấu trúc. Chỉ tách class khi có lý do kỹ thuật cụ thể.
- Tách Client, Server, Resources, Config, Database, Runtime, Release, Tools, Scripts và Docs. Ưu tiên đường dẫn tương đối và nguồn cấu hình được. Giữ runtime cũ đến khi kiểm backup, migration và rollback. Không đưa build, log, cache, backup, DB, secrets hoặc tài nguyên riêng lên Git.
- Manifest nối template ID, resource key, phụ thuộc và revision. Bảo toàn byte, atlas, frame, pivot và timeline. Scale, offset, anchor, crop và tỷ lệ thuộc từng ngữ cảnh hiển thị. Dùng cache và cơ chế nạp của client gốc.
- Tách Game Config DB, Player DB và cấu hình vận hành. Template định nghĩa nội dung, instance biểu thị sở hữu. Tách baseline, authored và fixture. Ưu tiên thêm nội dung bằng dữ liệu, kiểm ID, liên kết, asset và revision trước khi nhập. Giữ ví dụ thêm item, tướng, trang bị.
- Kiểm import/export theo module, build từ workspace sạch, seed, migration, regression và khôi phục. Chưa đủ chữ ký APK, backup, rollback và quyền MSI thì không triển khai thực. Chỉ commit và push theo nhóm được phép.

## Quyền tự chủ xuyên suốt Goal

- Tự thực hiện các thay đổi có thể khôi phục trong dự án. Được tổ chức, di chuyển và sửa source, tài nguyên được phép, config, schema, migration, seed và tooling cần thiết. Được dùng PowerShell, Python, .NET, WSL, cài dependency tin cậy cục bộ, build, test, sửa lỗi, chạy và dừng tiến trình thử riêng, tạo tài khoản và DB thử, backup, checkpoint, commit và push hợp lệ lên repo chính thức.
- Không chờ phê duyệt thao tác thông thường. Gặp blocker thì ghi nguyên nhân và tiếp tục phần độc lập. Hỏi trước khi ảnh hưởng dữ liệu thật, hệ thống bên ngoài, bảo mật, chi phí hoặc có hậu quả khó khôi phục.
- Giữ nguyên C:/GameAssets, DB người chơi, backup, dữ liệu cá nhân, ứng dụng và dự án khác. Không thay OS, registry, firewall, phân vùng, cấu hình bảo mật toàn máy, vượt bảo vệ, công khai dữ liệu riêng, force push, xóa lịch sử hoặc làm thao tác không thể khôi phục. Chưa được mở MSI hay triển khai host chính khi chưa có phép mới.

## Tạm hoãn công việc và thực thi không gián đoạn

- Không dừng toàn bộ Goal vì một task cần người dùng cấp quyền, xác nhận hoặc thao tác thủ công. Hoàn thiện phần khả thi, lưu checkpoint và chuyển sang task độc lập tiếp theo.
- Duy trì `PENDING_USER_ACTIONS.md` tại root repository làm danh sách tập trung các công việc cần người dùng can thiệp.
- Mỗi mục phải có Action ID, Task ID, module, mức ưu tiên, trạng thái, nguyên nhân, phần đã hoàn thành, quyền cần cấp, hướng dẫn thao tác, kết quả mong đợi, dependency, checkpoint và cách tiếp tục.
- Sử dụng `DEFERRED` cho công việc tạm hoãn, `WAITING_USER` cho công việc cần người dùng và `BLOCKED` cho trở ngại kỹ thuật hoặc dữ liệu. Không đánh dấu `COMPLETED` khi chưa nghiệm thu.
- Đồng bộ trạng thái với `TASKS.md` và `FEATURE_MATRIX.csv`. Không tạo báo cáo trùng lặp hoặc ghi thông tin nhạy cảm vào danh sách chờ.
- Sau mỗi checkpoint, kiểm tra các blocker có điều kiện đã thay đổi. Chủ động tiếp tục task được giải phóng mà không audit lại hoặc kiểm tra lặp lại không cần thiết.
- Khi người dùng yêu cầu xử lý danh sách chờ, hướng dẫn từng bước cấp quyền, thao tác, kiểm chứng kết quả và rollback nếu cần.
- Trong thời gian chờ ký APK, quyền MSI, dữ liệu config, migration DB thật hoặc triển khai host chính, tiếp tục phát triển source, gameplay, assets, catalog, database thử nghiệm và các module không phụ thuộc.
- Không coi việc tạm hoãn là lý do bỏ qua vĩnh viễn yêu cầu. Không tự vượt giới hạn quyền hoặc cơ chế bảo vệ để giải quyết blocker.
- Chỉ kết thúc hoặc tạm dừng toàn bộ Goal khi đạt mục tiêu, chạm giới hạn thực thi hoặc không còn công việc độc lập, hữu ích và an toàn nào có thể thực hiện.


## Duy trì tiến độ dài hạn

- Đọc lại AGENTS.md, checkpoint cuối TASKS.md và PENDING_USER_ACTIONS.md khi bắt đầu lượt mới hoặc sau khi context được compact; không đọc lại toàn bộ lịch sử nếu không cần thiết.
- Ưu tiên hoàn thiện nghiệp vụ theo chiều sâu và giải quyết dependency dùng chung. Không kéo dài Goal bằng các thay đổi nhỏ không mang lại giá trị thực tế.
- Tập hợp những yêu cầu cần người dùng vào danh sách chờ để xử lý theo nhóm. Không gửi yêu cầu phê duyệt riêng lẻ nếu công việc có thể tạm hoãn an toàn.