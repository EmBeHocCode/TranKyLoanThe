# G02 — Đối chiếu client mới nhất truy cập hợp lệ, cập nhật shell/HUD và lập backlog

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G01 đã được nghiệm thu
- Kết quả cần đạt: Có baseline được khóa phiên bản; client Dev dùng shell/HUD cập nhật đã xác minh và danh sách tính năng mới/thiếu có chủ Goal.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G02.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Tận dụng `Tools/ClientUpdateAnalyzer`, snapshot `C:/GameAssets/ClientSnapshots`, báo cáo `TASKS.proposed.md`, `C:/GameAnalysis/OfflineReference` và manifest hiện có. Không làm lại analyzer.
- Xác định snapshot mới nhất có thể lấy hợp lệ của 放开那三国2 trên MSI. Ghi versionName/versionCode, packaged script, resource revision và Hot Update nếu xác minh được. Không mặc định APK mới nhất = Hot Update mới nhất.
- Kiểm kê Lua/controller/layout/HUD/menu/config/manifest, asset và resource dependency được phép đọc và sử dụng; chỉ trích xuất hoặc tái sử dụng Lua/tài nguyên trong phạm vi quyền được cấp. Không vượt mã hóa, sandbox hoặc cơ chế bảo vệ; nếu thiếu quyền thì dùng báo cáo/quan sát hợp lệ và viết độc lập.
- Tập trung shell: loading, login/character flow hiện có, Lobby, HUD, navigation, menu chính, route và các submenu cần cho G03–G07. Cập nhật những thành phần mới từ snapshot nếu tương thích và được phép; giữ UI gốc hoạt động, Việt hóa phần vừa đụng.
- Đối chiếu toàn cây tính năng ở mức inventory/delta và phân công Goal sở hữu; tính năng mới có nghiệp vụ sâu đưa đúng Goal sau, không biến G02 thành hoàn thiện toàn UI của 305 module hoặc mọi file khác biệt.
- Resource catalog: manifest, checksum, format, dependency, đường dẫn, template/key/name/category, provenance. Giữ nguyên bytes/atlas/pivot/timeline/PLIST/CCZ, resource manager, cache/lazy load/disposal; phân loại logic thay vì di chuyển vật lý tùy tiện. Hoàn thiện các renderer dùng cho shell; phần renderer từng module theo Goal sở hữu.

## 2. Thứ tự triển khai

1. Đọc báo cáo baseline ngày 17/12/2026 và so với Dev mới nhất thực tế. Chạy analyzer incremental nếu snapshot mới, không chạy lại toàn bộ dữ liệu không đổi.
2. Phân loại chênh lệch theo phiên bản, tài nguyên, Lua/layout, UI, config, backend, không đủ căn cứ; ghi danh sách nguồn/chứng cứ, module/route, độ tin cậy, Goal đích.
3. Khóa một reference revision cho Goal; chọn nhóm shell/HUD có thể tích hợp và xác định dependency. Xử lý adapter/controller/resource mapping theo stack hiện có; không tự ghi đè toàn client.
4. Việt hóa, test resource load, mở/đóng, Back, reconnect, menu lock, font, layout và hiệu ứng tại màn hình liên quan trên Dev MSI khi được phép.
5. Chốt danh sách delta; các nhánh gameplay như mua nhanh, nâng sao, tiến cấp, thu hồi, càn quét và đánh giá tướng phải vào Goal phụ trách. Nếu Hot Update không đọc được, giữ blocker và khóa phạm vi snapshot truy cập được; không báo đã cập nhật toàn bộ phiên bản live.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Phiên bản tham chiếu, checksum, nguồn và giới hạn quyền được ghi chính xác; chạy lại snapshot không đổi không nhân đôi.
- [ ] Mỗi delta có căn cứ và Goal đích hoặc trạng thái chưa xác định; không xem số file gốc-only là số tính năng thiếu.
- [ ] Loading/login/lobby/HUD/navigation thuộc phạm vi G02 hoạt động trên Dev; thay đổi nhìn thấy được có bằng chứng native khi được phép; không phá cơ chế mở khóa hay màn hình cũ.
- [ ] Menu mới chưa có backend vẫn giữ giao diện hợp lệ và báo trạng thái chưa hỗ trợ, không phản hồi thành công giả.
- [ ] Các dependency Lua, asset và renderer đã dùng thực tế; checksum không được coi là bằng chứng render.
- [ ] Backlog mới được nhập vào ma trận hiện có, không tạo tracker cạnh tranh. Hot Update chưa xác minh và mục ngoài quyền được ghi riêng.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không mở rộng thành toàn bộ gameplay, không nâng cấp client gốc trên MSI nếu chưa được phép, không đụng vùng dữ liệu Android riêng, không ép tái tạo UI hàng loạt; không tuyên bố toàn bộ client cập nhật mới nhất live khi chưa xác minh.

## 5. Liên kết phạm vi cũ

Master Goal IX.5, XII, XV, resource management, Client Update Analyzer; Gameplay First II, X. Các nhánh chưa tích hợp được gán G03–G14 theo nghiệp vụ.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G02.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
