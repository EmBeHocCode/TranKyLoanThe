# Điều phối Codex, Subagents, nghiên cứu và checkpoint

Áp dụng [AGENTS.md](../AGENTS.md) và [quy trình Goal](Goals/README.md). Một phiên phát triển điều phối một Goal được kích hoạt. Mọi bước bên dưới chỉ áp dụng trong phạm vi này.

### Tiếp nối giữa các phiên và Client Update Analyzer

Đối chiếu checkpoint cuối trong TASKS, lịch sử Git, thay đổi chưa commit, ma trận và việc đang được xử lý trước khi chọn nhánh tiếp theo. Khi đổi phiên, ghi rõ phần đã kiểm và thao tác tiếp theo trên cùng luồng chơi.

Với 放开那三国2, dùng lại [Client Update Analyzer](../Tools/ClientUpdateAnalyzer/README.md) và báo cáo trong `ClientSnapshots` bên dưới thư mục nguồn tham chiếu. Chỉ so sánh tăng dần khi có đầu vào mới được phép. Đối chiếu từng đề xuất trong `reports/TASKS.proposed.md` với source, phiên bản và API hiện có trước khi cập nhật TASKS và ma trận. File chỉ có ở BASE chưa đủ chứng minh thiếu chức năng. Phiên bản script trong APK chưa xác định được Hot Update đang chạy.

Mỗi checkpoint ghi riêng kết quả phân tích, phần đã triển khai và bằng chứng chơi trên MSI theo mã băm APK. Ưu tiên mở thêm luồng chơi có thể kiểm chứng. Giữ riêng tài liệu phân tích, APK và dữ liệu người chơi ngoài Git.

## 1. Main Agent và vòng phân công liên tục

- Main Agent giữ kiến trúc, dependency, ưu tiên, tích hợp, nghiệm thu, checkpoint và Git. Chủ động chia công việc độc lập theo Gameplay/C# Server, Lua/UI/HUD/menu, Config/SQLite, Assets/Texture/Model/Animation, nghiên cứu/QA/Việt hóa. Các nhóm là vai trò linh hoạt, không bắt buộc tạo agent cho từng vai trò.
- Khi còn backlog độc lập và ngân sách phù hợp, ưu tiên 3–4 Subagents song song (linh hoạt khoảng 2–4 hoặc ít hơn tùy dependency, máy và quota). Không giao một đợt rồi mặc định làm tuần tự. Khi agent hoàn thành, kiểm chứng/tích hợp và giao việc kế tiếp hữu ích; Main đồng thời làm phần độc lập, không chỉ đợi.
- Track A (gameplay), B (client) và C (nền tảng) mô tả chuyên môn. Chỉ giao các phần độc lập cần cho tiêu chí của Goal hiện hành. Khi bàn giao, chốt người ghi, phạm vi file, tiến trình thử còn sống, branch, commit, thay đổi chưa commit và bước kế tiếp trước khi đổi phiên.
- Duyệt đến các lá theo CLIENT_STANDARDS.md. Chỉ chuyển cây khi đã nghiệm thu phần khả thi, ghi từng blocker, bằng chứng và điều kiện mở lại trong ma trận và checkpoint. Khi dependency sẵn sàng, quay lại nhánh đó. Không đổi cây chỉ vì xong trang đầu hoặc một tab.
- Mỗi nhiệm vụ phải chỉ rõ mục tiêu gameplay, phạm vi đọc/ghi file, dependency, tài liệu liên quan, quyền và giới hạn, đầu ra mong đợi và tiêu chí kiểm chứng. Ưu tiên implementation/data/config/resource mapping có thể dùng được hoặc nghiên cứu giải blocker cụ thể, không chỉ audit/test/báo cáo chung chung.
- Tách phạm vi ghi; không nhiều agent sửa chung file/class/schema/migration/catalog. Nếu cần, dùng worktree/workspace riêng an toàn; Main tích hợp và xử lý xung đột. Không tạo client/backend/project/implementation song song vô ích. Không giao nhiệm vụ nhỏ/tuần tự nếu chi phí điều phối lớn hơn lợi ích.
- Main hoặc một agent được chỉ định độc quyền build tổng hợp, quản lý host/DB thử chung, MSI, cập nhật checkpoint và Git; mỗi instance MSI chỉ một agent điều khiển tại một thời điểm. Subagents có thể phân tích ảnh/log hoặc chạy test độc lập trong môi trường tách biệt.
- Kết quả agent phải có file/path, thay đổi thực tế hoặc phát hiện cụ thể, nguồn/phiên bản, bằng chứng/test, giới hạn, blocker và bước tiếp theo. Main kiểm tính tương thích, tích hợp Client–Server–Config–DB–Assets, chạy kiểm chứng và chỉ nghiệm thu theo bằng chứng. Không tin báo hoàn thành của agent nếu chưa xác minh.
- Nếu agent gặp blocker, thu kết quả khả thi, ghi điều kiện tiếp tục và chuyển việc độc lập. Khi đạt giới hạn agent/quota hoặc không thể song song an toàn, giảm số agent; không cố duy trì số lượng bằng việc giả hoặc trùng lặp. Mọi agent tuân thủ các quyền cốt lõi và tài liệu chuyên môn liên quan.

## 2. Hai session phát triển và nghiên cứu

- `C:/GameRebuild`: session phát triển là bên duy nhất chịu trách nhiệm sửa source (bao gồm Subagents do Main phân công), build game, quản lý MSI, migration thử, checkpoint và Git.
- `C:/GameAnalysis/OfflineReference`: nơi chia sẻ báo cáo. Session nghiên cứu đọc Lua/config/database/tài nguyên được phép tại C:/GameAssets, APK offline và báo cáo; chỉ đọc C:/GameRebuild khi cần đối chiếu, ghi kết quả ngoài repo. Không thay source, điều khiển MSI, triển khai host hay commit Git từ session nghiên cứu.
- Đọc theo phạm vi cần thiết: SUMMARY.md, REBUILD_OPPORTUNITIES.md, SERVER_MODULES.md, DATABASE_ANALYSIS.md, GAMEPLAY_COVERAGE.csv, APK_ARCHITECTURE.md, OMGPACK_FORMAT.md, SECURITY_REVIEW.md, FILE_INVENTORY.txt. Dùng thêm catalog item/attribute/appearance đã tạo nếu có; không phân tích lại toàn bộ APK/pack khi tài liệu đủ.
- Session phát triển ghi `RESEARCH_REQUESTS.md`: ID/câu hỏi cụ thể, module, baseline, dependency cần giải và bằng chứng cần trả. Session nghiên cứu ghi `RESEARCH_FINDINGS.md`: ID tương ứng, kết quả, file/hàm/bảng/trường, phiên bản, độ tin cậy, nguồn và quyền sử dụng, hạn chế và đề xuất kiểm chứng. Đọc kết quả mới khi mở nhóm việc liên quan hoặc checkpoint. Không giả định hai session tự chia sẻ context hay tự đánh thức nhau qua file.
- Ưu tiên câu hỏi có giá trị: thuật toán thuộc tính/lực chiến, nhân vật chính, EXP/level/unlock, item, tướng, trang bị, đội hình/duyên/trợ trận, skin, skill/buff, battle, Lua/UI và quan hệ dữ liệu. Phân biệt quan sát, thuật toán đã xác minh, suy luận, mock/shortcut và phần chưa biết.
- Đối chiếu offline khác phiên bản với 1.4.4199. Chỉ dùng nguồn được phép, ưu tiên implementation C# độc lập từ yêu cầu đã xác minh. Không copy nguyên backend Python, VPN, cơ chế bảo vệ OPK2, khóa/credentials hoặc dữ liệu chưa được cấp phép. Không vượt bảo vệ để giải blocker; không push báo cáo/tài nguyên riêng nếu chưa có quyền.
- Nghiên cứu không phải điều kiện để dừng cả Goal. Làm các phần đủ dữ liệu, quay lại khi kết quả mới xuất hiện. Không tự bịa định mức hoặc công thức để đi tiếp.

## 3. Trình tự thực thi và tiết kiệm ngữ cảnh/quota

1. Đọc AGENTS.md, checkpoint cuối TASKS.md, blocker liên quan và TARGET_STRUCTURE/SOURCE_STRUCTURE hoặc tài liệu chuyên môn cần thiết; tra ma trận theo module. Sau context compaction khôi phục phạm vi task, tiến độ và agent đang giao. Không đọc toàn bộ lịch sử nếu không cần.
2. Kiểm tra các tiêu chí và dependency của Goal với bằng chứng hiện có. Ghi việc đang làm và còn thiếu trong TASKS.md trước khi triển khai. Chỉ xử lý dependency ngoài phạm vi khi thực sự cần cho tiêu chí hiện tại và ghi rõ lý do.
3. Thực thi code/config/assets và tích hợp dần, kiểm thử trọng tâm. Không lặp phân tích, build hoặc test với input không đổi. Không refactor diện rộng, tách class, tạo project/table/tool chỉ để đúng hình thức; xem đúng Catalog/Repository/Service/partial class liên quan.
4. Nghiệm thu theo GAMEPLAY_STANDARDS/CLIENT_STANDARDS/MSI_TESTING, gom build/kiểm native hợp lý. Kiểm chứng sửa lỗi thật và tái sử dụng bằng chứng phù hợp. Regression khi thay đổi lớn hoặc chốt mốc.
5. Lưu checkpoint; kiểm kết quả agent, giao việc tiếp, quay lại phần tạm hoãn khi điều kiện đã giải quyết. Không tạo vòng lặp audit/test/chỉnh báo cáo không tăng giá trị chơi được.

## 4. Blocker, checkpoint và điều kiện dừng

- Nếu đổi ưu tiên, ghi công việc dở, commit/checkpoint, phần đã xong, phần còn thiếu và bước tiếp theo trong TASKS.md. Sau ưu tiên quay lại task đó, không làm lại phần đã xác minh.
- Dùng PENDING_USER_ACTIONS.md duy nhất cho việc cần người dùng: Action ID, Task ID/module, priority, status, nguyên nhân, phần đã hoàn thành, quyền/thao tác, kết quả mong đợi, dependency, checkpoint và cách tiếp tục. DEFERRED = tạm hoãn; WAITING_USER = cần người dùng; BLOCKED = trở ngại kỹ thuật/dữ liệu. Không ghi bí mật. Gom yêu cầu theo nhóm; không hỏi lại quyền thường trực đã cấp.
- Khi chờ config, APK/MSI nếu thực tế chưa đủ điều kiện, migration thật, host chính hoặc quyền riêng: làm phần độc lập an toàn trước; ghi nguyên nhân, không tìm cách vượt giới hạn. Chỉ mở lại blocker khi prerequisite đổi hoặc người dùng yêu cầu; khi cần hướng dẫn người dùng thao tác, nêu cách xác minh/rollback. Không bỏ qua vĩnh viễn.
- Cập nhật TASKS.md và FEATURE_MATRIX.csv, SOURCE_STRUCTURE.md nếu đổi cấu trúc, PENDING_USER_ACTIONS.md khi cần. Reports/FEATURE_MATRIX.csv chỉ giữ bằng chứng cục bộ; không tạo hệ thống quản lý trùng. Kiểm commit, APK, binary, schema, config/revision; giữ đường lui. Commit/push nhóm thay đổi hợp lệ theo AGENTS.md, không viết lại lịch sử.
- Báo cáo ngắn: chức năng người chơi làm thêm được, lỗi thực tế sửa, module, build/test/native MSI, đường dẫn bằng chứng, commit, blocker và việc tiếp theo. Phân biệt UI_PACKAGED/UI_READY/LOGIC_READY/INTEGRATED/COMPLETED, fixture và baseline; sửa trạng thái cũ nếu bằng chứng chưa đủ.
- Chốt theo mục 7–8 của [quy trình](Goals/README.md). Dừng để chủ dự án nghiệm thu. Chưa có quyết định mới thì không tiếp tục backlog.


## 5. Quản lý dung lượng ổ đĩa và tài nguyên phát triển

Hãy chủ động kiểm tra và xử lý vấn đề dung lượng trước khi tiếp tục các thao tác build nặng.

- Kiểm tra tổng dung lượng, dung lượng đã sử dụng và dung lượng còn trống của các ổ đĩa.
- Quét dung lượng thư mục và file lớn trên ổ C ở chế độ chỉ đọc để xác định nguyên nhân thực tế.
- Kiểm tra C:/GameRebuild, C:/GameAssets, C:/GameAnalysis, Build, Release, Runtime, Logs, Backups, Cache, Temp, bin, obj, APK, ảnh chụp MSI, Git Worktrees, cache công cụ phát triển, Codex, MSI App Player và WSL nếu có.
- Phát hiện các bản build cũ, file tạm, tài nguyên sao chép trùng lặp, workspace không còn sử dụng và các file phát sinh bất thường.
- Chỉ tự động dọn các file tạm và build artifacts thuộc dự án đã xác minh có thể tái tạo, không còn được tiến trình hoặc Subagent sử dụng và không cần thiết cho checkpoint hoặc rollback.
- Không xóa source, tài nguyên gốc, database người chơi, backup cần thiết, khóa ký APK, lịch sử Git, dữ liệu MSI, lịch sử Codex hoặc dữ liệu cá nhân.
- Đối với dữ liệu ngoài phạm vi dự án, chỉ báo cáo dung lượng và đề xuất xử lý; không tự ý xóa.
- Tái sử dụng workspace, APK, build cache và tài nguyên hiện có khi phù hợp. Không tạo bản sao toàn bộ assets hoặc backup dư thừa sau mỗi thay đổi nhỏ.
- Duy trì chính sách lưu giữ build, log, screenshot và backup hợp lý, bảo đảm vẫn có checkpoint ổn định và khả năng rollback.
- Kiểm tra dung lượng trước các lần build, đóng gói, sao lưu lớn và tại mỗi checkpoint.
- Cảnh báo khi ổ đĩa còn dưới 30 GiB hoặc 15% dung lượng. Khi còn dưới 15 GiB, tạm hoãn các thao tác tạo dữ liệu lớn và tiếp tục những công việc nhẹ, an toàn.
- Nếu có ổ D hoặc E còn nhiều dung lượng, đề xuất chuyển build artifacts, cache, runtime thử nghiệm và thư mục phát sinh sang ổ đó thông qua cấu hình đường dẫn. Không tự ý di chuyển dữ liệu gốc hoặc máy ảo MSI.
- Báo cáo ngắn gọn các thư mục chiếm nhiều dung lượng nhất, nguyên nhân, dung lượng trước và sau khi xử lý, cùng những dữ liệu cần người dùng xác nhận.
- Không liên tục quét toàn bộ ổ C. Sử dụng kiểm tra dung lượng có trọng tâm để tiết kiệm thời gian và quota.

Các quy định dung lượng áp dụng cho mọi Goal và Subagent.

Sau khi kiểm dung lượng, tiếp tục phần được giao của Goal hiện hành nếu còn việc.
