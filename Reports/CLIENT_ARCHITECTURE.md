# Kiến trúc client · Giai đoạn 1

## Hai bản cần phân biệt

| Dòng | Thành phần | Mức xác nhận |
|---|---|---|
| APK nền `base.apk` | Package `com.babeltime.sg2.zyx`, Android versionName `2.2.8`, versionCode `7775`. Lua khai báo script `1.4.4199`, package nội dung `1.4.2350`. | Đã phân tích manifest, ZIP, Lua và dấu vết native. |
| Offline Dev 06 | Package Android riêng `vn.trankyloan.the.offline.nativeui`, entry Java `LoginActivity`, entry Lua dev, Java/SQLite cục bộ, Cocos runtime có sẵn. | Đã kiểm tra APK, CRC và chữ ký v2/v3. Có nghiệm thu MSI lịch sử cho bản snapshot hồ sơ. |
| 1.4.4264 | Phiên bản nội dung từng thấy trên MSI. | Chưa có bộ dữ liệu được phép đọc để kiểm kê hoặc dùng làm nền. |

Trong Lua có lời gọi `CCDirector`, `CCFileUtils`, `CCSpriteFrameCache`, `CCArmatureDataManager`, `GUIReader` và Spine. Binary ARM64 chứa chuỗi LuaJIT 2.1.1699308862 cùng dấu vết `CCArmatureDataManager`, `CConfigurationManager` và `addDataFromBitCache`. Như vậy đã xác định Cocos2d-x/LuaJIT và họ API Cocos cũ. README dự án ghi Cocos2d-x 2.2.3 tùy biến. Kiểm tra dấu vết lần này chưa xác nhận được chính xác phiên bản C++ upstream. [Luồng gốc trong Lua](../../GameAssets/assets/scripts/main.lua) · [Kiến trúc client đã rà](../../GameAssets/reports/client_architecture.md)

## Core và dữ liệu

| Lớp | Luồng thực tế đọc được |
|---|---|
| Khởi động | `main.lua` lập search path cho `scripts`, `res`, `res/jsonUI` và có overlay `Resources` trong thư mục writable khi bật cập nhật. `initer.lua` nạp cấu hình, class, locale, notifier và manager. |
| UI, lifecycle | `ModuleManager` và `SceneManager` điều phối mở scene, trạng thái loading, touch priority và callback. `BaseJsonUI` kết hợp layout và callback Lua. `JsonUiCache` dựng widget qua GUIReader, lưu cache và clone. |
| Đồ họa và âm thanh | `AssetManager` ghép texture, metadata atlas và armature theo đường dẫn. Spine cần skeleton JSON, atlas và các trang texture. Audio đi qua `AudioEngine`. Các tệp đã chuyển đổi bên ngoài runtime vẫn cần giữ đúng các quan hệ đó. |
| Event, thời gian, lưu cục bộ | Notifier, manager và các lớp dữ liệu cập nhật UI; `TimerManager` xử lý tick và callback; `TimeManager` bù giờ máy chủ; dự án Dev dùng SQLite từ `LocalAccounts.java` và tùy chọn giao diện trên thiết bị. |
| Cấu hình và mô phỏng | `DbControllor` đọc bảng tĩnh qua `CConfigurationManager`. `main_server.lua` gọi lớp mô phỏng, chạy `doBattle` và tạo battle report. Các nhánh `game_TM` cần lần theo điểm gọi trước khi hợp nhất. |

## Network và ranh giới dịch vụ

- `Network.lua` tạo kết nối qua `CNetwork` native, mã hóa/giải mã AMF3, xử lý phản hồi nén hoặc nhiều phần, callback, push và đồng bộ giờ. `NetworkUtil.lua` có kiểm tra timeout 25 giây; `ReconnectProxy` là điểm lần theo reconnect. Đối chiếu API ở Lua chỉ xác nhận phần interface nhìn thấy trong client. Các yêu cầu phía handshake, SDK và dịch vụ cần bằng chứng hợp lệ theo từng luồng. [Network.lua](../../GameAssets/assets/scripts/system/Network.lua) · [NetworkUtil.lua](../../GameAssets/assets/scripts/system/NetworkUtil.lua) · [Danh mục RPC tĩnh](../../GameAssets/reports/audit_1.4.4199_2026-12-16/rpc_bindings.csv)
- `LoginProxy` và `CreateUserProxy` gửi yêu cầu và chuyển màn theo phản hồi. Đây là dấu vết phía client, chưa cung cấp triển khai xác thực, dữ liệu nhân vật, kinh tế, sự kiện, guild hoặc dịch vụ đa người chơi phía server. Không lấy thông tin đăng nhập, token hoặc dữ liệu người chơi cho audit. [LoginProxy](../../GameAssets/assets/scripts/game/modules/login/LoginProxy.lua#L974) · [CreateUserProxy](../../GameAssets/assets/scripts/game/modules/createUser/CreateUserProxy.lua#L57)
- Offline Dev dùng cầu nối Java/Lua và lưu hồ sơ trên Android. Server C# hiện cung cấp HTTP/JSON cho bản preview; không có ca thử nào chứng minh APK gốc hay Dev 06 sử dụng được server này. Đường dẫn `127.0.0.1` phía khách Android cũng cần được xác nhận qua đường dẫn phát triển được phép trên MSI.

## Mức tái sử dụng

Tái sử dụng **bản phát triển Cocos/Lua đã có**, theo phạm vi quyền của từng thành phần. Có thể dùng nó làm mẫu thử cho cùng layout, animation, font và đường dẫn tài nguyên. Chưa thấy cây C/C++ đầy đủ để build lại engine hoặc source đầy đủ của SDK/native glue. Build Dev hiện dùng dex và thư viện đã biên dịch từ APK nền bên cạnh mã Java/Lua của dự án. Giữ APK gốc làm bản tham chiếu. Bước tích hợp cần một bản Dev riêng được duyệt quyền và chạy thử với một API local nhỏ trước khi triển khai gameplay. Tránh thay cơ chế xác thực của APK phát hành hoặc giả lập dịch vụ nhà cung cấp. [Build Dev](../../GameAssets/TranKyLoanThe/client/offline-native/build.py) · [Kết quả rà dự án](EXISTING_PROJECT_REVIEW.md)
