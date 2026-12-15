# Trận Ký Loạn Thế

- Tiếp tục I–XIV trong TASKS.md. Tra FEATURE_MATRIX.csv ở root, Docs/SOURCE_STRUCTURE.md và đúng phần báo cáo giai đoạn 3–4 liên quan. Reports/FEATURE_MATRIX.csv chỉ lưu bằng chứng cục bộ. Tránh audit lại, refactor diện rộng, project và công cụ thừa.
- Duy trì một client gameplay Cocos/Lua. Dùng lại runtime, Lua, controller, layout, HUD, menu, animation, điều hướng và điều kiện mở khóa từ nguồn được phép của 1.4.4199. Giữ màn hình khi thiếu backend, báo rõ thao tác chưa hỗ trợ. Preview chỉ dùng thử UI.
- Server/TranKyLoanThe.sln dùng .NET 10, Modular Monolith và SQLite tách config khỏi người chơi. C# quyết định trạng thái. Ưu tiên Character → Economy → Inventory → Hero → Formation → Equipment → Progression → Recruitment → Battle → Campaign → ma trận còn lại.
- Dựa vào Lua và config đã xác minh. Kiểm ownership, revision, transaction, retry, migration và rollback. Dùng fixture riêng và ghi rõ giới hạn. Giữ dữ liệu gốc, DB vận hành và backup. Không vượt bảo vệ tài nguyên, gọi server game ngoài hoặc thao tác MSI khi chưa được phép.
- Test có trọng tâm khi sửa, regression khi chốt mốc. Tránh lặp build/test cùng input. Ghi rõ UI_PACKAGED, UI_READY, LOGIC_READY và INTEGRATED theo bằng chứng. Cập nhật TASKS.md và ma trận, nêu điểm nghẽn và việc kế tiếp.
- Đối chiếu commit, APK, binary, schema và config trước triển khai. Commit theo nhóm. Chỉ push source, schema, config mẫu và tài liệu được phép lên EmBeHocCode/TranKyLoanThe. Loại APK, assets gốc, DB, backup, bí mật và build khỏi Git. Không viết lại lịch sử.
