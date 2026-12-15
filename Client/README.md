# Cocos/Lua Local Dev

Dev 03 dùng cùng package thử `vn.trankyloan.the.localdev`, layout, đồ họa gốc đã có, engine Cocos/Lua và adapter Android HTTP/JSON. Lua ở `src/Lua`, Java/manifest ở `src/Android`, XML policy mạng ở `Config`. `Tooling/build.py` lấy APK nền, Lua và resource theo [manifest](../Resources/sources.json).

```powershell
./Scripts/BuildClient.ps1 -Destination Build/Dev-Local.apk
```

Endpoint mặc định lấy từ `Config/Development.json`. Script build chỉ tạo APK. Cài và mở MSI là thao tác riêng. Localhost dùng ADB reverse tương ứng với cổng trong APK. Khi build bản LAN, dùng `-ServerUrl https://<IPv4-riêng>:<cổng>` và `-ServerCa <CA-public.pem>` nếu server dùng CA nội bộ. Android giữ xác minh TLS. Host LAN chạy bằng `RunServer.ps1 -LanIp <IPv4-riêng> -Port <cổng> -CertificatePath <server.pfx>`.

Khóa ký nằm trong môi trường Android build cục bộ. Cung cấp mật khẩu khóa dưới biến `TRANKY_DEV_KEYSTORE_PASSWORD` trước khi build.

Có thể kiểm nội dung APK bằng `-Unsigned` khi môi trường thiếu khóa ký. APK dạng này chỉ dùng để kiểm đóng gói. Công cụ `Tools/verify_gameplay_formation.py` dùng LuaJIT qua Lupa để kiểm callback đội hình của APK và so khớp layout với dữ liệu nền.

```powershell
./Scripts/BuildClient.ps1 -Destination Build/Dev-UI-Preview.apk -UiPreviewReport Build/UI-Preview-Report
```

Bản UI Preview có ID riêng, bootstrap Cocos tĩnh và bỏ quyền mạng. Xem phạm vi layout và mức xác minh trong [IX.5](../Docs/UI_READINESS.md).

Giao diện đổi tên tiếp tục dùng panel gốc `UI_head_changeName`. Bản build mới chuyển lệnh xác nhận tới C# và sử dụng snapshot sau ghi. Xem mức kiểm chứng của bản mới trong [TASKS.md](../TASKS.md).
