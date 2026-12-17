# G05 — Túi đồ, vật phẩm và sử dụng tài nguyên

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G04 có nguồn thưởng thật
- Kết quả cần đạt: Người chơi có đồ kiếm được, xem đúng số lượng, dùng vật phẩm thật và nhận hiệu quả/tiêu hao đúng.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G05.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Tận dụng UI Túi, lọc/tab/details/source, DirectUse, AssetInventory, ItemBag, Reward, Inventory APIs và catalog hiện có. Không tạo túi thứ hai.
- Phân loại theo item template thực tế: consumable, EXP, thể lực, nguyên liệu nâng cấp, tiền tệ dạng item, mảnh tướng/trang bị, trang bị, bảo vật, trang sức, vé, rương thưởng/rương chọn và các nhóm catalog.
- Thực thi vòng đời: nhận từ nguồn G04 → stack/lot/expiry nếu áp dụng → hiển thị → chi tiết/nguồn → sử dụng một/nhiều, bán hoặc mở rương theo rule → consume/apply effect → sync UI/HUD → persist.
- Dùng effect handler theo loại/config, không hardcode từng template. Mỗi loại chưa có hệ thống đích (ví dụ bảo vật nâng cao) được hiển thị đúng và chuyển Goal đích, không báo sử dụng thành công giả. Mảnh dùng ghép ở G06; equip/nâng cấp ở G07.
- Renderer icon, quality frame, size, scale, offset, anchor, crop, aspect; giữ nguyên bytes/atlas và dùng shared renderer có thực, test trên Túi.

## 2. Thứ tự triển khai

1. Chốt danh sách item/effect đầu game từ phần thưởng G04 và catalog; truy nguồn các rule đã có, phát hiện loại chưa hỗ trợ.
2. Kết nối read owned, template metadata, source mapping và UI; phân biệt template tồn tại với item sở hữu. Tận dụng handler use/sell/open-box hiện có.
3. Hoàn thiện các loại dùng được ở giai đoạn này: hồi thể lực, rương cố định/chọn và tài nguyên tiêu hao phù hợp; EXP item và nguyên liệu có cơ chế apply ở G07 nếu dependency cần. Không giả apply.
4. Kiểm số lượng, hạn dùng, stack, capacity nếu áp dụng, request ID, revision, receipt, ownership, rollback; xác minh trường hợp thiếu item/invalid effect.
5. Chơi bằng tài khoản tự kiếm đồ; dùng item, so trước/sau DB, HUD, logout/login và restart. Ghi các effect chưa thuộc phạm vi vào FEATURE_MATRIX.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Túi hiển thị vật phẩm thực sự kiếm được và số lượng đúng, icon/details/source phù hợp catalog.
- [ ] Có ít nhất một vật phẩm sử dụng trực tiếp và một loại rương nếu thuộc tuyến đã chốt, hiệu quả thật và tiêu hao đúng; nếu rương không tồn tại ở tuyến thì ghi rõ bằng chứng phạm vi.
- [ ] Chọn/bán/use nhiều khi cơ chế có áp dụng; không dùng được item không sở hữu hoặc thiếu lượng; retry không consume hai lần.
- [ ] Dữ liệu và HUD đồng bộ sau dùng, reconnect/restart; native acceptance dùng tài khoản chơi tự nhiên.
- [ ] Các nhóm vật phẩm có dependency G06/G07/G12 được phân công rõ; không đánh dấu đã dùng được khi mới render.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không hoàn thiện toàn bộ loại item nâng cao, ghép tướng, nâng cấp tướng/trang bị, mở rộng phó bản, shop. Chỉ làm các dependency thuộc Túi và nguồn đầu game.

## 5. Liên kết phạm vi cũ

Gameplay First VII; Master Goal Inventory, Economy, resource display, items/content, transaction. Mảnh và equip chuyển G06/G07.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G05.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
