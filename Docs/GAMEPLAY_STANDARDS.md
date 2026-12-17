# Tiêu chuẩn gameplay, dữ liệu và vòng đời người chơi

Áp dụng [AGENTS.md](../AGENTS.md), [TARGET_STRUCTURE.md](TARGET_STRUCTURE.md) và [Goal hiện hành](Goals/README.md). Baseline được phép 1.4.4199. Các ví dụ dưới đây cần bằng chứng đúng phiên bản.

## Phạm vi chuyên môn

- **Track A · Playable Gameplay** mở sớm vòng lặp Account/Character → tân thủ → Campaign/Battle → Reward/EXP/Level → Feature Unlock → Recruitment/Inventory/Equipment/Formation. Mỗi bước chỉ được coi là hoạt động khi Client, Server và SQLite dùng dữ liệu authoritative đã xác minh.
- **Track B · Full Client Restoration** tiếp tục khôi phục toàn bộ cây UI/HUD, menu, popup, điều hướng, trạng thái khóa/mở, assets, animation và Việt hóa theo Lua/config/BASE được phép. UI_READY được theo dõi riêng với LOGIC_READY và INTEGRATED.
- **Track C · Shared Foundations** phát triển Config/SQLite, Asset Manifest, Resource Mapping, Attribute/Combat Power, Progression/Unlock, Battle Engine, Android Bridge, build, migration và regression theo dependency.
- Chỉ thực hiện phần thuộc Goal chủ dự án đã kích hoạt. Không tự mở các track hoặc Goal khác khi có blocker.

## 1. Nền tảng nghiệp vụ

- Hoàn thiện Character, Economy, Inventory, Hero, Formation, Equipment, Progression, Recruitment, Battle, Campaign và các module còn lại trong TASKS.md/FEATURE_MATRIX.csv (Dungeon, Shop, Mission, Achievement, Activity, VIP, Mail, Guild, Arena, Ranking và các hệ thống được xác minh). Ưu tiên vòng lặp sử dụng thật, dependency chung và phần có thể kiểm chứng. Không để hàng loạt module PARTIAL kéo dài vô ích.
- Hoàn thiện nhân vật chính, cấp/EXP, phẩm chất, tăng trưởng, tướng sở hữu, trang bị, đội hình, ô chiến đấu, trợ trận, duyên, tiến cấp, cường hóa, tinh luyện, thiên phú, thức tỉnh, kỹ năng, buff, hợp kích và các hệ thống bổ trợ thực sự có trong baseline. Không lẫn template, instance và vị trí đội hình/ô chiến đấu.
- Server kiểm ownership, điều kiện sử dụng, số dư, trạng thái, revision, transaction, idempotency/retry, rollback và biên nhận. Không tin kết quả, thuộc tính, số dư hay phần thưởng do client khai báo. Chỉ cập nhật UI như thành công sau xác nhận server.
- Mỗi tính năng phải có vòng đời: khởi tạo → truy cập → điều kiện → thao tác → xử lý → hiển thị → lưu → đóng/mở lại → khôi phục → lỗi. Chủ động tìm cả chi tiết nhỏ không được liệt kê: thời gian hồi, reset ngày, bộ đếm, cài đặt, thông báo, chấm đỏ, popup, điều hướng, âm thanh và phản hồi khi thất bại.

## 2. Account, Authentication, Session và Persistence

- Sau khi đăng nhập thành công, tự khôi phục tài khoản trên thiết bị khi vào lại. Back về màn hình máy chủ vẫn giữ phiên. Đăng xuất hoặc Đổi tài khoản phải xóa mã lưu cục bộ và thu hồi phiên trên máy chủ khi có kết nối. Khi mất mạng, giữ mã để thử lại và không hiển thị hồ sơ chưa được xác thực.

- Kiểm đăng ký, đăng nhập, ghi nhớ tài khoản, chọn máy chủ, tạo nhân vật mới, tải nhân vật cũ, khôi phục phiên, đăng xuất, đổi tài khoản, hết hạn phiên, kết nối lại theo hành vi baseline đã xác minh. Phân biệt tài khoản mới/cũ và trạng thái phiên hợp lệ/hết hạn/thu hồi; xử lý mất mạng, sai thông tin, restart, tắt ứng dụng đột ngột.
- Lưu thông tin xác thực an toàn: không plaintext password, không log token/bí mật; dùng cơ chế lưu phiên phù hợp và thu hồi/xóa cache liên quan khi đăng xuất/đổi tài khoản. Không lẫn dữ liệu giữa hai tài khoản. Không tự đặt chính sách đăng nhập nhiều thiết bị nếu chưa xác minh.
- Kiểm tra trạng thái thật của nhân vật, tiền, EXP, level, chỉ số, lực chiến, tướng, item, trang bị, đội hình, tiến độ, nhiệm vụ, phần thưởng, bộ đếm và ngoại hình sau đăng nhập lại/restart server. Không để trạng thái chỉ tồn tại ở RAM hoặc client nếu phải lưu.

## 3. Attribute Engine và Combat Power

- Duy trì một hệ thống tính toán authoritative trên C# dùng chung cho nhân vật chính, tướng, trang bị, đội hình, trợ trận, duyên, kỹ năng, buff, skin và battle. Tận dụng Catalog, Repository, Service và Battle Engine hiện có, không tạo implementation song song.
- Xác minh tất cả nguồn thuộc tính thực tế: base, growth, cấp, tiến cấp, cộng cố định/phần trăm/có điều kiện, cộng dồn, thứ tự tính, làm tròn, giới hạn, hiệu ứng chiến đấu, chỉ số cuối cùng và hệ số lực chiến. Phân biệt chỉ số nền, chỉ số tạm thời và chỉ số hiển thị; không coi lực chiến một phần là toàn phần.
- Khi thay đổi một nguồn (level, item, trang bị, tướng, đội hình, duyên, skin...), cập nhật các chỉ số và lực chiến bị ảnh hưởng, dữ liệu lưu nhất quán và UI/HUD liên quan. Đội hình, chi tiết tướng, sảnh và battle phải sử dụng cùng nguồn đã xác minh. Không hardcode hoặc bịa hệ số khi thiếu dữ liệu; hiển thị trạng thái chưa biết phù hợp.
- Battle Engine độc lập kiểm thử được, tiến tới mô phỏng lượt, skill, buff, damage, outcome và replay bằng dữ liệu đã xác minh. Server quyết định kết quả; không dựa vào shortcut, kết quả do client báo hoặc dữ liệu fixture để khẳng định đúng game gốc.

## 4. Item, Equipment, Skin và hệ thống bổ trợ

- Đối chiếu ItemFactory, BagData, Item Reader/Proxy và config được phép để phân loại đầy đủ item theo template ID, loại túi, tác dụng, đối tượng, nguồn nhận, điều kiện và giới hạn. Phân biệt dùng trực tiếp, tiêu hao qua nghiệp vụ, trang bị, bán, ghép, phân giải, đổi thưởng, nâng cấp và mở quyền sở hữu.
- Nghiên cứu hồi tài nguyên, EXP, tiền, lượt chơi, rương cố định/tự chọn/ngẫu nhiên, nguyên liệu, vật phẩm có thời hạn, giới hạn ngày, buff, tăng thuộc tính vĩnh viễn/tạm thời/có điều kiện nếu có. Kiểm số lượng, sức chứa, lô/hạn, chi phí và thưởng trong cùng transaction; không suy ra hiệu ứng chỉ từ ID hoặc tên bảng.
- Nghiên cứu Skin, Thời Trang, Ảo Hình/Ảo Hóa, Biến Thân, biến thể tướng, vũ khí thời trang, danh hiệu, khung avatar, hiệu ứng, Cẩm Nang, Binh Phù, Binh Thư, Hồn Thạch, Thần Binh, Quan Kỵ, Hồn Ngọc, Phụ Thân, Trân Phẩm, Bồi Dưỡng, Hợp Kích, Luyện Thể, Giác Tỉnh, Đột Phá, Điển Tàng và các hệ thống phẩm chất nâng cao thực sự tồn tại.
- Phân biệt item mở khóa/tiêu hao, quyền sở hữu, trạng thái mặc/kích hoạt, biến thể template và trạng thái biến thân. Kiểm hiệu lực/thời hạn, điều kiện hiển thị và bonus khi sở hữu so với khi mặc; không mặc định skin có hoặc không tăng lực chiến. Liên kết resource key, model, icon, animation, thuộc tính và battle; lưu đúng sau restart.
- Tái sử dụng `ITEM_MASTER_CATALOG.csv`, `ITEM_EFFECTS.md`, `ATTRIBUTE_SOURCES.md`, `ITEM_IMPLEMENTATION_GAPS.md`, `APPEARANCE_SYSTEMS.md` trong thư mục nghiên cứu nếu có và đã xác minh. Nếu chưa có, ghi yêu cầu nghiên cứu cụ thể khi cần, không buộc audit lại tất cả trước khi tiếp tục.

## 5. Level, Progression, Feature Unlock và quan hệ phụ thuộc

- Hoàn thiện EXP, bảng tăng trưởng, cap, EXP dư, thưởng lên cấp và tiến trình. Phân biệt level nhân vật chính, tướng, trang bị, VIP và hệ thống bổ trợ. Dùng function_node, function_button, reader, proxy/controller gốc và config đã xác minh; không hardcode ngưỡng tại từng màn hình.
- Một cơ chế Progression/Feature Unlock dùng chung: xét cấp, tiến độ ải, nhiệm vụ, tân thủ, VIP, ngày server, sự kiện, tính năng tiên quyết và điều kiện thực sự có trong baseline. Kiểm cả dependency trực tiếp/gián tiếp. Server xác thực trước mỗi nghiệp vụ, không dựa vào ẩn nút.
- Khi thay đổi cấp/EXP/ải/nhiệm vụ/trạng thái, đánh giá lại các quyền liên quan và đồng bộ menu, HUD, tab, popup, chấm đỏ, hướng dẫn, giao dịch ngay nếu baseline không cần restart. Bảo toàn trạng thái sau mất mạng/đăng xuất/restart.
- Phân biệt điều kiện hiển thị, mở khóa, thao tác và trạng thái backend. Chưa đủ điều kiện phải ẩn hoặc hiển thị khóa đúng baseline; không show hết menu; không che giấu phần backend chưa xong bằng cách tự ẩn chức năng đáng lẽ phải có. Chi tiết tương tác và layout xem CLIENT_STANDARDS.md.

## 6. Data-driven, database và bàn giao

- Tách Game Config DB (template/rule/resource mapping/revision), Player DB (account/session/instance/state/receipt) và cấu hình vận hành. Một nguồn authoritative cho mỗi catalog; tách baseline/authored/fixture; không nhân bản template trong record sở hữu.
- Dùng lại content_templates, schema và tooling hiện có; nhập/xuất JSON, CSV hoặc SQL giới hạn theo schema khi phù hợp. Kiểm ID, kiểu, quan hệ, revision, resource và compatibility trước khi nhập. Hỗ trợ seed, migration, backup, restore, rollback; không ghi đè DB thật.
- Thêm tướng, item, trang bị, skin và nội dung khác bằng config, resource mapping và cơ chế đã hỗ trợ; nếu cần mechanic mới, triển khai logic dùng lại thay vì hardcode từng ID. Giữ ví dụ thêm item/tướng/trang bị; không tạo bảng/công cụ trùng hoặc yêu cầu GM đồ họa không cần thiết.
- Build sạch, khởi tạo DB mới, phục hồi/rollback trên môi trường thử; đồng bộ client/server/catalog revision. Theo TARGET_STRUCTURE.md và Master Goal về release, endpoint, checksum, binary/schema, dependencies và cấu hình chỉnh sửa được. Không dùng fixture/research tạm trong release.

## 7. Nghiệm thu gameplay

- Tài khoản thử cấp 1 mới tạo, đang phát triển và cấp cao. Kiểm hành trình tự nhiên: đăng ký → đăng nhập → tạo nhân vật → tân thủ → đi ải → EXP → lên cấp → mở khóa → thao tác → lưu → vào lại. Không chỉ test tài khoản mở sẵn mọi hệ thống.
- Kiểm trước/đúng/sau ngưỡng mở; đủ level nhưng chưa vượt ải, đủ ải nhưng thiếu điều kiện khác; không cấp quyền nhầm. Kiểm mặc/tháo trang bị, tăng cấp, đổi tướng/đội hình, thuộc tính, lực chiến, item tiêu hao, battle và giao dịch liên quan. Kiểm lỗi, retry và restart.
- Fixture chỉ dùng tạo trạng thái kiểm soát, ghi rõ nguồn và giới hạn. Khi thiếu công thức/định mức, ghi blocker, tiếp tục phần độc lập. Không nâng trạng thái toàn phần nếu chưa chứng minh Client → Server → SQLite → UI/HUD và dữ liệu được lưu/khôi phục. Đọc MSI_TESTING.md trước khi kiểm native.
