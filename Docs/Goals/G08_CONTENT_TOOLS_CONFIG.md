# G08 — Catalog, công cụ thêm nội dung và dữ liệu dễ chỉnh sửa

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G07 đã nghiệm thu
- Kết quả cần đạt: Developer thêm/sửa item, tướng, trang bị và rule bằng config/resource qua công cụ hiện có, không sửa C# mỗi template.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G08.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Hoàn thiện data-driven pipeline: Add Resource → Template ID → Resource Mapping → Attributes/Rules → Validator → Importer → Game Config DB + revision → Client/Server sync → gameplay verification.
- Phân biệt config tĩnh, player data và vận hành; template/instance ID, content_templates và catalog hiện có. Một nguồn truth, không thêm DB/công cụ cạnh tranh.
- Tổ chức `Config/Gameplay` theo module (Characters, Heroes, Items, Equipment, Skills, Buffs, Attributes, Monsters, NPCs, Battle, Campaign, Dungeon, Recruitment, Rewards, Shop, Mission, Achievement, Activities, VIP, Guild, Arena, Unlocks); JSON/CSV/restricted SQL tùy schema hiện hữu, không bắt buộc mọi thư mục rỗng.
- Baseline/Authored/Fixture tách biệt, có provenance/revision, validation ID/ref/compatibility, migration, seed, backup, rollback. Không đưa fixture vào release.
- Hoàn thiện Content Importer/Exporter/Validator/Versioning, Asset Manifest và Resource Mapping. Hỗ trợ logical categories, dimension/format/hash/dependency, missing/corrupt/duplicates, shared render settings. Giữ tài nguyên gốc bất biến.
- GM/admin đồ họa không bắt buộc theo Master Goal cũ; nếu owner muốn mở riêng sau. Ưu tiên CLI/workflow thật và tài liệu thao tác nhanh.

## 2. Thứ tự triển khai

1. Kiểm catalog và công cụ hiện có, chọn thiếu sót thật. Chuẩn hóa nguồn nhập, export, validate và revision; không chuyển stack.
2. Làm ví dụ thực có kiểm: một item dùng được, một hero ghép được, một equipment mặc được, dùng cơ chế gameplay có sẵn; dùng dữ liệu authored được duyệt và tài nguyên được phép/độc lập.
3. Kiểm mapping/render trên Inventory/Roster/Formation/Equipment/Details/Lobby/Battle/Rewards/Shop đã có hoặc ghi dependency Goal sở hữu; không resize gốc hàng loạt.
4. Thử import hợp lệ, từ chối invalid ID/ref/format, rollback revision và đồng bộ client/server; bảo đảm dữ liệu player không bị reset.
5. Viết hướng dẫn ngắn tại tài liệu công cụ hiện có và cập nhật provenance/revision. Chốt các catalog nâng cao để Goal sau mở rộng bằng chính pipeline này.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Ví dụ thêm item/tướng/trang bị thực sự nhập được, load, render và tương tác theo cơ chế có sẵn; không sửa C# cho từng template.
- [ ] Import/export/validate/revision/rollback hoạt động, test invalid content và catalog mismatch.
- [ ] Resource mapping và renderer áp dụng setting thật, dữ liệu gốc không đổi; cấu hình và DB player tách biệt.
- [ ] Có hướng dẫn cập nhật nội dung, nguồn dữ liệu và dấu vết kiểm thử. Fixture không được phát hành.
- [ ] Không thêm công cụ song song; các Goal sau có thể dùng lại pipeline.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không tạo GM GUI, không refactor toàn project lần hai, không nhập hàng chục nghìn file không có dependency, không đòi mọi module tương lai phải có catalog hoàn chỉnh ngay.

## 5. Liên kết phạm vi cũ

Master Goal resource management, data-driven architecture, content workflow, migration/revision, Config/Gameplay và examples; Gameplay First IX.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G08.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
