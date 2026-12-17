# GOAL — HOÀN THIỆN TRẬN KÝ LOẠN THẾ

Tiếp tục phát triển Trận Ký Loạn Thế tại `C:/GameRebuild`, repo `https://github.com/EmBeHocCode/TranKyLoanThe`, từ trạng thái thực tế và checkpoint mới nhất. Đây là Goal chính mới, tự chứa phạm vi và tiêu chí hoàn thành; thay các bản Goal và chỉ đạo tiếp nối trước đó về cùng dự án. Bảo lưu source, dữ liệu, thành quả và công việc đang dở. Không khởi động lại dự án.

## 1. Thành phẩm phải bàn giao

Hoàn thiện một game có thể chơi, giữ đầy đủ giao diện và tính năng thuộc phạm vi client gốc đã xác minh; đồng thời bàn giao bộ source sạch, dễ sửa, dễ thêm nội dung, dễ debug và triển khai độc lập. Có bản Dev chơi thử tăng dần trong quá trình phát triển, rồi hoàn tất toàn bộ gameplay và gói phát hành.

Giữ nền tảng: C# .NET 10, Modular Monolith, SQLite tách Game Config DB và Player DB, một client gameplay Cocos/Lua chính, Android Java Bridge hiện có, nghiệp vụ do server quyết định và nội dung cấu hình bằng dữ liệu. Tận dụng runtime, Lua, layout, tài nguyên và cơ chế của client gốc; nối với server hiện có bằng adapter phù hợp. Không thay client chính bằng demo đơn giản hóa, bỏ source đang chạy hoặc chuyển công nghệ chỉ để bắt đầu lại.

## 2. Tiếp nối công việc và xác định baseline

- Đọc source liên quan, `AGENTS.md`, checkpoint cuối `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và báo cáo đã có. Xác định việc đã hoàn thành, việc đang làm và phần còn thiếu từ bằng chứng thực tế; không mặc định bắt đầu lại “Phase 1”.
- Lưu Goal này vào tài liệu Goal chính hiện có; nếu chưa có, dùng `Docs/MASTER_GOAL.md`. Thêm tham chiếu ngắn trong AGENTS và đồng bộ những chỉ dẫn cũ mâu thuẫn với Goal này, nhất là baseline cố định, thứ tự ưu tiên và quyền MSI đã cấp. Không chép toàn bộ Goal vào AGENTS hoặc tạo nhiều bản quản lý trùng nhau.
- Dùng client gốc mới nhất đã xác minh và được phép sử dụng làm chuẩn. Ghi riêng package, app version, APK hash, phiên bản script đóng gói, tài nguyên/Hot Update thực tế, nguồn xuất và thời điểm thu. Nhận diện tương tự bản Dev đang cài và source tạo ra nó. Không khóa mặc định vào `1.4.4199`, Dev 49 hoặc nhãn “mới nhất” không có bằng chứng.
- Chốt một snapshot baseline có nguồn gốc rõ để triển khai nhất quán. Nếu chỉ xác minh được phần đóng gói, ghi giới hạn; không suy ra runtime giống APK hoặc game chưa cập nhật. Bản cập nhật mới được đánh giá theo chênh lệch trước khi nhập, không tự làm mất tiến độ hiện tại.
- Dùng Analyzer, manifest và báo cáo hiện có để tìm thiếu sót. Chỉ nghiên cứu thêm câu hỏi cần cho công việc đang triển khai. Thiếu quyền đọc Hot Update hay thiếu một config chỉ chặn phần phụ thuộc, không chặn cả dự án.
- Phát hiện đầy đủ cây tính năng trong nguồn đã xác minh, kể cả tính năng chưa có trong ảnh, TASKS hoặc ma trận. Phân biệt số module, tệp và bảng dữ liệu với số tính năng hoạt động; không dùng chúng làm phần trăm hoàn thành game.

## 3. Thứ tự triển khai để sớm có game chơi

- Ưu tiên hoàn thiện client, UI/HUD, menu và tương tác cơ bản theo từng cây tính năng. Tiếp tục cây Tướng đang dở nếu checkpoint mới chưa hoàn thành nó; nếu đã xong thì đi tiếp, không làm lại.
- Với một menu mẹ, liệt kê và hoàn thiện mọi mục con, tab, popup, trạng thái và chi tiết UI trước khi mở rộng sang menu mẹ khác. Áp dụng tương tự cho Tướng, Tướng Tinh, Hoạt động và các hệ thống còn lại. Nhánh bị chặn phải có nguyên nhân và điều kiện quay lại cụ thể.
- Định nghĩa hoàn thành UI của cây riêng với hoàn thành toàn bộ nghiệp vụ. Nối backend, dữ liệu và trạng thái cần thiết để UI và thao tác cơ bản hoạt động đúng; để thuật toán cao cấp chưa cần thiết làm tiếp ở lượt sau. Không để một công thức nâng cao giữ toàn bộ UI của game ở trạng thái sơ sài.
- Đồng thời tạo dần vòng chơi thật: đăng nhập/tải nhân vật → đội hình → chiến đấu/đi ải → kết quả và thưởng → EXP/cấp độ → mở tính năng đúng điều kiện → dùng vật phẩm/phát triển tướng → thoát và vào lại còn dữ liệu. Không đợi phủ hết mọi menu mới nối vòng chơi này.
- Giải quyết dependency chung khi cần: tài khoản, kho/tiền, config, chỉ số, unlock, lưu trữ và hợp đồng client–server. Giữ một cách triển khai dùng chung, tránh làm tạm riêng cho từng màn hình.
- Sau khi mở rộng UI và các vòng chơi, tiếp tục hoàn tất gameplay chuyên sâu, mọi nhánh backend còn thiếu, quản lý nội dung, kiến trúc và release. Ưu tiên trước mắt không làm giảm phạm vi cuối cùng.
- Mỗi mốc triển khai phải tạo kết quả người chơi kiểm tra được hoặc giải quyết dependency cụ thể cho kết quả kế tiếp. Không kéo dài bằng kiểm kê tổng thể, sửa tài liệu hoặc chạy lại test không liên quan.

## 4. Client gốc, loading và toàn bộ UI/HUD

- Tái sử dụng controller/proxy/reader/manager, layout, event, callback, điều hướng, animation, âm thanh và resource loader gốc khi phù hợp. Kiểm chứng khả năng tích hợp theo từng cụm; xác định dependency và contract dữ liệu thay vì dựng lại thủ công mọi màn hình.
- Hoàn thiện luồng boot, logo/loading, kiểm phiên bản, kiểm hoặc tải tài nguyên, cập nhật, đăng nhập, chọn server, tạo/tải nhân vật, vào sảnh và chuyển scene theo baseline đã xác minh. Khi bản riêng cần dịch vụ cập nhật, dùng dịch vụ/manifest của dự án. Tiến độ, lỗi, retry, tiếp tục tải và vào lại phải phản ánh công việc thực; không dùng thanh loading giả để che lỗi.
- Rà đủ menu mẹ/con, tab, danh sách, scroll, tooltip, popup, xác nhận, nguồn vật phẩm, icon, nhãn, số lượng, khung phẩm chất, mô tả, chấm đỏ, hướng dẫn tân thủ, hiệu ứng và âm thanh. Ảnh người dùng là bằng chứng bổ sung, không phải giới hạn phạm vi.
- Giữ đúng bố cục, hierarchy, anchor/pivot, offset, scale, clipping, z-order, khoảng cách và hitbox. Kiểm theo độ phân giải/tỷ lệ màn hình cần hỗ trợ. HUD và nút menu không chồng lấn, cắt chữ hoặc che thao tác; sửa nguyên nhân chung thay vì vá tọa độ tùy tiện.
- Hỗ trợ đúng mở/thu gọn menu, Back, đóng popup, đổi tab/tướng, cập nhật dữ liệu và quay lại màn hình. Phần ẩn phải ẩn cả nhãn, hiệu ứng và hitbox. Xử lý vòng đời load/show/hide/close/dispose để không nhân đôi listener, timer, request hoặc giữ dữ liệu cũ.
- Giữ màn hình thuộc baseline khi đủ điều kiện xuất hiện, kể cả backend còn thiếu. Ghi rõ thao tác chưa triển khai và phản hồi trung thực; không báo thành công giả hoặc ẩn màn hình chỉ để che việc chưa làm.

## 5. Level, tiến độ và mở khóa tính năng

- Dùng một hệ thống progression/unlock chung, đọc điều kiện đã xác minh từ config và logic gốc. Xét level, ải, nhiệm vụ, hướng dẫn, dependency, thời gian/sự kiện và điều kiện liên quan nếu hệ thống đó có.
- Phân biệt cấp nhân vật chính, cấp tướng, trang bị và VIP; xử lý EXP dư, giới hạn cấp và thưởng lên cấp theo quy tắc được xác minh.
- Phân biệt trạng thái: phải ẩn, hiện nhưng khóa, đã mở, được thao tác và chưa có backend. Không mở tất cả menu ở cấp thấp. Server vẫn kiểm điều kiện khi nhận thao tác.
- Khi lên cấp, vượt ải, nhận quyền hoặc đổi trạng thái, cập nhật nhất quán HUD, menu mẹ/con, tab, đội hình, shop, chấm đỏ và thông báo. Cùng một điều kiện không được cho kết quả khác nhau giữa các màn hình.
- Kiểm trước/đúng/sau ngưỡng, đủ cấp nhưng chưa qua ải, và thoát/vào lại. Fixture chỉ phục vụ kiểm thử riêng; không dùng mở khóa hàng loạt trên tài khoản thật để coi là đã nghiệm thu.

## 6. Toàn bộ gameplay và vòng đời tài khoản

- Hoàn thiện đăng ký/đăng nhập phù hợp với hệ thống riêng, ghi nhớ tài khoản an toàn, chọn server, tạo/tải nhân vật, khôi phục phiên, đăng xuất, đổi tài khoản, phiên hết hạn và mất mạng/kết nối lại. Không lưu mật khẩu dạng rõ hoặc ghi token vào log. Hai tài khoản không được lẫn trạng thái.
- Dữ liệu phải lưu thật và giữ đúng sau đóng/mở ứng dụng, bị Android thu hồi tiến trình, đăng nhập lại và restart server: tiền, EXP/cấp, nhân vật chính, tướng, vật phẩm, trang bị, đội hình, tiến độ, nhiệm vụ, thưởng và ngoại hình.
- Hoàn thiện các hệ thống thuộc baseline: Character, Economy, Inventory, Hero, Formation, Equipment, Skills/Buffs, Progression, Recruitment, Battle, Campaign, Dungeon, Shop, Mission, Achievement, Activities, VIP, Mail, Guild, Arena, Ranking và các nhánh khác được phát hiện. Các menu Hoạt động phải có đầy đủ các mục con áp dụng cho baseline.
- Tướng/đội hình bao gồm sở hữu, xem chi tiết, ra trận/thay vị trí, phát triển, kỹ năng, liên kết/duyên, hệ thống bổ trợ, Tướng Tinh và các nhánh thực sự có trong nguồn. Triển khai đủ thao tác nâng cấp, tiến cấp, nâng sao, trang bị, thu hồi và các cơ chế khác theo dữ liệu đã xác minh.
- Vật phẩm phải có phân loại và hành vi đúng: dùng trực tiếp, tiêu hao trong nghiệp vụ, trang bị, bán, ghép, phân giải, đổi hoặc mở quyền sở hữu. Bao quát nguyên liệu, mảnh, EXP, tài nguyên, rương cố định/tự chọn/ngẫu nhiên, lượt, thời hạn và hiệu ứng tăng chỉ số nếu có bằng chứng.
- Phân biệt item mở skin/ảo hóa/cải trang với quyền sở hữu, ngoại hình đang mặc, template biến thể và trạng thái biến thân. Xác minh hiệu ứng khi sở hữu so với khi sử dụng, thời hạn và tác động thuộc tính; đồng bộ icon, portrait, model, animation và dữ liệu đã lưu.
- Các thao tác phải kiểm quyền sở hữu, đủ tài nguyên, trạng thái khóa/đang sử dụng, giới hạn ngày/kỳ, điều kiện mở và phiên dữ liệu. Tiêu hao, thay đổi trạng thái và thưởng phải nhất quán, xử lý transaction/rollback và chống thực hiện lặp khi retry hoặc mất kết nối.

## 7. Thuộc tính, lực chiến và Battle Engine

- Dùng một hệ thống authoritative trên server cho thuộc tính nhân vật chính, tướng, trang bị, đội hình, trợ trận, duyên, skin, kỹ năng/buff và các nguồn bổ trợ. UI và battle dùng cùng nguồn kết quả; không có công thức lực chiến riêng tùy màn hình.
- Xác minh nguồn cộng chỉ số, thứ tự cộng cố định/phần trăm/có điều kiện, stacking, làm tròn, giới hạn và hệ số lực chiến. Khi chưa đủ công thức, ghi rõ phạm vi đang hỗ trợ; không gọi kết quả một phần là đúng toàn bộ baseline.
- Hoàn thiện battle theo dữ liệu đã xác minh: đội hình, thứ tự/lượt, mục tiêu, kỹ năng, buff/debuff, sát thương, hồi phục, điều kiện thắng/thua, kết quả và replay. Tách engine để kiểm thử độc lập với HTTP, UI và DB vận hành.
- Server quyết định trạng thái, quyền sở hữu, tiêu hao, phần thưởng và kết quả chiến đấu. Không tin kết quả thắng/thua hoặc giá trị tài nguyên client tự khai báo mà không xác thực.
- Không bịa công thức, bảng rơi hay kết quả giao dịch gốc. Nội dung riêng đã được người dùng chấp thuận phải được ghi rõ nguồn và tách với baseline; fixture không phải bằng chứng gameplay gốc và không được lọt vào release.

## 8. Kiến trúc, dữ liệu và công cụ tạo nội dung

- Duy trì cấu trúc rõ: `Client/`, `Server/`, `Resources/`, `Config/`, `Database/`, `Runtime/`, `Release/`, `Tools/`, `Scripts/`, `Build/`, `Docs/`, `Reports/`. Mỗi thành phần có một nơi quản lý chính; dùng đường dẫn tương đối/cấu hình được. Không cần tạo thư mục rỗng chỉ để đủ cây.
- Server giữ các trách nhiệm Host, Core, Protocol, Persistence, Configuration, Modules và Battle. Chia module theo nghiệp vụ; tách phần Application/Domain/Validation khi có lợi thực tế. Rà các catalog, repository, service, Java Bridge và Lua controller quá lớn; chỉ refactor khi giúp sửa lỗi, mở rộng hoặc kiểm thử.
- Cập nhật `Docs/TARGET_STRUCTURE.md` và `Docs/SOURCE_STRUCTURE.md` theo cấu trúc thực tế. Thay đổi theo nhóm dependency, bảo toàn chức năng đang chạy; không thêm abstraction hoặc hệ thống song song không có nhu cầu.
- Game Config DB giữ template, quy tắc, growth curve, kỹ năng, phần thưởng, shop, unlock và mapping tài nguyên. Player DB giữ account/session, nhân vật, sở hữu, số dư, tiến độ, đội hình và biên nhận. Cấu hình vận hành giữ endpoint, port, đường dẫn, môi trường, logging và deployment.
- Phân biệt template ID với instance ID. Tái sử dụng `content_templates`, schema và catalog hiện có nếu phù hợp; không sao chép định nghĩa tướng/item vào từng bản ghi người chơi hoặc tạo bảng trùng trách nhiệm.
- Có revision, kiểm tra ID/quan hệ, schema migration, seed, backup/restore và rollback. Client/server phải tương thích phiên bản protocol, catalog và tài nguyên; thay đổi config không được làm hỏng dữ liệu sở hữu.
- Hoàn thiện quy trình thêm nội dung: tài nguyên → template ID → mapping → thuộc tính/quy tắc → validator → importer → Config DB/revision → đồng bộ client/server → kiểm thử. Dùng JSON, CSV hoặc SQL hạn chế theo tooling hiện có và một nguồn dữ liệu chuẩn.
- Tái sử dụng và hoàn thiện importer, exporter, validator, versioning và manifest. Chứng minh thêm được một item, một tướng và một trang bị bằng cấu hình với cơ chế đã hỗ trợ, không sửa C# riêng cho từng ID. Cơ chế mới phải thành logic dùng chung có cấu hình. Không bắt buộc tạo GM UI nếu không cần.

## 9. Tài nguyên, texture và render

- Quản lý baseline chỉ đọc, tài nguyên riêng và manifest riêng trong `Resources/Baseline`, `Resources/Local`, `Resources/Manifests`. Phủ toàn bộ thư viện được phép, không chỉ những gì đang đóng gói trong Dev.
- Phân loại logic icon, portrait/full body/model/skin, quái/NPC, map, UI/HUD/layout/texture, animation, effect, BGM/SFX/voice và font. Tra cứu theo template ID, key, tên, loại và đường dẫn; có kích thước, định dạng, hash, revision và dependency.
- Giữ nguyên nguồn, chất lượng, atlas/frame, PLIST, CCZ, skeleton, timeline, pivot, alpha và Lua reference. Ưu tiên loader gốc hỗ trợ định dạng; không chuyển cả kho sang PNG, resize phá hủy hoặc nhân bản tài nguyên để phân loại.
- Nhận diện thiếu, hỏng, trùng, mapping sai hoặc định dạng chưa hỗ trợ. “Đã đóng gói”, “opaque” hay “CRC đúng” không chứng minh đã render; phải kiểm bằng đường nạp và hình ảnh thực tế khi có điều kiện.
- Renderer dùng chung phải thực sự áp dụng width/height, scale, offset, anchor, crop, aspect fit/fill/stretch và khung phẩm chất theo ngữ cảnh túi đồ, tướng, đội hình, trang bị, sảnh, battle, thưởng và shop. Có cache, lazy loading và giải phóng tài nguyên phù hợp.

## 10. Việt hóa trong quá trình làm

Việt hóa dần nội dung người chơi nhìn thấy bằng tiếng Việt ngắn, tự nhiên và thống nhất thuật ngữ Tam Quốc/RPG: menu, tab, nút, HUD, popup, item, tướng, kỹ năng, nhiệm vụ và hướng dẫn. Dùng cơ chế localization hiện có và dữ liệu tập trung tại `Config/Localization`; giữ ID, placeholder, định dạng, màu và logic. Chữ nằm trong texture dùng overlay/biến thể riêng khi phù hợp, giữ nguồn gốc. Kiểm dấu, font, xuống dòng, clipping và kích thước nút trên MSI. Làm cùng cây tính năng, không chờ dịch toàn kho mới triển khai gameplay.

## 11. Subagents và phối hợp phiên nghiên cứu

- Agent chính quản lý dependency, tích hợp, nghiệm thu và checkpoint. Chủ động chia việc độc lập cho subagent theo UI/Lua, server/gameplay, config/assets, nghiên cứu/Việt hóa/kiểm thử; số lượng phù hợp công cụ và ngân sách thực tế.
- Mỗi nhiệm vụ có phạm vi file, đầu ra, dependency và tiêu chí kiểm. Khi agent xong, kiểm tra, tích hợp và giao việc tiếp theo nếu có việc sẵn sàng. Agent chính tiếp tục phần độc lập; không chỉ giao một đợt rồi bỏ trống hoặc ngồi chờ.
- Phân một chủ sở hữu cho từng nhóm file/schema. Dùng checkout/worktree cách ly khi cần, tránh sửa chồng nhau. Một đầu mối quản lý build chung và một đầu mối thao tác mỗi MSI instance tại một thời điểm. Nếu các instance dùng chung chuột/bàn phím desktop, chỉ một đầu mối điều khiển GUI để tránh giành focus.
- Phiên dựng game và subagent được phân công sở hữu sửa `C:/GameRebuild`. Phiên nghiên cứu chỉ đọc source dự án và nguồn được phép, ghi kết quả tại `C:/GameAnalysis/OfflineReference`; trao đổi qua `RESEARCH_REQUESTS.md` và `RESEARCH_FINDINGS.md` hoặc hồ sơ chung hiện có. Chỉ đổi quyền sở hữu công việc giữa các phiên sau khi bàn giao rõ ràng.
- Bàn giao kèm nguồn, phiên bản/hash, bằng chứng, giới hạn và phần áp dụng được. Không giả định hai phiên tự biết hội thoại của nhau. APK/offline pack khác phiên bản là nguồn tham khảo cần đối chiếu, không tự coi backend/dữ liệu trong đó đầy đủ hoặc tương thích.

## 12. Quyền thực thi và tự kiểm thử MSI

- Được tự sửa/tổ chức source, config, tài nguyên được phép, schema/migration, DB thử, tooling; build, debug, test, chạy/dừng tiến trình thử riêng, backup, commit và push hợp lệ theo quyền hiện có. Không hỏi lại thao tác thường lệ đã được cho phép.
- DEV: được ký bằng khóa Dev hợp lệ hiện có, cài/cập nhật, mở/đóng/restart; dùng ADB, chụp ảnh, ghi hình, logcat, tap/swipe/input và kiểm thử với server, account, SQLite thử riêng.
- Tự xác định instance/ADB serial/package/role, mở đúng game và chuyển qua lại BASE–DEV để đối chiếu; kiểm app đang ở trước mỗi chuỗi thao tác. Không chờ người dùng chuyển tab nếu đã có công cụ và quyền làm.
- BASE: chỉ quan sát và điều hướng không làm đổi dữ liệu trong phạm vi đã cho phép. Không tự mua, tiêu hao, nhận thưởng, đổi tài khoản, tự động chơi, sửa/cài đè/gỡ hoặc xóa dữ liệu game gốc. Không gọi trực tiếp API/RPC của server chính thức để phục vụ phát triển.
- Giữ nguyên tài nguyên tham chiếu, dữ liệu cá nhân, DB vận hành và khóa ký. Không thay đổi bảo mật/OS toàn máy, vượt kiểm soát truy cập, reset MSI/WSL hoặc dùng quyền trong văn bản để thay thế quyền công cụ thực tế.
- Main host, migration DB thật, công khai phát hành và thao tác khó khôi phục chỉ thực hiện khi có quyền tương ứng. Chuẩn bị xong phần triển khai được phép và kết quả review trước khi cần người dùng xử lý bước cuối. Một điểm chặn không dừng các phần độc lập khác.

## 13. Kiểm soát dung lượng ổ C và sản phẩm trung gian

- Kiểm dung lượng trống, kích thước đầu ra và thư mục tăng mạnh trước các đợt giải nén, sao chép, snapshot hoặc build lớn. Nếu bất thường, quét chỉ đọc theo thư mục/tệp lớn và thời điểm thay đổi, xác định nguyên nhân bằng số liệu.
- Dùng nguồn tài nguyên chung chỉ đọc, cache có giới hạn và build tăng dần khi phù hợp. Không nhân bản toàn bộ APK/assets/build cho từng subagent hoặc giữ vô hạn snapshot, log, video và bản build trùng nhau.
- Chỉ tự dọn sản phẩm tạm của dự án đã xác minh không còn dùng và có thể tái tạo. Giữ source, assets gốc, Player DB, khóa ký, Git/history, bản build đã nghiệm thu và backup/rollback cần thiết; không quét xóa rộng ổ C hay tự dọn dữ liệu MSI/WSL/cá nhân.
- Thiếu dung lượng thì tạm dừng thao tác ghi lớn có rủi ro, lưu checkpoint và làm phần khác còn khả thi. Ghi dung lượng trước/sau khi xử lý; không phỏng đoán rằng Codex hoặc một thư mục nào đó là nguyên nhân.

## 14. Nghiệm thu, tiến độ và checkpoint

- Kiểm có trọng tâm khi phát triển; regression khi thay đổi dùng chung hoặc chốt mốc lớn. Gom build/cài hợp lý, không chạy lại toàn bộ test/audit với cùng input không đổi. Ưu tiên sửa và kiểm kết quả thực tế.
- Với thay đổi UI/gameplay/tích hợp, chạy bản Dev trên MSI, thao tác các tab/menu liên quan, kiểm render, lỗi, trạng thái và lưu dữ liệu. Đối chiếu BASE ở điều kiện tương đương khi có thể. Lưu ảnh/log cần thiết gắn đúng source commit, APK hash, schema và catalog revision.
- Kiểm tài khoản mới cấp 1, đang phát triển, cấp cao và các ngưỡng mở khóa. Kiểm cả dữ liệu rỗng/có dữ liệu, thiếu tài nguyên, request lặp, mất mạng, đóng/mở game và thay đổi tài khoản. Ghi rõ dữ liệu fixture so với dữ liệu chơi thực.
- Theo dõi riêng `UI_PACKAGED` (đóng gói), `UI_READY` (UI và trạng thái đã kiểm native), `LOGIC_READY` (nghiệp vụ server trong phạm vi đã kiểm), `INTEGRATED` (client–server–DB đã nối và kiểm) và `COMPLETED` (đủ mọi tiêu chí của tính năng). `PARTIAL`, `BLOCKED`, `WAITING_USER`, `DEFERRED` vẫn là chưa hoàn thành phần tương ứng.
- Không dùng mock, LuaJIT, HTTP test, CRC, số commit hoặc số file thay cho nghiệm thu native/gameplay. Không đánh dấu toàn bộ cây hoàn thành vì một tab hoặc API đã chạy.
- Sau mỗi mốc, cập nhật `TASKS.md`, `FEATURE_MATRIX.csv`, cấu trúc source khi thay đổi và `PENDING_USER_ACTIONS.md` khi có điểm chặn. Ghi ngắn: người chơi làm được thêm gì, bằng chứng, việc đang dở, blocker và bước thực thi kế tiếp.
- Commit/push theo nhóm thay đổi đã được phép. Không đưa APK, assets không được phép, Player DB, secrets/keys, backup, log/cache hoặc build artifact vào repo. Không force-push hoặc xóa lịch sử.

## 15. Gói triển khai độc lập và tiêu chí hoàn thành toàn bộ Goal

- Hoàn thiện BuildRelease và script hiện có. Gói `Release/<version>/` có Server, Client APK, Config, Game Config DB, manifest và tài nguyên được phép cần thiết, Runtime riêng, Tools/Scripts, metadata triển khai và README.
- Cung cấp cách Start/Stop server, đổi IP/port đồng bộ client, khởi tạo Player DB mới, cập nhật config/nội dung, migration, backup/restore và rollback. BAT nếu có chỉ gọi triển khai PowerShell dùng chung.
- Build từ môi trường sạch có đủ dependency đã ghi; server chạy độc lập, client kết nối được, không phụ thuộc Player DB cũ hay tệp nghiên cứu tạm. Giảm phụ thuộc đường dẫn tuyệt đối của máy phát triển.
- Truy vết source commit, APK/binary, schema, tài nguyên và catalog revision; phân biệt thành phần bất biến cần checksum với config được sửa. Không tắt integrity để cho phép chỉnh config.
- Goal chỉ hoàn thành khi: UI/HUD và các cây tính năng thuộc baseline đã được bao phủ; gameplay và vòng đời tài khoản/lưu dữ liệu hoạt động; chỉ số, lực chiến, battle và các module liên kết nhất quán; các công cụ dữ liệu/tài nguyên dùng được; Việt hóa đã được xử lý trong phạm vi kỹ thuật khả thi; build/release, migration, backup/restore và nghiệm thu native đạt yêu cầu.
- Mọi ngoại lệ còn lại phải có lý do và được người dùng chấp thuận điều chỉnh phạm vi. Thiếu dữ liệu, quyền, signing hoặc native test phải giữ đúng trạng thái chưa hoàn thành; không tự loại khỏi phạm vi để đóng Goal.

## 16. Tự tiếp tục đến khi hoàn tất

Sau mỗi mốc, báo ngắn rồi tự chọn và triển khai việc tiếp theo theo dependency và thứ tự ưu tiên. Không chờ người dùng nhắn “tiếp tục” cho từng chặng. Một APK build được, một nhánh Tướng, một vòng chơi sớm hoặc một báo cáo phân tích không kết thúc Goal.

Khi người dùng hỏi tiến độ, góp ý hoặc yêu cầu xử lý một việc chen ngang, lưu checkpoint của việc đang dở, xử lý yêu cầu đó và quay lại mục tiêu chính, trừ khi người dùng yêu cầu dừng hoặc đổi mục tiêu. Sau đổi model/phiên hoặc thu gọn ngữ cảnh, đọc checkpoint và tiếp nối, không bắt đầu lại kế hoạch tổng thể.

Nếu một nhánh bị chặn, ghi nguyên nhân, phần đã làm, dependency, điều kiện và cách tiếp tục; làm phần độc lập còn khả thi. Chỉ xem lại điểm chặn khi có dữ liệu/quyền/thay đổi mới. Không lặp kiểm tra vô ích hoặc vượt giới hạn truy cập.

Chỉ kết thúc khi đạt toàn bộ tiêu chí nghiệm thu. Chỉ tạm dừng khi người dùng yêu cầu, hết giới hạn thực thi/ngân sách, hoặc không còn công việc độc lập có ích nào có thể thực hiện trong quyền và công cụ hiện có. Khi tạm dừng, lưu checkpoint và nêu rõ điều kiện tiếp tục; không báo Goal hoàn thành.

Bắt đầu thực thi ngay từ checkpoint hiện tại. Xác minh ngắn phần cần thiết rồi sửa, tích hợp và kiểm thử; giữ mọi tiến độ đã có và hoàn thiện game đến kết quả nêu trong Goal này.
