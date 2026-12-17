# G04 — Phó bản đầu tiên, Battle Engine và phần thưởng thật

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G03 đã nghiệm thu; Main và LC ban đầu hợp lệ
- Kết quả cần đạt: Người chơi mới đánh được các ải thường đầu tiên, có kết quả thật, nhận EXP/tiền/item/mảnh và tiến trình lưu được.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G04.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Điểm vào Campaign thường không phụ thuộc trận tutorial 100001; bảo toàn guard `tutorial_battle_unverified` nếu chưa xác minh, không giả clear hoặc thưởng.
- Dùng CampaignService, Deployment, Victories, DirectWaveReplay, Battle Engine, SqliteAssetRepository.Victories và controller Cocos/Lua hiện có. Tạo luồng begin/resolve/replay hợp lệ nếu thiếu; server không nhận kết quả thắng/sao/phần thưởng tự khai từ client.
- Phạm vi hữu hạn: một tuyến ải đầu game được khóa trước khi làm, đủ để có nguồn tài nguyên, EXP, mảnh tướng và trang bị dùng G05–G07. Tính toán đội hình, đối thủ, lượt, kỹ năng, sát thương, buff đã hỗ trợ, thắng/thua, sao, tiêu hao, thưởng, progression và kết quả. Dữ liệu enemy/reward authored được duyệt nếu baseline thiếu.
- Kết nối Economy/Reward/Inventory, biên nhận, ownership, rollback và chống replay/retry. Hỗ trợ thắng/thua, thiếu thể lực, gate khóa, catalog revision, reconnect và restart. Battle Engine vẫn test độc lập không HTTP/live DB.
- UI chọn chương/ải, bố trận, battle display, reward screen và cập nhật Lobby/HUD dùng runtime hiện có.

## 2. Thứ tự triển khai

1. Chốt tuyến ải đầu game có điều kiện hợp lệ; tìm dữ liệu được phép trong Lua/config/Analyzer/research. Xác định phần baseline thiếu; nếu cần dùng authored rule có provenance, không sửa guard thành auto-win.
2. Nối server từ request vào ải đến battle instance, authoritative fighter snapshot, simulation và kết quả. Xử lý mất kết nối/retry, giữ server authority.
3. Nối settlement thật với phí, phần thưởng, EXP/level, wallet/item/fragment/equipment và progress trong DB. Bảo toàn revision và receipts.
4. Kết nối controller hiển thị kết quả/trận/thưởng. Giữ UI bản gốc được phép; test đầu vào bằng chính tài khoản G03 không cấp đồ thủ công.
5. Chạy native và regression, xác minh tài nguyên đạt được đủ để có đường đi tới Goal sau (không cần hoàn thiện toàn bộ túi/ghép tướng trong G04).

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Tài khoản mới vào được tuyến ải đã khóa mà không cần tutorial, không cần sửa tay DB.
- [ ] Server mô phỏng và quyết định thắng/thua thực; replay/kết quả phù hợp phạm vi hỗ trợ, client hiển thị trận và thưởng.
- [ ] Có nguồn nhận EXP, tiền, item và ít nhất nguồn mảnh/tài nguyên đầu game đã cấu hình; credit vào DB, đồng bộ HUD.
- [ ] Phí, gate, số sao, progress, repeat/retry, chống thưởng trùng và rollback có test; thua/thiếu thể lực có phản hồi đúng.
- [ ] Có bằng chứng chơi native Dev và persistence; nếu không có quyền native, không gọi là hoàn tất nghiệm thu.
- [ ] Dữ liệu authored và baseline được phân biệt, cân bằng đủ để tuyến đầu khả thi; không dùng fixture làm gameplay release.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không làm toàn bộ chapter/raid, sweep cao cấp, tất cả buff/skill, PvP, shop, guild. Các mở rộng thuộc G09/G12/G13. Không yêu cầu bắt buộc hoàn tất tutorial.

## 5. Liên kết phạm vi cũ

Gameplay First VIII và XIII (trận, phần thưởng); Master Goal VII, Campaign/Dungeon, Battle Engine, Economy, server authority và reward persistence.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G04.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
