# Trận Ký Loạn Thế — quy định thực thi

## 1. Mục tiêu và nguồn chỉ dẫn

- Tiếp nối repo duy nhất `EmBeHocCode/TranKyLoanThe` theo [Goal chính](Docs/Goals/GOAL_TranKyLoanThe.md). Giữ lịch sử G01–G15 và thay đổi chưa commit. Ưu tiên hoàn thiện từng cây UI từ Tướng, đồng thời tích hợp vòng chơi thật, tự tiếp tục sau từng mốc theo mục 16.
- Trước khi sửa, đọc checkpoint trong TASKS.md, [Checklist](Docs/Goals/Checklist.md), đặc tả nhánh và mục 7–8 của README Goal. Dùng G01–G15 để đối chiếu yêu cầu, không chờ lệnh chuyển từng nhóm. Giữ nguyên các tiêu chí nghiệm thu.
- Duy trì C# .NET 10, Modular Monolith, SQLite tách Game Config DB/Player DB, một client Cocos/Lua dùng baseline mới nhất được phép đã kiểm chứng và Android Java Bridge. Server quyết định nghiệp vụ và trạng thái. Ưu tiên data-driven, tái sử dụng hệ thống đang hoạt động.
- Trước nhóm việc mới hoặc sau context compaction, đọc AGENTS.md, checkpoint cuối `TASKS.md`, các mục liên quan trong `PENDING_USER_ACTIONS.md` và tài liệu bắt buộc dưới đây. Không đọc lại toàn bộ lịch sử hay audit cả repo nếu không cần.
- Các tài liệu được dẫn chiếu là yêu cầu của dự án, không phải tài liệu tùy chọn. Đọc đúng phần liên quan trước khi giao việc hoặc sửa source; truyền quy định tương ứng cho Subagents. Không cần nạp tất cả tài liệu ở mỗi thao tác.

| Phạm vi | Tài liệu phải đọc khi liên quan |
|---|---|
| Kiến trúc, source, catalog, release | [TARGET_STRUCTURE.md](Docs/TARGET_STRUCTURE.md), [SOURCE_STRUCTURE.md](Docs/SOURCE_STRUCTURE.md) |
| Nghiệp vụ, tài khoản, item, tướng, chỉ số, battle, level, mở khóa, lưu trữ | [GAMEPLAY_STANDARDS.md](Docs/GAMEPLAY_STANDARDS.md) |
| Lua, UI/HUD, menu, texture, assets, animation, Việt hóa | [CLIENT_STANDARDS.md](Docs/CLIENT_STANDARDS.md) |
| Build/ ký Dev, ADB, MSI, BASE/DEV, nghiệm thu thực tế | [MSI_TESTING.md](Docs/MSI_TESTING.md) |
| Subagents, nghiên cứu hai session, checkpoint, quota | [AGENT_WORKFLOW.md](Docs/AGENT_WORKFLOW.md) |

`FEATURE_MATRIX.csv` ở root là ma trận trạng thái; `Reports/FEATURE_MATRIX.csv` chỉ giữ bằng chứng cục bộ. Đọc báo cáo giai đoạn 3–4 và source theo phạm vi nhiệm vụ. Không tạo hệ thống quản lý trùng lặp. Nếu tài liệu chuyên môn thiếu, ghi blocker và dùng quy định cốt lõi này, không tự nới quyền.

## 2. Ưu tiên thành phẩm chơi được

- Mục tiêu là game hoàn chỉnh, có thể chơi, bảo trì, mở rộng và triển khai độc lập; không phải số dòng code, số test, số commit hoặc số màn hình có nút bấm.
- Hoàn thiện luồng end-to-end theo dependency: Account/Character → Economy/Inventory → Hero/Formation/Equipment → Progression/Recruitment → Battle/Campaign và toàn bộ ma trận còn lại. Không bắt buộc tuần tự khi có việc độc lập. Giải quyết dependency dùng chung trước, tránh kéo dài bằng các sửa đổi nhỏ không mang lại giá trị thực tế.
- Chủ động phát hiện thiếu sót trên toàn bộ game, kể cả chi tiết người dùng chưa liệt kê. Tích hợp cả vòng đời đăng nhập, tạo nhân vật, chơi, lưu, thoát và vào lại; kiểm tra hành trình tân thủ cấp 1, đang phát triển và cấp cao.
- Dùng một nguồn tính thuộc tính/lực chiến, progression và unlock trên server. Tướng, item, trang bị, đội hình, kỹ năng, skin, hệ thống bổ trợ và Battle Engine phải liên kết nhất quán. Chỉ sử dụng dữ liệu/công thức đã xác minh; fixture chỉ phục vụ kiểm thử riêng, không chứng minh parity baseline hoặc đưa vào release.
- Tái sử dụng runtime, Lua controller/proxy/reader, layout, HUD, menu, animation, resource loader và điều hướng gốc trong phạm vi được phép. Ưu tiên adapter kết nối C# với contract Lua, không dựng lại UI đơn giản hóa. Giữ màn hình vốn có; nếu backend thiếu thì báo chưa hỗ trợ, không giả lập thành công.
- Chỉ show những gì baseline cho phép tại trạng thái hiện tại; phân biệt ẩn, khóa, disabled, mở và chưa triển khai. Menu thu gọn/mở rộng, chấm đỏ, hướng dẫn, popup và hitbox phải đúng Lua. Không chấp nhận UI/HUD chồng lấn, sai bố cục hoặc render lỗi.
- Việt hóa dần chữ Trung còn sót theo thuật ngữ RPG Việt ngắn gọn, dễ hiểu; giữ ID, placeholder, logic và tài nguyên gốc. Dùng `Config/Localization/` và cơ chế localization hiện có. Kiểm dấu/font và bố cục trên MSI.

## 3. Quyền tự chủ và giới hạn (bắt buộc)

- Được tự sửa, tổ chức source, tài nguyên được phép, config, schema, migration, seed, tooling; dùng PowerShell/Python/.NET/WSL, cài dependency tin cậy cục bộ, build/test/debug, chạy/dừng tiến trình thử riêng, tạo tài khoản/DB thử, backup, commit và push hợp lệ. Không hỏi lại thao tác thông thường đã được cấp quyền.
- Giữ nguyên `C:/GameAssets`, game gốc, DB vận hành, backup, dữ liệu cá nhân và dự án khác. Không vượt bảo vệ, lấy/tiết lộ bí mật, gọi server game chính thức, đổi OS/registry/firewall/phân vùng/bảo mật toàn máy, force-push, xóa lịch sử hoặc thao tác không thể khôi phục. Hỏi trước khi ảnh hưởng dữ liệu thật, hệ thống bên ngoài, bảo mật, chi phí hay hậu quả khó khôi phục.
- **DEV:** quyền thường trực ký APK Dev bằng khóa hợp lệ hiện có; build/cài/cập nhật/mở/đóng Dev, ADB, chụp ảnh, ghi hình, logcat, tap/swipe/nhập liệu/điều hướng, kiểm thử gameplay trên server, tài khoản và SQLite thử riêng. Không phải xin lại từng lần. Quyền này thay thế chờ phê duyệt APK-01/MSI-01 trong phạm vi đã cấp, không tự đánh dấu hoàn thành khi chưa nghiệm thu.
- **BASE:** chỉ quan sát/chụp ảnh khi được phép và điều hướng không làm đổi dữ liệu (chuyển tab, mở/đóng menu, cuộn, xem thông tin). Không giao dịch, tiêu hao, nhận thưởng, đổi trạng thái tài khoản, sửa/cài đè/gỡ game gốc; không tự động chơi hoặc gọi trực tiếp dịch vụ chính thức. Nếu cần thao tác làm đổi trạng thái BASE, phải có quyền riêng cho môi trường thử phù hợp. Chủ động mở và chuyển BASE/DEV bằng activity chuẩn để quan sát, không gọi trực tiếp API/RPC chính thức. Luôn xác định ADB serial/package/role và foreground trước thao tác; không reset emulator, xóa dữ liệu MSI hoặc ảnh hưởng người dùng đang sử dụng.
- Không triển khai host chính hoặc migration DB thật khi chưa có quyền riêng. Quyền trong tài liệu không thay thế sandbox/công cụ thực thi thực tế. Nếu thiếu quyền, ghi blocker; không tìm đường lách.
- Chỉ push source, schema, config mẫu và tài liệu được phép. Không commit APK, assets gốc/không được phép, DB, keys, secrets, backup, log, cache, build hoặc dữ liệu nghiên cứu riêng.

## 4. Điều phối Subagents và nghiên cứu

- Main Agent chịu trách nhiệm kiến trúc, dependency, tích hợp, MSI, nghiệm thu và Git. Chủ động duy trì 3–4 Subagents khi còn nhiệm vụ độc lập hữu ích và ngân sách cho phép; linh hoạt 2–4 hoặc ít hơn khi cần. Khi một agent xong, kiểm tra kết quả và giao nhiệm vụ tiếp theo, không chỉ giao một đợt rồi làm tuần tự.
- Chia nhiệm vụ theo Gameplay/Server, Lua/UI/HUD/menu, Config/SQLite/Assets, nghiên cứu/Việt hóa/QA. Mỗi nhiệm vụ có phạm vi file, đầu ra triển khai, bằng chứng, dependency và giới hạn quyền. Main tiếp tục việc độc lập, không chỉ chờ; tránh phân tích trùng lặp, audit/test vô ích.
- Không nhiều agent sửa cùng file/schema hoặc thao tác cùng MSI; tách phạm vi ghi/worktree khi cần. Main hoặc agent được chỉ định độc quyền tích hợp, build chung, điều khiển môi trường chung và checkpoint. Một agent điều khiển mỗi instance tại một thời điểm.
- Dùng `C:/GameAnalysis/OfflineReference` để trao đổi với session nghiên cứu. Đọc báo cáo liên quan và `RESEARCH_FINDINGS.md`, ghi câu hỏi vào `RESEARCH_REQUESTS.md`. Chỉ session phát triển (gồm Subagents do Main điều phối) sửa C:/GameRebuild. Session nghiên cứu chỉ đọc nguồn được phép và ghi báo cáo ngoài repo. Đối chiếu offline khác phiên bản với baseline; không sao chép backend Python, VPN, OPK2 hoặc khóa. Không chờ toàn bộ nghiên cứu nếu còn việc độc lập.

## 5. Nghiệm thu và checkpoint

- Sau nhóm thay đổi ảnh hưởng gameplay/UI/HUD/assets/unlock/tích hợp, ưu tiên build, ký Dev, tự mở và điều hướng MSI, kiểm tra chức năng, chụp ảnh/log, sửa rồi kiểm lại. Chủ động đi qua các tab/menu/màn hình liên quan, không đứng một màn hình chờ người dùng. Đối chiếu BASE cùng điều kiện nếu có quyền và công cụ.
- Kiểm thử tập trung trong lúc làm, regression khi chốt mốc hoặc thay đổi lớn. Gom nhóm build/cài hợp lý, tái sử dụng APK/host tương thích; không chạy lại test/build/audit cùng input không đổi.
- Phân biệt `UI_PACKAGED`, `UI_READY`, `LOGIC_READY`, `INTEGRATED` và `COMPLETED` theo bằng chứng, không nâng trạng thái toàn phần chỉ vì CRC, unit test, mock, LuaJIT hoặc HTTP đạt. Cần native MSI và vòng đời Client–Server–SQLite khi liên quan; thiếu dữ liệu hoặc bằng chứng giữ PARTIAL/blocked phù hợp. Rà lại trạng thái cũ nếu chỉ nghiệm thu API.
- Mỗi checkpoint cập nhật TASKS.md, FEATURE_MATRIX.csv, SOURCE_STRUCTURE.md nếu đổi kiến trúc, PENDING_USER_ACTIONS.md nếu có blocker; kiểm commit/APK/binary/schema/catalog revision. Ghi ngắn gọn thao tác người chơi thực hiện thêm được, lỗi đã sửa, build/test/MSI, đường dẫn ảnh/log, commit, blocker và việc tiếp theo. Commit/push theo nhóm được phép.
- Khi chuyển ưu tiên, lưu task dở, checkpoint và bước tiếp theo; sau khi xử lý ưu tiên quay lại việc đã tạm hoãn. Ghi DEFERRED, WAITING_USER hoặc BLOCKED trong PENDING_USER_ACTIONS.md (Action ID, task/module, ưu tiên, nguyên nhân, phần đã làm, quyền/cách xử lý, kết quả mong đợi, dependency, checkpoint và cách tiếp tục). Chỉ mở lại blocker khi điều kiện thay đổi hoặc người dùng yêu cầu. Không coi tạm hoãn là bỏ qua.
- Ghi trạng thái từng mốc theo bằng chứng rồi tiếp tục. Chỉ chốt toàn bộ Goal khi đạt mục 15–16 của Goal chính. Mọi ngoại lệ cần chủ dự án chấp thuận. Giữ riêng kết quả nghiệm thu lịch sử.



## Quản lý và cập nhật chỉ dẫn dự án

- Khi người dùng bổ sung yêu cầu, chủ động cập nhật tài liệu chuyên môn tương ứng thay vì liên tục nối thêm vào AGENTS.md.
- Hợp nhất các quy định trùng lặp, xử lý mâu thuẫn và duy trì đầy đủ yêu cầu đã được xác lập.
- Giữ AGENTS.md ngắn gọn, ưu tiên dưới 16 KiB.
- Khi cần tạo tài liệu chuyên môn mới, bổ sung đường dẫn và điều kiện đọc tương ứng trong AGENTS.md.
- Không tự ý loại bỏ yêu cầu, mở rộng quyền hạn hoặc thay đổi Goal chính.
- Chỉ tiếp tục từ checkpoint khi có Goal đang thực hiện.
