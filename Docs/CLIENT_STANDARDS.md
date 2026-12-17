# Tiêu chuẩn Client Cocos/Lua, UI/HUD, tài nguyên và Việt hóa

Áp dụng cùng [AGENTS.md](../AGENTS.md), [GAMEPLAY_STANDARDS.md](GAMEPLAY_STANDARDS.md), [TARGET_STRUCTURE.md](TARGET_STRUCTURE.md) và [MSI_TESTING.md](MSI_TESTING.md). Baseline 1.4.4199 là chuẩn đối chiếu trong phạm vi được phép. Không thay client chính bằng preview/demo.

## 1. Tái sử dụng Client gốc và đồng bộ dữ liệu

- Tái sử dụng runtime, Lua controller, proxy, adapter, reader, manager, event handler, callback, state machine, điều hướng, layout, HUD, menu, animation và loader nguyên bản. Trước tích hợp, truy vết vòng đời init, load, refresh, show/hide, tương tác, close và dispose. Ưu tiên adapter cung cấp contract từ C# qua Java Bridge thay vì viết lại logic gốc hoặc ghép ảnh và gắn callback thủ công.
- Bảo toàn hành vi theo nhân vật chính, tướng đang chọn, giới tính, phẩm chất, trang bị và tiến trình. Khi đổi tướng, đội hình, trang bị, cấp độ, EXP hoặc unlock, refresh đúng các thành phần phụ thuộc. Quản lý listener, callback, timer, animation và dữ liệu tạm để không trùng sự kiện, cập nhật sai màn hình, hoặc lẫn dữ liệu sau chuyển tài khoản.
- UI/HUD phản ánh snapshot/revision được server xác nhận: cấp, EXP, chỉ số, lực chiến, tiền, thể lực, item, tướng, trang bị, đội hình, nhiệm vụ và tiến trình. Không hardcode/fixture làm dữ liệu thật; phân biệt loading, thiếu dữ liệu, stale revision, chưa mở, lỗi và chưa triển khai. Không tự báo thành công khi server chưa xác nhận. Các màn hình phải dùng chung nguồn Attribute/Combat Power/Progression/Unlock.
- **Track B · Full Client Restoration.** Khôi phục màn hình chức năng gốc và các màn con cho phép xem đồng thời với vòng lặp chơi được và nền tảng server. Mở bằng dữ liệu thật đã xác minh, chặn an toàn đúng thao tác thiếu nghiệp vụ và giải thích tại đó. Nút chỉ dẫn tới thông báo chưa hỗ trợ vẫn là nhánh thiếu. Không cấp thưởng giả, ép hiện hoặc giấu tính năng vì thiếu backend. Track B không chặn Track A hoặc Track C.
- Khám phá từ cả hai phía. Lần từ function_node, function_button, link, Lua controller/proxy, reader, config, database và layout 1.4.4199 sang route thực. Đối chiếu ngược các nhánh chưa có lối vào DEV, menu ẩn và cửa sổ điều kiện với BASE được phép. Một tên file, ảnh hay icon chỉ là đầu mối. Xác minh hàm gọi, điều kiện và đích trước khi nối.
- Theo dõi trong FEATURE_MATRIX.csv theo cây mẹ → menu → tab → danh sách → chi tiết → popup và liên kết chéo. Ghi rõ điểm vào/ra, điều kiện cấp, ải, nhiệm vụ, VIP, tuổi máy chủ, lịch sự kiện hoặc điều kiện đặc biệt khi có, nguồn kiểm chứng và nhánh bị chặn. Không giới hạn ở các mục đã có trong ma trận, ảnh hoặc DEV.

## 2. Trạng thái hiển thị, menu động và điều hướng

- Chỉ hiện những thành phần mà Lua/config gốc cho phép ở trạng thái hiện tại. Phân biệt điều kiện hiển thị, unlock, thao tác, tạm không khả dụng, hoàn thành và backend chưa triển khai. Khi phải ẩn, ẩn cả nhãn, chấm đỏ, hiệu ứng và hitbox; khi phải khóa, giữ đúng icon khóa, điều kiện và phản hồi tương tác.
- Áp dụng cho toàn bộ sảnh, nhân vật chính, Tướng/Đội Hình/Bố Trận/Trợ Trận, Túi, trang bị, skill, chiêu mộ, ải, shop, nhiệm vụ, event, tab phụ, popup và mọi hệ thống bổ trợ. Đặc biệt kiểm các menu dày đặc của Tướng/Đội Hình. Danh sách ví dụ trong GAMEPLAY_STANDARDS.md không giới hạn phạm vi.
- Khôi phục show/hide, expand/collapse, nhóm menu con, tab động, chuyển đổi, popup, scroll, thứ tự và trạng thái mặc định theo Lua. Không mở rộng tất cả mặc định; thu gọn phải thật sự ẩn con và loại vùng tương tác. Giữ animation đóng/mở và hành vi bấm lại, Back, chạm ngoài, đổi tab/tướng/màn hình; không để menu/callback tồn dư.
- Chấm đỏ, tooltip, thông báo, mũi tên tân thủ và nhắc thao tác phải theo dữ liệu/điều kiện gốc và cập nhật khi vật phẩm, phần thưởng, tướng, trang bị, tiến trình đổi. Không bật hàng loạt để trang trí. Kiểm cả chức năng phụ như cài đặt, âm thanh, điều hướng, lỗi thao tác.
- Khi lên cấp, qua ải, hoàn thành nhiệm vụ hoặc đổi điều kiện, nhận trạng thái từ server và cập nhật giao diện/menu liên quan ngay nếu baseline không cần restart. Server vẫn phải kiểm quyền trước giao dịch.

## 3. Bố cục, hitbox và screen adaptation

- Không nghiệm thu chỉ vì hiện đủ nút. Phải đúng composition, chất lượng hình ảnh, tỷ lệ và hành vi baseline. Kiểm parent/hierarchy, anchor, pivot, position, offset, scale, content size, spacing/alignment/padding, clipping, z-order, visible area, hitbox và các cơ chế Cocos design resolution/visibleRect/content scale factor/screen adaptation.
- Không cho nút, tab, icon, menu, popup, chữ/số, HUD chen lấn, trôi vị trí, che nhân vật trái thiết kế, dính/cắt chữ hoặc vượt vùng hiển thị. Vùng bấm phải khớp hình; widget ẩn không được chặn tương tác. Kiểm các trạng thái ẩn/khóa/mở, menu thu gọn/mở rộng, danh sách dài và đổi dữ liệu.
- Giữ layout và cơ chế thích ứng gốc, không hardcode hàng loạt tọa độ/kích thước. Nếu lỗi, truy nguyên layout, controller, trạng thái hiển thị, parent, resource hoặc runtime adaptation rồi sửa nguyên nhân dùng chung. Kiểm các tỷ lệ màn hình/độ phân giải phù hợp khi thay đổi adaptation.
- Kiểm font, cỡ, màu phẩm chất, căn lề, ký tự, khoảng cách dòng; giá trị HP, công, thủ, lực chiến, EXP, số lượng item phải đọc rõ. Không dùng placeholder/ảnh giả hay giao diện đơn giản hóa để đánh dấu hoàn thành.

## 4. Assets, Texture, Atlas, Model và Animation

- Duy trì manifest tập trung bao phủ kho được phép: template ID, resource key, tên, nhóm, path, dimensions, format, hash, revision và dependency. Phân loại logic theo TARGET_STRUCTURE.md, tránh sao chép vật lý thừa hoặc phá đường dẫn Cocos. Giữ nguyên byte và chất lượng tài nguyên gốc; chỉ tạo biến thể riêng khi có lý do kỹ thuật.
- Phân biệt nén, đóng gói, mã hóa, thiếu file/dependency và preview không hỗ trợ. Texture opaque/chưa giải nén không tự động là không render được. Dùng loader Cocos gốc nếu hỗ trợ; không chuyển hàng loạt sang PNG hoặc vượt lớp bảo vệ. Kiểm trực tiếp trên DEV, giữ trạng thái chưa xác minh nếu thiếu bằng chứng.
- Bảo toàn texture/atlas/sprite frame, PLIST/CCZ, model, skeleton, animation, pivot, timeline, alpha, tỷ lệ và liên kết layout/controller. Kiểm thiếu texture, ảnh trắng/đen, sai frame, méo hình, mất hiệu ứng, animation/model lỗi và âm thanh không phát. CRC/checksum và đóng gói không chứng minh render.
- Cơ chế hiển thị dùng chung phải thực sự áp dụng width/height, scale, offset, anchor, crop, aspect fit/fill/stretch, quality frame theo ngữ cảnh (túi, roster, đội hình, trang bị, chi tiết, sảnh, battle, thưởng, shop). Tận dụng cache, lazy loading và disposal gốc. Bảo toàn model/animation/portrait/icon và mapping tương ứng khi thay Skin/Thời Trang/Ảo Hình/biến thể tướng.

## 5. Việt hóa (Vietnamese Localization)

- Việt hóa dần chữ Trung/chưa dịch mà người chơi thấy nếu khả thi: menu, tab, button, HUD, popup, thông báo, tên item/tướng/skill, mô tả, nhiệm vụ, tân thủ và hướng dẫn. Ưu tiên nhãn ngắn, tự nhiên, dễ hiểu, đúng thuật ngữ RPG Tam Quốc; giữ bản dịch Việt đang phù hợp. Không dịch dài gây vỡ UI.
- Dùng localization mechanism hiện có và nguồn tập trung tại `Config/Localization/`; tránh hardcode phân tán. Giữ ID, key, placeholder/format specifier, markup, màu, tham chiếu resource và logic gameplay. Không dịch identifier nội bộ hay làm thay đổi giá trị nghiệp vụ.
- Kiểm Unicode/font/dấu tiếng Việt, wrap, clipping, spacing, alignment và kích thước nút trên MSI. Với chữ đã nhúng trong ảnh/texture, giữ nguyên hình và callback, không chèn nhãn trùng. Ghi nhận phần chưa dịch. Không phá atlas/pivot hoặc chất lượng ảnh để dịch.
- Có thể giao Subagent Việt hóa song song theo module; thống nhất glossary và tránh nhiều người sửa cùng catalog. Không dừng luồng gameplay thiết yếu để dịch hàng loạt. Ghi nhận phần chưa dịch/chưa thể xác minh và nghiệm thu phần đã sửa trong game.

## 6. Nghiệm thu và phát hiện lỗi toàn game

- Kiểm native Cocos bằng DEV trên MSI: toàn bộ tab liên quan, menu phụ, popup, chạm/vuốt/Back, chọn tướng, thay đổi dữ liệu và tiến trình. Đối chiếu Lua/layout/ảnh BASE cùng độ phân giải, tỷ lệ, trạng thái và ngưỡng unlock khi khả thi. Không tương tác vượt quyền BASE.
- Ghi riêng từng nhánh chưa bắt đầu, đang làm, một phần hoặc bị chặn. UI_PACKAGED chỉ xác nhận gói. UI_READY cần kiểm native đúng trạng thái, layout, texture, model, hiệu ứng, animation, âm thanh khi có, chữ Việt, vùng bấm, callback và đường trở lại. LOGIC_READY cần bằng chứng nghiệp vụ độc lập. INTEGRATED cần luồng Client–Server–SQLite đúng dữ liệu và vòng đời tương ứng. Không suy từ một nhánh sang toàn cây hay từ giao diện sang giao dịch.
- Nghiệm thu theo nhóm thay đổi. So sánh BASE và DEV ở điều kiện tương đương khi khả thi, ghi rõ chênh lệch phiên bản, tiến trình và quyền. Khắc phục lỗi trải nghiệm trước các ca kiểm thử mở rộng không chặn luồng.
- Chủ động tìm thiếu sót tương tự ở mọi màn hình dùng cùng cơ chế, không giới hạn ví dụ người dùng. Ghi trong TASKS/FEATURE_MATRIX, lưu ảnh đối chiếu trước/sau lỗi quan trọng, log và kết quả. Nếu chỉ có mock/LuaJIT/CRC/HTTP hoặc thiếu bằng chứng native thì giữ trạng thái tương ứng, không claim UI_READY/INTEGRATED toàn phần.



## Tính đầy đủ và độ chính xác của từng thành phần giao diện

- Không coi một màn hình đã hoàn thiện chỉ vì đã mở được giao diện, hiển thị background, layout và các nút chính.
- Khi triển khai mỗi màn hình, phải đối chiếu từng thành phần nhỏ với Lua, layout, config, tài nguyên và game BASE được phép.
- Kiểm tra đầy đủ icon, nhãn, giá trị số, thuộc tính, mô tả, nguyên liệu, số lượng sở hữu, chi phí, tỷ lệ, thanh tiến trình, trạng thái khóa, chấm đỏ, tooltip, hiệu ứng và animation.
- Kiểm tra tất cả trạng thái của từng widget, bao gồm mặc định, đang chọn, chưa mở khóa, đã mở khóa, đủ nguyên liệu, thiếu nguyên liệu và các trạng thái đặc thù của chức năng.
- Không bỏ sót thành phần động được tạo bởi Lua controller, proxy, adapter hoặc dữ liệu runtime chỉ vì chúng không xuất hiện trực tiếp trong layout.
- Không để trống nội dung, thiếu icon, thiếu thông tin hoặc sử dụng giá trị placeholder vĩnh viễn khi baseline có dữ liệu tương ứng đã xác minh.
- Trong Track B, hoàn thiện tối đa giao diện và hành vi hiển thị bằng dữ liệu đã xác minh. Nếu thiếu backend chuyên sâu, ghi nhận phần còn thiếu và xử lý trạng thái an toàn, không tạo dữ liệu giả. Tiếp tục kiểm native theo nhóm trong khi Track A mở rộng vòng lặp chơi và Track C hoàn thiện nền tảng.
- Chủ động điều hướng trên MSI để kiểm tra từng tab, mục con, popup và trạng thái hiển thị. Đối chiếu trực quan với BASE tại cùng điều kiện tiến trình.
- Subagents phải chịu trách nhiệm về độ hoàn thiện chi tiết của toàn bộ màn hình được giao, không chỉ khôi phục phần giao diện tổng thể.
- Main Agent phải kiểm tra và tích hợp đầy đủ các thành phần trước khi nghiệm thu UI_READY và chuyển sang tính năng mẹ tiếp theo.
- Áp dụng tiêu chuẩn này cho toàn bộ game, không giới hạn ở Tướng Tinh hoặc những màn hình người dùng đã phát hiện lỗi.
