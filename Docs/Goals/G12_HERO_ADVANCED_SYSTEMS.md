# G12 — Hệ thống tăng lực chiến nâng cao và các nhánh Tướng còn thiếu

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G07–G11 đã nghiệm thu
- Kết quả cần đạt: Các nguồn tăng sức mạnh nâng cao trong scope hoạt động, có thuộc tính và LC thật, có nguồn nhận và thao tác hoàn chỉnh.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G12.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Duyên tướng, trợ trận, kỹ năng, thiên phú, thức tỉnh, thiên mệnh, thời trang, minh giám, bảo vật, trang sức, thần thú và các nguồn thuộc tính khác nếu thực sự có trong baseline/snapshot được phép; xác định từng parent/child từ feature matrix, không bịa tên hệ thống không có.
- Hoàn thiện nâng sao/tiến cấp tự động còn lại, thu hồi/tái sinh, hoàn trả tài nguyên, tẩy luyện, đánh giá tướng và các nhánh Tướng bị chặn theo Analyzer. Kiểm `hero_recycle.lua` source khác APK lịch sử; xác minh hash bản hiện tại, không giả định source đang cài.
- Gắn mọi nguồn thuộc tính vào cùng Attribute Engine/Combat Power và battle snapshot, thứ tự, cap, conditional, flat/percent/final, catalog revision. Không lấy quyền sở hữu từ preview, không cấp thưởng giả.
- Nguồn nhận, tiêu hao, grant, upgrade, equip/unequip, thời hạn, ownership, retry, rollback, UI/HUD, model/animation/effect, localization; tái sử dụng code đã có từ G05–G08.
- Vì scope rộng, chốt danh sách module/nhánh theo dependency khi bắt đầu. Nếu quá lớn, chia Goal con G12a/G12b... với gate và nghiệm thu từng phần do chủ dự án duyệt, không nhảy sang G13 khi còn gate bắt buộc.

## 2. Thứ tự triển khai

1. Đọc Analyzer/matrix và research về các nguồn FC; xác định nguồn đang support, nguồn chưa có rule và state đang bị chặn.
2. Làm từng nhóm phụ thuộc: ownership/nguồn nhận → thao tác tiêu hao/gắn/nâng cấp → attributes/FC → UI → native. Ưu tiên những nhóm đã có code nhưng thiếu giao dịch.
3. Hoàn thiện thu hồi, auto, nâng sao, đánh giá theo quyền/điều kiện và rule; không nhầm UI với nghiệp vụ. Bảo toàn Main, đội hình, gear và transaction.
4. Test từng nguồn FC trước/sau, nhiều nguồn phối hợp, điều kiện kích hoạt/hết hạn, rollback và battle consistency.
5. Nghiệm thu trên Dev bằng nguồn nhận hợp lệ; nếu hệ thống cấp cao không thể đạt nhanh, có thể dùng fixture test kỹ thuật riêng nhưng không thay nghiệm thu native với state có nguồn hợp lệ.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Mỗi module thuộc scope có vòng đời nguồn nhận/sở hữu/thao tác/tiêu hao/hiệu quả/persist đầy đủ.
- [ ] Nhánh Analyzer được xử lý hoặc blocker xác định chính xác, không đánh dấu complete khi chỉ có UI; các Goal con được nghiệm thu trước khi đóng G12.
- [ ] Thuộc tính và tổng LC từ các nguồn đã hỗ trợ khớp battle/UI/HUD, không trùng hoặc bỏ nguồn khi đổi trạng thái.
- [ ] Hiển thị model/animation/texture/renderer, UI, localization và điều kiện mở khóa đúng trong native evidence.
- [ ] Retry, ownership, expire, reset, rollback và regression tuyến đầu đạt.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không làm PvP/bang/xếp hạng, không viết lại toàn bộ Attribute Engine hoặc gear/inventory đã đạt. Không chạy nghiên cứu vô hạn cho mọi formula gốc nếu có quy tắc authored được phê duyệt.

## 5. Liên kết phạm vi cũ

Master Goal advanced Hero/Progression/Attributes, UI hierarchy, rendering; Gameplay First IV, VI, XI. Analyzer: nâng sao, tiến cấp tự động, xác nhận thu hồi, gửi đánh giá tướng.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G12.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
