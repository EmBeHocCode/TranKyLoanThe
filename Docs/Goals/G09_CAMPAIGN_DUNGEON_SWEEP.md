# G09 — Mở rộng phó bản, chiến đấu và càn quét

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G07–G08 đã nghiệm thu
- Kết quả cần đạt: Người chơi có nhiều tuyến PvE và nguồn tài nguyên/mảnh ổn định; càn quét và giới hạn kỳ hoạt động.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G09.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Mở rộng Campaign/Dungeon theo các chapter/ải/mode đã xác minh và được khóa scope. Bao gồm gate level/stage/peak force, đối thủ, battleGrid, nhiều wave, turns/skills/buffs/targets/effects, condition thắng thua, sao, replay, history.
- Hoàn thiện các cơ chế Battle Engine còn thiếu theo actual dependency; deterministic RNG, thứ tự tính, làm tròn, kiểm thử Lua parity/verified traces khi có, không tuyên bố parity nếu thiếu nguồn.
- Chi phí vào/thắng/thua, lượt, daily/period reset, chapter reward/milestone, drop, sweep đơn/nhóm/nhanh, vé, thể lực, điều kiện sao và nguồn mảnh/item; giải quyết guard `drops_unverified` theo evidence hoặc authored rules hợp lệ.
- Kết nối UI map/chapter/stage/lineup, nguồn nhận item/mảnh, replay và thưởng. Các gate phụ thuộc màn khác phải đồng bộ server/client.
- Không bắt buộc exact original server parity; dữ liệu authored rõ nguồn được duyệt. Các boss/PvP/social ở G13.

## 2. Thứ tự triển khai

1. Chốt danh sách chapter/dungeon/mode cho Goal này từ matrix và Analyzer; xác định rule, data, dependency và các điểm không thể xác minh.
2. Hoàn thiện engine và settlement cho wave/condition thuộc scope; không nhận client verdict. Bảo toàn trận đã chạy G04 và kết quả cũ khi revision thay đổi.
3. Hoàn thiện source drop/milestone/attempts/reset/sweep có biên nhận, xử lý giờ server và transaction. Đồng bộ phần thưởng với Túi/EXP/Formation.
4. Nối UI, source links và càn quét trên Dev; test gate trước/đúng/sau, đủ/thiếu tài nguyên, thắng/thua, repeated request.
5. Kiểm native hành trình từ tuyến đầu sang tuyến mới, kiểm persistence/replay và regression engine.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Các ải/mode trong scope đã khóa có battle, reward, progress thật; không chỉ mở được map.
- [ ] Càn quét đơn/nhóm/nhanh theo rule áp dụng, drop thật và không vượt lượt/chi phí/gate; nguồn mảnh điều hướng chính xác.
- [ ] Engine test độc lập, thắng/thua, wave, RNG, replay theo phạm vi; thiếu parity original ghi riêng.
- [ ] Daily/reset và milestone nhất quán sau reconnect/restart; native test có log/DB/ảnh phù hợp.
- [ ] G04–G07 không regression, config pipeline G08 được dùng.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không mở sang toàn bộ PvP/bang/boss nâng cao hay các hệ thống giao dịch shop. Không kéo dài việc nghiên cứu trận gốc khi có cơ chế độc lập đã duyệt.

## 5. Liên kết phạm vi cũ

Master Goal VII, Campaign/Dungeon, Battle Engine, replay, resource/reward; Gameplay First VIII. Analyzer: càn quét kiếm mảnh.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G09.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
