# G06 — Kiếm mảnh, ghép tướng, sở hữu và xếp đội hình

**Goal độc lập cho Codex · Trận Ký Loạn Thế**

- Workspace: `C:/GameRebuild`
- Repository: https://github.com/EmBeHocCode/TranKyLoanThe
- Điều kiện bắt đầu: G03–G05 đã nghiệm thu
- Kết quả cần đạt: Từ tài khoản mới, tự kiếm đủ mảnh, ghép ra tướng và đưa vào ô hợp lệ; đội hình và LC cập nhật.

Đọc `Docs/Goals/README.md` (quy tắc chung), `AGENTS.md`, checkpoint liên quan trong `TASKS.md`, `FEATURE_MATRIX.csv`, `PENDING_USER_ACTIONS.md` và tài liệu được AGENTS chỉ định. Kiểm tra trạng thái Git thực tế. **Chỉ thực hiện G06.** Không kích hoạt lại Master Goal toàn khối. Không tự chuyển sang Goal kế tiếp.

## 1. Phạm vi bắt buộc

- Tận dụng UI Tướng, tab Tướng/Mảnh, BagSoulPanel, details, source links, ComposeFragments, AssetCatalog, Inventory, Hero, Formation và controller hiện có.
- Tách Hero Template, Fragment Item, Hero Instance, Formation Slot, Battle Position. Catalog không phải ownership. Main được tạo G03; các tướng khác ưu tiên ghép mảnh, không cấp sẵn đại trà; chiêu mộ ngẫu nhiên G10.
- Nguồn mảnh: ít nhất một ải hoặc nguồn hợp lệ có thể đạt bằng tài khoản mới; hiển thị nguồn, điều hướng, càn quét cơ bản nếu gate đã mở. Hoàn thiện các điều kiện sao/lượt/ticket/stamina/drop/receipt của sweep dùng trong vòng đầu; mở rộng sweep G09.
- Ghép theo composit_id/template/định mức xác minh hoặc authored được duyệt; kiểm capacity, ownership, quantity, transaction, revision, retry/rollback. Cập nhật roster, details, kỹ năng và thuộc tính.
- Đưa tướng sở hữu vào ô mở khóa; thay/đổi/rút, quy tắc prototype trùng và trang bị bám ô nếu áp dụng; giữ Main và phân biệt bố trận. Tính lại LC phần đội hình theo cơ chế G03, mở rộng nguồn ở G07/G12.

## 2. Thứ tự triển khai

1. Chốt một tướng không phải Main và nguồn mảnh sớm; rà catalog và Analyzer, tránh chọn đường dẫn chưa thể mở. Nếu nguồn baseline thiếu, dùng cấu hình độc lập đã duyệt.
2. Nối nguồn thưởng/càn quét hợp lệ với túi mảnh; hoàn thiện UI đếm sở hữu, yêu cầu và nguồn. Không chỉ ghi số lượng cục bộ.
3. Sử dụng ComposeFragments hiện có, sửa dependency thiếu; bảo đảm chỉ tiêu mảnh khi tạo thành công Hero Instance.
4. Nối roster và formation candidates, placement/swap/remove/lineup, trạng thái khóa và LC. Kiểm snapshot/revision stale và UI back/reopen.
5. Kiểm thử chuỗi tài khoản G03 → G04 → kiếm mảnh đủ → ghép → vào đội; kiểm sai ID, thiếu mảnh, túi đầy, không sở hữu, ô khóa, retry và restart.

## 3. Cổng nghiệm thu (Definition of Done)

- [ ] Tài khoản mới tự kiếm đủ mảnh thông qua gameplay, xem đúng nguồn và số lượng; không GM/SQL.
- [ ] Ghép ra tướng thật, mảnh giảm đúng, roster/DB/receipt khớp, retry không cấp trùng.
- [ ] Đặt tướng ở ô đã mở, đổi/rút theo rule; Main không biến mất, bố trận và Lobby/Formation đồng bộ.
- [ ] Kiểm càn quét ở gate hợp lệ nếu thuộc tuyến; không giả thắng, không rơi thưởng khi chưa đáp ứng điều kiện.
- [ ] Thuộc tính/LC đội hình tính lại theo các nguồn đang hỗ trợ, giữ persistence và bằng chứng native.
- [ ] Nhánh Tướng ngoài phạm vi (nâng sao, thu hồi, đánh giá, nguồn đặc biệt) được gán Goal đích chứ không bị quên.

Các mục không khả thi phải ghi đúng `BLOCKED` / `WAITING_USER` / `DEFERRED` và bằng chứng; không đánh dấu đạt thay. Nếu một mục bắt buộc chưa đạt thì Goal chưa hoàn thành, trừ ngoại lệ phạm vi được chủ dự án chấp thuận rõ ràng theo quy tắc chung.

## 4. Không làm trong Goal này

Không bắt buộc chiêu mộ random, không hoàn thiện tất cả tướng, nâng sao/thiên phú/thu hồi nâng cao hoặc toàn bộ phó bản. Không ép phủ cả cây Tướng trước khi chơi được.

## 5. Liên kết phạm vi cũ

Gameplay First VI, V; Master Goal Hero, Formation, Inventory, IX.5. Analyzer: càn quét kiếm mảnh và nguồn nhận; các nhánh nâng sao/tiến cấp/thu hồi/đánh giá sang G07/G12.

Đây là chỉ dẫn đối chiếu, không thay thế ID thực tế trong TASKS.md/FEATURE_MATRIX.csv. Giữ nguyên mọi yêu cầu còn lại trong backlog.

## 6. Chốt Goal và bàn giao

- Chạy kiểm thử phù hợp; ghi rõ build, SHA-256 APK/binary, schema/catalog revision, môi trường và bằng chứng MSI nếu có. Không tuyên bố native nếu chỉ test tĩnh/fixture.
- Cập nhật đúng các ID trong `TASKS.md`, `FEATURE_MATRIX.csv`; cập nhật `PENDING_USER_ACTIONS.md` và `Docs/SOURCE_STRUCTURE.md` nếu có thay đổi tương ứng. Ghi Goal hiện hành và checkpoint cuối theo README.
- Kiểm tra diff, tạo commit theo nhóm công việc; push thay đổi được phép lên đúng branch/remote nếu được ủy quyền. Không push APK, assets không được phép, DB người chơi, backup, bí mật, output build. Không force-push; không tự merge thay đổi của phiên khác.
- Báo cáo ngắn: việc hoàn tất, người chơi hoặc developer thực sự làm được gì, test/bằng chứng, blocker, branch/commit/push và kết luận gate. Nếu gate đạt và checkpoint đã được bảo toàn, dừng ở trạng thái `READY_FOR_REVIEW`. Nếu chưa đạt, ghi trạng thái thật và dừng hoặc tiếp tục chỉ trong phạm vi G06.
- Chờ chủ dự án nghiệm thu và kích hoạt Goal kế tiếp. Không tự mở rộng công việc sang Goal khác.
