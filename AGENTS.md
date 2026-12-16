# Trận Ký Loạn Thế

- Đọc [chuẩn kiến trúc](Docs/TARGET_STRUCTURE.md) cùng checkpoint cuối TASKS.md và PENDING_USER_ACTIONS.md khi mở nhóm việc hoặc sau khi thu gọn ngữ cảnh.
- Tiếp tục I–XIV trong TASKS.md. Tra FEATURE_MATRIX.csv ở root, Docs/SOURCE_STRUCTURE.md và đúng phần báo cáo giai đoạn 3–4 liên quan. Reports/FEATURE_MATRIX.csv chỉ lưu bằng chứng cục bộ. Tránh audit lại, refactor diện rộng, project và công cụ thừa.
- Duy trì một client gameplay Cocos/Lua. Dùng lại runtime, Lua, controller, layout, HUD, menu, animation, điều hướng và điều kiện mở khóa từ nguồn được phép của 1.4.4199. Giữ màn hình khi thiếu backend, báo rõ thao tác chưa hỗ trợ. Preview chỉ dùng thử UI.
- Server/TranKyLoanThe.sln dùng .NET 10, Modular Monolith và SQLite tách config khỏi người chơi. C# quyết định trạng thái. Ưu tiên Character → Economy → Inventory → Hero → Formation → Equipment → Progression → Recruitment → Battle → Campaign → ma trận còn lại.
- Dựa vào Lua và config đã xác minh. Kiểm ownership, revision, transaction, retry, migration và rollback. Dùng fixture riêng và ghi rõ giới hạn. Giữ dữ liệu gốc, DB vận hành và backup. Không vượt bảo vệ tài nguyên hoặc gọi server game ngoài. Chỉ thao tác MSI trong bản Dev và môi trường thử nghiệm đã được phép.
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
- Giữ nguyên C:/GameAssets, DB người chơi, backup, dữ liệu cá nhân, ứng dụng và dự án khác. Không thay OS, registry, firewall, phân vùng, cấu hình bảo mật toàn máy, vượt bảo vệ, công khai dữ liệu riêng, force push, xóa lịch sử hoặc làm thao tác không thể khôi phục. Không triển khai host chính khi chưa có phép riêng. Quyền MSI chỉ áp dụng cho Dev như mục bên dưới.

## Tạm hoãn công việc và thực thi không gián đoạn

- Không dừng toàn bộ Goal vì một task cần người dùng cấp quyền, xác nhận hoặc thao tác thủ công. Hoàn thiện phần khả thi, lưu checkpoint và chuyển sang task độc lập tiếp theo.
- Duy trì `PENDING_USER_ACTIONS.md` tại root repository làm danh sách tập trung các công việc cần người dùng can thiệp.
- Mỗi mục phải có Action ID, Task ID, module, mức ưu tiên, trạng thái, nguyên nhân, phần đã hoàn thành, quyền cần cấp, hướng dẫn thao tác, kết quả mong đợi, dependency, checkpoint và cách tiếp tục.
- Sử dụng `DEFERRED` cho công việc tạm hoãn, `WAITING_USER` cho công việc cần người dùng và `BLOCKED` cho trở ngại kỹ thuật hoặc dữ liệu. Không đánh dấu `COMPLETED` khi chưa nghiệm thu.
- Đồng bộ trạng thái với `TASKS.md` và `FEATURE_MATRIX.csv`. Không tạo báo cáo trùng lặp hoặc ghi thông tin nhạy cảm vào danh sách chờ.
- Sau mỗi checkpoint, kiểm tra các blocker có điều kiện đã thay đổi. Chủ động tiếp tục task được giải phóng mà không audit lại hoặc kiểm tra lặp lại không cần thiết.
- Khi người dùng yêu cầu xử lý danh sách chờ, hướng dẫn từng bước cấp quyền, thao tác, kiểm chứng kết quả và rollback nếu cần.
- Trong thời gian chờ dữ liệu config, migration DB thật hoặc triển khai host chính, tiếp tục phát triển source, gameplay, assets, catalog, database thử nghiệm và các module không phụ thuộc.
- Không coi việc tạm hoãn là lý do bỏ qua vĩnh viễn yêu cầu. Không tự vượt giới hạn quyền hoặc cơ chế bảo vệ để giải quyết blocker.
- Chỉ kết thúc hoặc tạm dừng toàn bộ Goal khi đạt mục tiêu, chạm giới hạn thực thi hoặc không còn công việc độc lập, hữu ích và an toàn nào có thể thực hiện.


## Duy trì tiến độ dài hạn

- Đọc lại AGENTS.md, checkpoint cuối TASKS.md và PENDING_USER_ACTIONS.md khi bắt đầu lượt mới hoặc sau khi context được compact; không đọc lại toàn bộ lịch sử nếu không cần thiết.
- Ưu tiên hoàn thiện nghiệp vụ theo chiều sâu và giải quyết dependency dùng chung. Không kéo dài Goal bằng các thay đổi nhỏ không mang lại giá trị thực tế.
- Tập hợp những yêu cầu cần người dùng vào danh sách chờ để xử lý theo nhóm. Không gửi yêu cầu phê duyệt riêng lẻ nếu công việc có thể tạm hoãn an toàn.

## Quyền tự chủ kiểm thử game trên MSI App Player

- Được chủ động sử dụng MSI App Player để build, cài đặt, cập nhật, khởi chạy, đóng và khởi động lại bản game Dev của dự án mà không cần xin phép lại cho từng lần kiểm thử.
- Được sử dụng ADB, chụp ảnh màn hình, ghi hình, đọc logcat, mô phỏng thao tác chạm, vuốt, nhập liệu và điều hướng trong bản Dev để kiểm chứng chức năng.
- Được chủ động build và ký APK Dev bằng khóa hợp lệ hiện có, khởi chạy hoặc khởi động lại server thử nghiệm tương ứng, sử dụng tài khoản và database thử nghiệm riêng.
- Quyền này thay thế các yêu cầu xin phép MSI và ký APK Dev trước đây. Cập nhật APK-01 và MSI-01 theo kết quả thực tế, không tiếp tục chờ quyền nếu thao tác nằm trong phạm vi đã cấp.

### Kiểm thử thành phẩm trực tiếp

- Sau mỗi nhóm thay đổi có ảnh hưởng đến gameplay, UI, HUD, assets hoặc tích hợp client-server, phải ưu tiên kiểm thử trực tiếp trên MSI. Không chỉ dựa vào unit test, LuaJIT, widget mô phỏng, HTTP test hoặc kiểm tra cấu trúc APK.
- Thực hiện đầy đủ chu trình: sửa source → build → cài APK nếu cần → mở game → thao tác chức năng → quan sát kết quả → đọc log → sửa lỗi → kiểm thử lại.
- Kiểm chứng dữ liệu thực sự được xử lý qua Client, Server và SQLite. Kiểm tra khả năng lưu và phục hồi tiến trình khi chức năng có thay đổi trạng thái.
- Không đánh dấu chức năng hoàn thành chỉ vì code đã được viết, APK đã build hoặc các bài kiểm thử tự động đã đạt.

### Bảo toàn chất lượng giao diện game gốc

- Sử dụng client baseline 1.4.4199 và tài nguyên gốc được phép làm chuẩn đối chiếu về giao diện và hành vi.
- Kiểm tra trực tiếp UI, HUD, menu, popup, font chữ, màu sắc, icon, texture, atlas, kích thước, tỷ lệ, tọa độ, anchor, crop, lớp hiển thị, animation, hiệu ứng, âm thanh và điều hướng.
- Kiểm tra lỗi ảnh trắng, ảnh đen, mất texture, lệch khung, méo hình, sai tỷ lệ, chữ bị cắt, nút không phản hồi, popup chồng lớp, hiệu ứng không chạy và lỗi chuyển màn hình.
- Ưu tiên sử dụng controller, layout, HUD, animation và cơ chế hiển thị nguyên bản. Không tự thay thế bằng giao diện đơn giản hóa hoặc tài nguyên giả để đánh dấu hoàn thành.
- Khi có sai khác với baseline, chủ động tìm nguyên nhân và sửa trong phạm vi được phép. Lưu ảnh chụp đối chiếu trước và sau đối với các thay đổi giao diện quan trọng.
- Nếu thiếu bằng chứng đối chiếu hoặc chưa thể xác minh hiển thị thực tế, giữ trạng thái PARTIAL và ghi rõ nguyên nhân.

### Hiệu quả thực thi và báo cáo

- Ưu tiên hoàn thành luồng gameplay có thể sử dụng thực tế thay vì liên tục mở rộng kiểm thử cho những phần đã ổn định.
- Gom các thay đổi liên quan thành nhóm để tránh build, cài đặt và khởi động lại game không cần thiết.
- Chủ động tái sử dụng server thử nghiệm và APK hiện tại nếu phiên bản, cấu hình và nội dung vẫn phù hợp.
- Mỗi checkpoint gameplay phải báo cáo người chơi có thể thực hiện thêm được thao tác nào, kết quả kiểm thử trên MSI, lỗi còn tồn tại và vị trí ảnh chụp hoặc log làm bằng chứng.
- Sau khi giải quyết lỗi hoặc công việc ưu tiên, tự động quay lại checkpoint đã tạm hoãn và tiếp tục Master Goal.

### Giới hạn an toàn

- Quyền sử dụng MSI chỉ áp dụng cho bản Dev của dự án và môi trường thử nghiệm được phép.
- Không sửa hoặc gỡ game gốc, ứng dụng khác, tài khoản thật, database thật hoặc dữ liệu cá nhân.
- Không xóa dữ liệu MSI, reset emulator, thay đổi cấu hình hệ thống, vượt cơ chế bảo vệ hoặc kết nối tới server game chính thức.
- Không triển khai host chính hoặc migration database vận hành khi chưa có quyền riêng.
- Nếu người dùng đang sử dụng MSI hoặc việc kiểm thử có nguy cơ ảnh hưởng dữ liệu ngoài môi trường Dev, tạm hoãn thao tác đó và tiếp tục công việc độc lập.

## Hoàn thiện hệ thống gameplay nền tảng và liên kết nghiệp vụ

- Ưu tiên hoàn thiện các hệ thống nền tảng dùng chung trước khi mở rộng hàng loạt tính năng riêng lẻ.
- Xây dựng hệ thống thuộc tính và lực chiến thống nhất trên C# Server, sử dụng chung cho nhân vật chính, tướng, trang bị, đội hình, trợ trận, duyên, kỹ năng, buff và Battle Engine.
- Hoàn thiện đầy đủ cơ chế nhân vật chính, tăng trưởng nhân vật, tướng, vật phẩm, trang bị, đội hình, tiến cấp, cường hóa, tinh luyện, thiên phú, thức tỉnh và các hệ thống bổ trợ thực sự tồn tại trong baseline.
- Phân biệt rõ thuộc tính cơ bản, thuộc tính tăng trưởng, cộng cố định, cộng phần trăm, thuộc tính có điều kiện, hiệu ứng chiến đấu và chỉ số cuối cùng.
- Xác minh công thức lực chiến, thứ tự tính toán, làm tròn, giới hạn và điều kiện kích hoạt dựa trên Lua, config và dữ liệu gốc được phép. Không tự đặt công thức hoặc hệ số thiếu căn cứ.
- Duy trì một nguồn tính toán authoritative trên server. Không tạo nhiều implementation tính thuộc tính hoặc lực chiến độc lập giữa các module.
- Mỗi thay đổi liên quan đến cấp độ, trang bị, tướng, đội hình hoặc nguồn thuộc tính phải cập nhật đồng bộ các chỉ số và lực chiến bị ảnh hưởng, đồng thời bảo đảm trạng thái nhất quán trong SQLite.
- Client phải hiển thị đúng thuộc tính, lực chiến, thay đổi tăng giảm, thông tin vật phẩm, thông tin tướng và các trạng thái gameplay bằng UI, HUD và controller gốc.
- Battle Engine phải sử dụng cùng nguồn thuộc tính đã được server xác minh, không sử dụng chỉ số giả, chỉ số hiển thị thay thế hoặc dữ liệu hardcode.
- Thiết kế theo hướng data-driven để có thể bổ sung tướng, trang bị, item, kỹ năng, buff và nguồn tăng trưởng thông qua config, database và resource mapping mà không phải sửa lại công thức chung nếu cơ chế đã được hỗ trợ.
- Đối chiếu và tái sử dụng Catalog, Repository, Service, Battle Engine và các thành phần hiện có. Không xây dựng hệ thống song song hoặc refactor diện rộng không cần thiết.
- Kiểm thử trực tiếp trên MSI các luồng thay đổi chỉ số, lực chiến, mặc/tháo trang bị, nâng cấp tướng, đổi đội hình, nhân vật chính và khả năng lưu dữ liệu sau khi khởi động lại.
- Chỉ nghiệm thu tính năng khi toàn bộ luồng Client → Server → Database → Attribute Engine → UI/HUD hoạt động nhất quán. Nếu thiếu dữ liệu hoặc công thức đã xác minh, ghi rõ blocker và tiếp tục phần độc lập.


## Hệ thống cấp độ, tiến trình và mở khóa tính năng

- Hoàn thiện hệ thống cấp độ nhân vật chính, EXP, bảng tăng trưởng, giới hạn cấp, EXP dư, thưởng lên cấp và các điều kiện tiến trình theo baseline.
- Phân biệt cấp nhân vật chính, cấp tướng, cấp trang bị, VIP và cấp độ của từng hệ thống bổ trợ.
- Xây dựng cơ chế Progression và Feature Unlock thống nhất, tái sử dụng function_node, function_button và các dữ liệu mở khóa đã xác minh.
- Kiểm tra điều kiện cấp độ, VIP, nhiệm vụ, tiến độ phó bản, ngày mở máy chủ, sự kiện và các điều kiện tiên quyết thực sự tồn tại trong game.
- Khi nhân vật đạt điều kiện mở khóa, cập nhật đồng bộ menu, HUD, biểu tượng, thông báo, trạng thái chức năng và quyền truy cập trên server.
- Server phải xác thực điều kiện mở khóa trước mọi giao dịch liên quan. Không chỉ kiểm tra hoặc ẩn nút trên client.
- Kiểm thử trực tiếp trên MSI tại cấp trước mở khóa, đúng cấp mở khóa và sau mở khóa. Kiểm tra tính nhất quán sau đăng xuất, đăng nhập lại và khởi động lại server.
- Không tự đặt cấp mở khóa, định mức EXP hoặc phần thưởng khi chưa có bằng chứng từ dữ liệu được phép.

## Phối hợp nghiên cứu và phát triển giữa các session Codex

- Sử dụng C:/GameAnalysis/OfflineReference làm nguồn báo cáo kỹ thuật dùng chung giữa session nghiên cứu và session phát triển game.
- Đọc SUMMARY.md, REBUILD_OPPORTUNITIES.md, SERVER_MODULES.md, DATABASE_ANALYSIS.md, GAMEPLAY_COVERAGE.csv, APK_ARCHITECTURE.md, OMGPACK_FORMAT.md, SECURITY_REVIEW.md và FILE_INVENTORY.txt theo phạm vi công việc liên quan.
- Chủ động sử dụng kết quả nghiên cứu để xác định các hệ thống còn thiếu, quan hệ dữ liệu, yêu cầu nghiệp vụ, thuật toán, công thức, điều kiện kích hoạt và ca kiểm thử cần thiết.
- Ưu tiên nghiên cứu thuộc tính, lực chiến, nhân vật chính, tăng trưởng cấp độ, tướng, vật phẩm, trang bị, đội hình, duyên, trợ trận, kỹ năng, buff, chiến đấu và mở khóa tính năng.
- Đối chiếu các kết quả nghiên cứu với Lua, config và dữ liệu baseline 1.4.4199 được phép sử dụng. Không mặc định backend offline hoặc dữ liệu phiên bản khác phản ánh chính xác game gốc.
- Phân biệt rõ thuật toán đã xác minh, hành vi quan sát được, suy luận, logic mô phỏng và dữ liệu chưa đủ căn cứ.
- Chỉ sử dụng mã nguồn, thuật toán, dữ liệu và tài nguyên bên thứ ba trong phạm vi quyền được cấp. Ưu tiên triển khai độc lập trên kiến trúc C# hiện tại dựa vào yêu cầu đã xác minh.
- Không sao chép nguyên backend Python, không đưa VPN, cơ chế bảo vệ OPK2, khóa bí mật hoặc thành phần chưa được cấp phép vào dự án.
- Duy trì RESEARCH_REQUESTS.md trong thư mục báo cáo dùng chung để ghi các câu hỏi kỹ thuật cần nghiên cứu thêm.
- Session nghiên cứu ghi kết quả vào RESEARCH_FINDINGS.md, kèm nguồn, phiên bản, độ tin cậy, giới hạn sử dụng và đề xuất kiểm chứng.
- Session phát triển đọc các kết quả mới khi bắt đầu nhóm công việc liên quan hoặc tại checkpoint. Không phân tích lại toàn bộ APK và pack nếu báo cáo hiện có đã đủ.
- Session phát triển là bên duy nhất chịu trách nhiệm sửa source C:/GameRebuild, build game, quản lý MSI, migration thử nghiệm và checkpoint Git.
- Không để việc nghiên cứu chưa hoàn tất chặn toàn bộ Master Goal. Tiếp tục các nghiệp vụ độc lập đã đủ dữ liệu và quay lại khi có kết quả mới.

## Hoàn thiện vòng đời tính năng và trải nghiệm người chơi

- Phát triển game như một sản phẩm hoàn chỉnh, không chỉ triển khai API, thuật toán, database hoặc giao diện riêng lẻ.
- Chủ động đối chiếu baseline 1.4.4199 để phát hiện các chức năng, hành vi, trạng thái, điều kiện và chi tiết trải nghiệm còn thiếu, kể cả những yêu cầu chưa được người dùng liệt kê cụ thể.
- Kiểm tra toàn bộ vòng đời của mỗi tính năng: khởi tạo, truy cập, điều kiện mở khóa, thao tác, xử lý nghiệp vụ, cập nhật giao diện, lưu trạng thái, đóng mở lại, khởi động lại và xử lý lỗi.
- Hoàn thiện Account, Authentication và Session, bao gồm đăng ký, đăng nhập, ghi nhớ tài khoản, chọn máy chủ, tạo nhân vật, tải nhân vật đã tồn tại, khôi phục phiên, đăng xuất, đổi tài khoản, hết hạn phiên và kết nối lại theo hành vi baseline đã xác minh.
- Lưu thông tin xác thực và phiên đăng nhập an toàn. Không lưu mật khẩu dạng plaintext, không ghi token hoặc bí mật vào log, không để dữ liệu tài khoản trước xuất hiện trong phiên của tài khoản khác.
- Hoàn thiện tính nhất quán của dữ liệu người chơi, nhân vật chính, EXP, cấp độ, chỉ số, lực chiến, tiền tệ, vật phẩm, tướng, trang bị, đội hình, tiến trình, nhiệm vụ và các bộ đếm.
- Kiểm tra khả năng khôi phục trạng thái sau khi đóng game, tắt ứng dụng đột ngột, mất kết nối, đăng xuất, đăng nhập lại và khởi động lại server.
- Không bỏ sót các chức năng phụ trợ như điều hướng, thông báo, chấm đỏ, popup, cài đặt, âm thanh, animation, bộ đếm thời gian, trạng thái khóa và phản hồi khi thao tác thất bại.
- Đối với mỗi module, chủ động kiểm tra các dependency và hành vi liên quan trên Client, Server, Database, Config, Assets, UI và HUD.
- Rà soát lại những chức năng đã đánh dấu COMPLETED nếu bằng chứng hiện tại chỉ chứng minh API, unit test hoặc một phần nghiệp vụ mà chưa chứng minh vòng đời hoàn chỉnh trên game.
- Ghi những thiếu sót mới phát hiện vào TASKS.md và FEATURE_MATRIX.csv hiện có, phân loại theo dependency và mức độ ảnh hưởng. Không tạo thêm hệ thống quản lý công việc trùng lặp.
- Ưu tiên xử lý những thiếu sót ảnh hưởng trực tiếp đến trải nghiệm người chơi và nền tảng gameplay trước khi mở rộng các chế độ chơi nâng cao.
- Kiểm thử trực tiếp các luồng quan trọng trên MSI bằng tài khoản và database thử nghiệm. Chỉ nghiệm thu toàn bộ tính năng khi đáp ứng đầy đủ tiêu chí chức năng, giao diện, tính nhất quán và lưu trữ.
- Không tự tạo dữ liệu giả, công thức giả hoặc hành vi không có căn cứ để đánh dấu hoàn thành. Ghi rõ phần chưa xác minh và tiếp tục công việc độc lập.
- Duy trì các giới hạn quyền, bảo mật, kiến trúc và cơ chế phối hợp nghiên cứu đã thiết lập.

## Texture, Atlas và khả năng tương thích tài nguyên

- Ưu tiên tái sử dụng texture, atlas, sprite frame, model, skeleton, animation và resource loader nguyên bản của Cocos baseline 1.4.4199.
- Phân biệt tài nguyên được nén, đóng gói, mã hóa, thiếu dependency và định dạng chưa được công cụ preview hỗ trợ.
- Không mặc định texture chưa trích xuất được là texture không thể sử dụng trong game.
- Kiểm chứng trực tiếp khả năng nạp và render trên Cocos thông qua MSI. Nếu runtime gốc hỗ trợ định dạng hiện tại, ưu tiên giữ nguyên thay vì chuyển đổi hàng loạt.
- Hoàn thiện liên kết giữa layout, texture, atlas, frame, model, animation và controller. Bảo toàn tọa độ, pivot, anchor, tỷ lệ, độ trong suốt và chất lượng hình ảnh.
- Chủ động kiểm tra và sửa lỗi thiếu texture, sai frame, mất hiệu ứng, sai model, lệch UI và HUD.
- Duy trì manifest tài nguyên tập trung, có thể truy xuất dependency và bổ sung nội dung mới. Chỉ sử dụng phương thức truy cập tài nguyên được phép.
- Không nghiệm thu tài nguyên chỉ dựa trên việc tìm thấy file, kiểm tra checksum hoặc đóng gói thành công. Phải có bằng chứng hiển thị thực tế đối với các tài nguyên được sử dụng trong gameplay.