# Quy trình MSI App Player — Dev và Baseline

Phạm vi quyền được quy định tại [AGENTS.md](../AGENTS.md), không tự mở rộng. Tài liệu này hướng dẫn thực thi và bằng chứng nghiệm thu; quyền hệ thống/công cụ vẫn phụ thuộc môi trường Codex thực tế.

## Xác định phiên bản theo Goal chính

Theo [mục 2 và 12](Goals/GOAL_TranKyLoanThe.md), phiên chính chủ động xác minh serial, package, activity foreground và mở/chuyển đúng BASE và DEV. Ghi riêng app/build, hash APK, Lua gói, manifest cập nhật đã nạp, nguồn và thời điểm. Chưa có bằng chứng Hot Update thì chỉ đối chiếu phần đóng gói. Dùng tài khoản và DB kiểm thử riêng trên DEV. BASE chỉ xem và điều hướng không đổi dữ liệu, không gọi trực tiếp API/RPC chính thức.

## 1. Phân biệt môi trường và quyền

| Môi trường | Được thực hiện | Không được thực hiện |
|---|---|---|
| DEV | Chủ động build/ký APK Dev bằng khóa hợp lệ hiện có, cài/cập nhật, mở/đóng/restart, ADB, chụp ảnh/ghi hình/logcat, tap/swipe/nhập liệu, toàn bộ gameplay thử với server/tài khoản/DB riêng | Chạm DB thật, dùng tài khoản thật, kết nối server game chính thức, triển khai host chính khi chưa có phép |
| BASE | Quan sát/chụp ảnh khi được phép; tự chuyển tab, xem thông tin, mở/đóng menu, cuộn danh sách và điều hướng không làm đổi dữ liệu | Cài đè/gỡ/sửa game, xóa dữ liệu, giao dịch, tiêu hao, nhận thưởng, đổi trạng thái tài khoản hoặc tự động chơi. Gameplay làm đổi trạng thái cần quyền riêng cho môi trường thử phù hợp |

- Không reset emulator, thay OS, registry, firewall, security, ứng dụng khác hoặc dữ liệu cá nhân. Không tự kết nối server chính thức. Khi mở BASE để tham chiếu, chỉ sử dụng trạng thái được phép quan sát; tránh hành động có thể phát sinh thay đổi ngoài phạm vi. Không lấy dữ liệu đăng nhập/phiên hoặc bí mật từ BASE.
- Trước thao tác, xác định rõ `adb devices -l`, ADB serial, package name, role BASE/DEV và phiên bản. Dùng target serial rõ ràng cho từng lệnh; không đoán từ thứ tự cửa sổ. Kiểm đúng package trước cài/khởi chạy; nếu trùng hoặc mơ hồ thì dừng thao tác có nguy cơ nhầm và ghi blocker. Một agent điều khiển mỗi instance tại một thời điểm.
- Kiểm DEV dùng endpoint host thử, tài khoản/DB thử riêng, đúng commit, APK signature/fingerprint, binary/schema/catalog revision. Giữ bản cũ có thể khôi phục. Không ký/phát hành gói fixture như release thật. Không gửi khóa ký qua chat/log/repo.
- Quyền ký Dev và MSI Dev thường trực thay thế các yêu cầu phê duyệt cũ APK-01/MSI-01 trong phạm vi đã cấp. Cập nhật PENDING_USER_ACTIONS theo kết quả, không đánh dấu hoàn thành chỉ vì có quyền. HOST-01/migration thật vẫn cần phép riêng. Nếu người dùng đang dùng MSI hoặc thao tác có thể ảnh hưởng môi trường ngoài Dev, tạm hoãn và làm việc độc lập.

## 2. Tự chủ điều hướng và khám phá màn hình

- Cập nhật tại chỗ bằng `install -r` trên đúng package thử sau khi đối chiếu chứng thư, endpoint, phiên bản và dữ liệu cần giữ. Không tạo thêm package cho mỗi lần build. Không gỡ app để xử lý lỗi khác chứng thư. Giữ SHA-256 đã cài và bằng chứng kiểm thử, bỏ tệp trung gian tái tạo được sau khi kiểm.
- Trên bản đã hỗ trợ ghi nhớ, kiểm đăng nhập một lần, đóng tiến trình, mở lại, vào đúng nhân vật, Đổi tài khoản và đăng xuất trong Thiết lập. Kiểm phiên bị thu hồi và lỗi mạng riêng. Chỉ lưu mã trạng thái, không chụp thông tin đăng nhập hoặc ghi bí mật vào log.

- Sau nhóm thay đổi gameplay/UI/HUD/assets/unlock/tích hợp, chọn bản Dev đúng revision, build/ký/cài nếu cần, mở game và tự thao tác. Không chờ người dùng bấm hộ/chuyển tab/chụp ảnh từng màn hình.
- Chu trình: quan sát screenshot → xác định màn hình/trạng thái và nút → tap/swipe/Back/mở tab hoặc popup → chụp ảnh mới → xác nhận chuyển đúng màn hình → tiếp tục. Kiểm toàn bộ tab chính/phụ, menu ẩn, menu mở rộng, scroll, danh sách, chi tiết và luồng liên kết phù hợp. Không bấm tọa độ cũ một cách mù quáng khi bố cục thay đổi.
- Có thể dùng ADB screencap, ghi hình, input, logcat và công cụ điều khiển hiện có. Không giả định UI hierarchy đầy đủ với Cocos; dùng ảnh thật và xác minh kết quả. Nếu không nhận diện được thiết bị/ảnh hoặc công cụ bị giới hạn, ghi blocker; không giả vờ đã chạy MSI.
- Khi BASE/DEV có thể chạy đồng thời, đối chiếu từng màn hình ở cùng độ phân giải, DPI/tỷ lệ và trạng thái nhân vật, cấp, tiến độ, tướng, menu. Nếu không khớp trạng thái thì ghi khác biệt và không kết luận lỗi chỉ từ ảnh. So sánh ảnh, Lua/layout/config và hành vi được phép; BASE chỉ tham chiếu, mọi sửa đổi thực hiện trên DEV.
- Ghi nhận màn hình đã khám phá và thiếu sót trong FEATURE_MATRIX.csv/TASKS.md. Main phân công Subagents phân tích ảnh, Lua, assets hoặc gameplay song song, không cùng tranh điều khiển một instance. Sau khi sửa, build/mở lại DEV, xác minh rồi chuyển nhóm màn hình tiếp theo.

## 3. Kiểm thử end-to-end và hành trình người chơi

- Duy trì tài khoản thử cấp 1 mới, đang phát triển và cấp cao. Chơi tự nhiên từ tạo tài khoản/nhân vật, tân thủ, sảnh, ải, EXP, lên cấp và unlock; không chỉ tạo nhân vật max level để thử menu. Fixture kiểm soát trạng thái chỉ là bằng chứng thử nghiệm, không chứng minh công thức baseline.
- Kiểm trước/đúng/sau mốc mở khóa, cả cấp và ải/nhiệm vụ/điều kiện phụ. Kiểm UI ẩn/khóa/mở, menu thu gọn, chấm đỏ, hướng dẫn, điều hướng và server từ chối thao tác trái điều kiện. Kiểm cập nhật khi điều kiện đổi mà không restart nếu baseline không yêu cầu.
- Kiểm đăng nhập, chọn/tải nhân vật, đổi tài khoản, đóng mở game, mất mạng, restart server, lưu và khôi phục. Kiểm túi, item dùng/tiêu hao, trang bị, tăng cấp, tướng, chỉ số/lực chiến, đội hình, skill, battle và các nghiệp vụ đang triển khai. Đối chiếu số dư, trạng thái, ownership, revision, biên nhận và SQLite sau thao tác và restart.
- Kiểm UI/HUD theo CLIENT_STANDARDS.md: layout, nút chồng lấn, vùng bấm, scale, font/dấu Việt, icon, texture, model, animation, hiệu ứng, âm thanh. Kiểm độ phân giải/tỷ lệ phù hợp khi sửa adaptation.

## 4. Bằng chứng, hiệu quả và tiêu chí nghiệm thu

- Chu trình sửa → build → cài/mở → thao tác → quan sát → log → sửa → kiểm lại. Tái sử dụng host/APK nếu đúng đầu vào và revision; gom nhóm thay đổi, không build lại cho mỗi dòng code. Chạy test trọng tâm và regression khi checkpoint lớn.
- Lưu screenshot trước/sau lỗi quan trọng, trạng thái nhân vật, màn hình/điều kiện, commit/APK/catalog revision, logcat/server log và kết quả DB thử liên quan ở vị trí bằng chứng cục bộ hiện có. Không lưu thông tin nhạy cảm hoặc push ảnh/tài nguyên/dữ liệu không được phép.
- Nghiệm thu một tính năng theo phạm vi: đúng logic, điều kiện unlock, dependency, UI/HUD trạng thái đúng, show/hide và menu động đúng, layout/spacing/scale không lỗi, hitbox/callback đúng, texture/animation/hiệu ứng nếu áp dụng, Client–Server–SQLite nhất quán, lưu/khôi phục và có bằng chứng native. Không còn lỗi nghiêm trọng ảnh hưởng luồng tương ứng.
- CRC/checksum, cấu trúc APK, unit test, widget mock, LuaJIT hoặc HTTP riêng lẻ không thay thế native. Phân biệt UI_PACKAGED, UI_READY, LOGIC_READY, INTEGRATED và COMPLETED theo quy ước hiện có; thiếu dữ liệu/bằng chứng giữ PARTIAL hoặc trạng thái phù hợp. Không nâng trạng thái chỉ vì có ảnh màn hình.
- Mỗi checkpoint báo ngắn: người chơi làm thêm được gì, lỗi thực tế đã sửa, màn hình đã kiểm, build/test, vị trí ảnh/log, commit, blocker và task kế tiếp. Nếu gặp blocker, lưu bước tiếp tục, chuyển việc độc lập rồi quay lại khi điều kiện thay đổi.
