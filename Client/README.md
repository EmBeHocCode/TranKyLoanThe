# Cocos/Lua Local Dev

Dev 03 dùng cùng package thử `vn.trankyloan.the.localdev`, layout, đồ họa gốc đã có, engine Cocos/Lua và adapter Android HTTP/JSON. Lua ở `src/Lua`, Java/manifest ở `src/Android`, XML policy mạng ở `Config`. `Tooling/build.py` lấy APK nền, Lua và resource theo [manifest](../Resources/sources.json).

```powershell
./Scripts/BuildClient.ps1 -Destination Build/Dev-Local.apk
```

Endpoint mặc định lấy từ `Config/Development.json`. Script build chỉ tạo APK. Cài và mở MSI là thao tác riêng. Localhost dùng ADB reverse tương ứng với cổng trong APK. Khi build bản LAN, dùng `-ServerUrl https://<IPv4-riêng>:<cổng>` và `-ServerCa <CA-public.pem>` nếu server dùng CA nội bộ. Android giữ xác minh TLS. Host LAN chạy bằng `RunServer.ps1 -LanIp <IPv4-riêng> -Port <cổng> -CertificatePath <server.pfx>`.

Khóa ký nằm trong môi trường Android build cục bộ. Cung cấp mật khẩu khóa dưới biến `TRANKY_DEV_KEYSTORE_PASSWORD` trước khi build.

## Cập nhật dữ liệu cho Dev

Nguồn SDK mặc định là `%LOCALAPPDATA%/TranKyLoanThe/android-build`, có thể đặt `TRANKY_ANDROID_BUILD` để chọn thư mục khác chứa platform-35 và build-tools-35. Cần Java và javac trên PATH. Ví dụ dưới đây dùng PowerShell 7.4 trên Windows với một thư mục Build mới. Chỉ khởi tạo cặp khóa dữ liệu một lần cho môi trường mới, giữ riêng với khóa ký APK.

```powershell
./Scripts/PublishClientUpdate.ps1 -KeyDirectory Build/DevData/sign -Initialize
./Scripts/BuildClient.ps1 -Destination Build/DevData/dev.apk -ServerUrl http://127.0.0.1:5198 -UpdatePublicKey Build/DevData/sign/client-data.der
./Scripts/PublishClientUpdate.ps1 -KeyDirectory Build/DevData/sign -BaseApk Build/DevData/dev.apk -Bundle Build/DevData/client-data.zip -Sequence 1
```

Truyền cùng ZIP qua `-ClientUpdateBundle Build/DevData/client-data.zip` khi chạy RunServer ở Testing, dùng DB thử riêng và cổng trùng APK. Tạo manifest cả khi không có thay đổi. Khi phát hành tiếp, tăng Sequence trên chính APK nền và cùng ZIP. Công cụ thay ZIP nguyên tử. Lúc khởi động, client kiểm chữ ký, phiên bản và hash, dùng lại file hợp lệ, tải phần còn thiếu trước khi cho đăng nhập. Gói gồm Lua cấp gốc, vi_VN và tài nguyên hỗ trợ ở Resources/Local/res. Java, thư viện, bootstrap và thay đổi ngoài phạm vi này cần APK mới cùng chữ ký, cùng package và manifest tương ứng. Giữ cặp APK và ZIP cũ để đối chiếu. Khi cần quay lại nội dung cũ trên cùng nền, phát hành lại nội dung đó với số thứ tự cao hơn.

Tùy chọn `-IsolatedQA` chỉ dùng cho package kiểm thử hiện có `vn.trankyloan.the.localdev.qa` trên loopback. Đây là cùng mã gameplay. Khi cập nhật phải giữ đúng khóa ký của package đã chọn. Không dùng chế độ này cho release, gói nội dung hay preview.

Client ghi nhớ đăng nhập cần host có API `/api/sessions/device` và `/api/sessions/resume`. Sau lần đăng nhập đầu, Android Keystore bảo vệ mã thiết bị theo package và endpoint. Khi mở lại, chờ server xác nhận rồi bấm **Vào Game**. Nếu mất kết nối, bấm **Đăng nhập** với hai ô trống để thử lại. **Đổi tài khoản** hoặc **Đăng xuất** xóa mã đã lưu. Mã bị thu hồi hoặc không đọc được sẽ yêu cầu đăng nhập lại.

Có thể kiểm nội dung APK bằng `-Unsigned` khi môi trường thiếu khóa ký. APK dạng này chỉ dùng để kiểm đóng gói. Công cụ `Tools/verify_gameplay_formation.py` dùng LuaJIT qua Lupa để kiểm callback đội hình của APK và so khớp layout với dữ liệu nền.

```powershell
./Scripts/BuildClient.ps1 -Destination Build/Dev-UI-Preview.apk -UiPreviewReport Build/UI-Preview-Report
```

Bản UI Preview có ID riêng, bootstrap Cocos tĩnh và bỏ quyền mạng. Xem phạm vi layout và mức xác minh trong [IX.5](../Docs/UI_READINESS.md).

Giao diện đổi tên tiếp tục dùng panel gốc `UI_head_changeName`. Bản build mới chuyển lệnh xác nhận tới C# và sử dụng snapshot sau ghi. Xem mức kiểm chứng của bản mới trong [TASKS.md](../TASKS.md).
