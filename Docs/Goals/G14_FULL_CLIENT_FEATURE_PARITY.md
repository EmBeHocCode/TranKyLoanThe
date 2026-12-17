# G14 — Hoàn thiện cây tính năng client, HUD mới, tài nguyên và Việt hóa

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G02 và G03–G13 đã nghiệm thu, các blocker còn lại có quyết định rõ
- Kết quả cần đạt: Các nhánh còn thiếu của snapshot đã khóa được tích hợp theo client–server, có bằng chứng UI/native và Việt hóa.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G14.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Dùng danh mục delta G02, baseline 1.4.4199, Analyzer reports và FEATURE_MATRIX để rà các parent/child chưa đạt, bao gồm route không có trong Dev/screenshots, UI/HUD/menu/submenu/tab/dialog/animation/audio/notification/setting/unlock/navigation.
- Với mỗi tính năng: reuse Lua/config/layout/resource hợp lệ nếu có quyền; viết adapter/server/db cần thiết, không chỉ package UI; nếu nguồn bảo vệ/không được phép thì ghi blocker, dùng giải pháp độc lập hợp lệ khi được duyệt. Không ghi đè Dev hàng loạt.
- Hoàn thiện resource library logic: icons, portraits, fullbody/models/skins, monsters/NPC/maps, UI, animation/effects, audio/font; manifest, dependencies, render evidence, shared settings theo từng context, không resize phá hủy, preserve atlas/frame/pivot/timeline.
- Việt hóa tập trung Config/Localization, giữ ID/placeholders/markup/color code, font dấu tiếng Việt, clipping/wrap/button size; kiểm hình ảnh có chữ bằng overlay hợp lệ. Dịch tên tướng/item/skill/quest/dialog/system message; tutorial không bắt buộc.
- Khóa snapshot target và feature list, không đòi mọi bản update tương lai trong cùng Goal. Nếu có bản mới giữa chừng, ghi vào backlog chu kỳ sau. Goal con theo từng cây nếu cần, gate riêng, tránh một Goal vô hạn.
- Xử lý các blocker UI/logic từ ma trận, bao gồm các nhánh Analyzer còn tồn tại. Không tuyên bố exact parity live khi Hot Update không xác minh.

## 2. Thứ tự triển khai

1. So khớp source/Dev build/feature matrix với target snapshot và report G02; lọc nhánh đã thực sự tích hợp, không audit lại toàn dự án.
2. Chốt danh sách residual theo parent/child, owner Goal con, evidence, authorization và dependency. Ưu tiên các nhánh ảnh hưởng player-facing và regression.
3. Tích hợp từng nhóm đầy đủ: resource+Lua+UI → API/rule/DB nếu cần → unlock → test native → localization; giữ feature chưa hỗ trợ hiển thị hợp lệ, không thay bằng màn demo.
4. Rà tài nguyên/format/dependency/cache và các màn trước đó, font/diacritics, nhiều tỷ lệ màn hình khi có. Đối chiếu ảnh native được phép theo đúng build hash.
5. Chốt ma trận toàn bộ target: UI_PACKAGED/UI_READY/LOGIC_READY/INTEGRATED và blocker; freeze release candidate cho G15, ghi snapshot mới vào chu kỳ sau.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Mọi feature/child thuộc target được phân loại, có trạng thái và evidence; không có nhánh mất dấu.
- [ ] Các nhánh bắt buộc trong scope tích hợp đầy đủ, điều hướng, thao tác và UI/HUD thật, native evidence; không coi checksum/mock là render.
- [ ] Việt hóa trong scope đọc được, font/placeholder/format/lay out được kiểm.
- [ ] Resource mappings, render settings và dependencies hoạt động; tài nguyên gốc nguyên vẹn, không sử dụng trái quyền.
- [ ] Goal con đạt gate; các thiếu sót ngoài quyền hoặc chưa có evidence giữ đúng trạng thái. Không gọi full parity nếu còn thiếu.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không chạy theo bản cập nhật không giới hạn; không khởi động lại G01–G13. Không tự coi UI_READY là INTEGRATED hoặc gắn nhãn mọi file khác biệt là tính năng thiếu.

## 5. Liên kết phạm vi cũ

Master Goal IX.5, XII, XV, resource management và localization; Gameplay First II, X, XI. Đối chiếu toàn bộ residual I–XIV/A1–A7/XV và ma trận thực tế.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G14.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
