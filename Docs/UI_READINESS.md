# IX.5 · Kho giao diện 1.4.4199

[Build client](../Client/README.md) dùng cùng Cocos, Lua, Android bridge và các tài nguyên đã có. Preview là một biến thể của cùng source, ID `vn.trankyloan.the.localdev.preview`. Biến thể này có bootstrap riêng, chỉ dùng layout tĩnh, tắt touch của panel được xem và bỏ quyền INTERNET trên Android. Launcher và APK gameplay trước đó vẫn thuộc Dev.

## Kết quả

- **3.915 layout .pb** đã nằm trong APK preview. Kiểm CRC từng mục với đúng file gốc. **2.900 layout** có phụ thuộc khớp tĩnh. **1.015 layout** có phụ thuộc chưa thể chứng minh, trong đó có ảnh bọc FE, tham chiếu frame và placeholder của editor. Các file đọc được tương ứng được lưu theo đường dẫn gốc trong pack.
- Luồng preview được thử bằng LuaJIT với các API Cocos mô phỏng. APK được build, xác minh chữ ký và kiểm manifest bằng aapt2. Giao diện của build mới vẫn chờ kiểm trực quan trên thiết bị.
- HUD, hình nền, menu, panel, scene, popup, audio và animation đang có ở bản gameplay được giữ. Chuyển scene, Lua controller, timeline và tài nguyên animation theo từng màn cần ca runtime riêng.

## Đọc FEATURE_MATRIX

Client gameplay ngày 16/12/2026 đã nối màn Đội hình và menu Túi. Build lấy layout và callback `HeroChoosePanel.onItemButtonTouch` từ Lua nền, rồi nối hai lệnh đặt và đổi tướng tới adapter HTTP/JSON. Danh sách tướng, điều kiện mở ô và vị trí lấy từ server.

Menu Túi dùng nhóm 7 của `function_button` với nền, icon, giới hạn cấp hiển thị và cách xếp hàng của Lua nền. Mục Trang bị mở panel hiện có. Các mục thiếu logic hiển thị thông báo. Bố trận giữ nút gốc và hiển thị trạng thái chưa hỗ trợ.

Kiểm lại danh sách 1.015 layout đang vướng cho thấy 753 lượt tham chiếu đến payload FE, 605 lượt chưa khớp file hoặc frame và 324 lượt ảnh mặc định của trình biên tập cần thử runtime. Một layout có thể có nhiều lượt. Nền Đội hình, Bố trận, Túi và đổi giới tính vẫn cần kiểm trực tiếp trên Cocos với dữ liệu được cấp quyền. [Trạng thái và bằng chứng](../Reports/DEVELOPMENT_STATUS.md)

| Cột | Bằng chứng được phép ghi |
|---|---|
| `UI_READY` | `VERIFIED_BASELINE_SLICE` khi màn hoặc thao tác đã qua ca baseline. `GAMEPLAY_PACKAGED_RUNTIME_UNVERIFIED` khi luồng đã có trong APK gameplay và còn chờ Cocos. `PREVIEW_STAGED_RUNTIME_UNVERIFIED` khi có layout đủ tham chiếu tĩnh. `DEPENDENCY_PENDING` khi có phụ thuộc chưa khớp. |
| `LOGIC_READY` | API hoặc cấu hình đã có test gắn với đúng chức năng. Có logic một phần chỉ ghi `VERIFIED_API_SLICE`. |
| `INTEGRATED` | `GAMEPLAY_BUILD_LUA_HTTP_VERIFIED_UI_NOT_RUN` ghi nhận build gameplay, callback LuaJIT và API đã kiểm độc lập, còn ca tích hợp Cocos. Server chưa gắn UI ghi `SERVER_ONLY`. |

`Build/Phase4Next/UI-Catalog-v2/layouts.csv` có kết quả từng layout. `Tools/project_ui_readiness.py` nối báo cáo này với FEATURE_MATRIX hiện có. Các nhóm ẩn, biến thể region, animation và popup phụ thuộc runtime vẫn giữ trạng thái riêng.
