# Trận Ký Loạn Thế — Roadmap Goal tuần tự

**Áp dụng từ 17/12/2026 · 15 Goal độc lập · Một Goal đang chạy tại một thời điểm**

Mục tiêu sản phẩm không thay đổi: game RPG độc lập, lấy lực chiến, thu thập tướng qua mảnh, phát triển đội hình và vật phẩm làm trọng tâm; source dễ bảo trì, dễ thêm nội dung và đóng gói triển khai. Bộ này thay thế **cách điều phối** Master Goal một khối, không xóa scope I–XIV, A1–A7, XV hoặc yêu cầu có thật trong TASKS/FEATURE_MATRIX. Không coi roadmap này là báo cáo đã triển khai.

## 1. Cách sử dụng

1. Dùng bộ Goal trong checkout hiện tại cùng [Checklist](Checklist.md). Kiểm tra trạng thái Git và thay đổi của phiên trước. Không giải nén hoặc clone đè lên workspace.
2. Đọc [TASKS.md](../../TASKS.md) và checkpoint cuối, đối chiếu [ma trận](../../FEATURE_MATRIX.csv) cùng [việc chờ](../../PENDING_USER_ACTIONS.md). Xác nhận phiên giữ quyền ghi và phạm vi từng Subagent trước khi sửa.
3. Chỉ dùng lệnh khởi động bên dưới khi chủ dự án chọn Goal tương ứng. Không chạy nội dung các tệp Reference như yêu cầu thực thi.
4. Sau mỗi Goal, xem báo cáo, test bản Dev khi cần, xác nhận gate. Chỉ chủ dự án kích hoạt Goal tiếp theo. Không cần tạo repo mới; dùng cùng Git và checkpoint. Có thể tiếp tục cùng session hoặc mở session mới.
5. Các goal chưa chạy là backlog, không phải lệnh thực thi hiện hành. Nếu nảy sinh yêu cầu mới, ghi vào ID/module tương ứng trong TASKS/FEATURE_MATRIX; không đổi Goal đang chạy trừ khi chủ dự án quyết định.

## 2. Prompt khởi động (dùng cho G01 trước tiên)

```text
/goal Continue TranKyLoanThe from the current verified Git/workspace checkpoint. Read Docs/Goals/README.md and Docs/Goals/G01_SOURCE_STRUCTURE_GIT.md, plus AGENTS.md and relevant existing task/checkpoint files. Execute only G01, preserve all prior progress, satisfy its acceptance gates, update existing trackers, commit and push authorized changes, then stop for owner review. Do not activate any other goal or restart the Master Goal.
```

Nếu Codex không hỗ trợ slash command trong phiên hiện tại, gửi cùng nội dung bỏ tiền tố `/goal`. Khi sang Goal kế tiếp, đổi đúng tên file và ID. Ví dụ với G02:

```text
/goal Read Docs/Goals/README.md and Docs/Goals/G02_CLIENT_SNAPSHOT_HUD.md. Verify the accepted G01 checkpoint and execute only G02. Meet its gates, record evidence, commit and push authorized changes, then stop for owner review. Do not start G03 automatically.
```

**Prompt bàn giao khi đang chạy Goal tổng cũ:**

```text
The owner is switching to sequential, independently accepted goals. Finish or safely stop the current in-flight work group, preserve uncommitted changes and existing evidence, update TASKS.md and FEATURE_MATRIX.csv with the actual checkpoint, and report blockers and Git status. Do not start new work under the old Master Goal. The full scope remains in the backlog; subsequent execution will use Docs/Goals/README.md and one selected goal file. Do not reset, discard or rewrite prior work.
```

## 3. Thứ tự Goal

| ID | Goal (mở file để xem đầy đủ) | Kết quả nghiệm thu chính |
|---|---|---|
| G01 | [Chuẩn hóa source, cấu trúc và Git checkpoint](G01_SOURCE_STRUCTURE_GIT.md) | Cây source dễ bảo trì, có checkpoint chạy được và roadmap không còn xung đột thứ tự. |
| G02 | [Đối chiếu client mới nhất truy cập hợp lệ, cập nhật shell/HUD và lập backlog](G02_CLIENT_SNAPSHOT_HUD.md) | Có baseline được khóa phiên bản; client Dev dùng shell/HUD cập nhật đã xác minh và danh sách tính năng mới/thiếu có chủ Goal. |
| G03 | [Khởi tạo người chơi, Main, đội hình và lực chiến ban đầu](G03_NEW_PLAYER_MAIN_FC.md) | Tạo tài khoản/nhân vật mới vào thẳng Lobby, Main có thật trong ô chủ tướng, có thuộc tính/lực chiến và lưu được. |
| G04 | [Phó bản đầu tiên, Battle Engine và phần thưởng thật](G04_FIRST_BATTLE_REWARDS.md) | Người chơi mới đánh được các ải thường đầu tiên, có kết quả thật, nhận EXP/tiền/item/mảnh và tiến trình lưu được. |
| G05 | [Túi đồ, vật phẩm và sử dụng tài nguyên](G05_INVENTORY_ITEM_USE.md) | Người chơi có đồ kiếm được, xem đúng số lượng, dùng vật phẩm thật và nhận hiệu quả/tiêu hao đúng. |
| G06 | [Kiếm mảnh, ghép tướng, sở hữu và xếp đội hình](G06_HERO_FRAGMENTS_FORMATION.md) | Từ tài khoản mới, tự kiếm đủ mảnh, ghép ra tướng và đưa vào ô hợp lệ; đội hình và LC cập nhật. |
| G07 | [Trang bị, tăng trưởng tướng và vòng lặp lực chiến](G07_EQUIPMENT_PROGRESSION_FC.md) | Tự kiếm đồ/EXP/nguyên liệu, nâng cấp, thấy chỉ số và lực chiến thay đổi thật; đánh tiếp được bằng đội hình mạnh hơn. |
| G08 | [Catalog, công cụ thêm nội dung và dữ liệu dễ chỉnh sửa](G08_CONTENT_TOOLS_CONFIG.md) | Developer thêm/sửa item, tướng, trang bị và rule bằng config/resource qua công cụ hiện có, không sửa C# mỗi template. |
| G09 | [Mở rộng phó bản, chiến đấu và càn quét](G09_CAMPAIGN_DUNGEON_SWEEP.md) | Người chơi có nhiều tuyến PvE và nguồn tài nguyên/mảnh ổn định; càn quét và giới hạn kỳ hoạt động. |
| G10 | [Shop, Tửu Quán, chiêu mộ và giao dịch kinh tế](G10_SHOP_RECRUITMENT_ECONOMY.md) | Mua/bán, làm mới shop, chiêu mộ và nguồn nhận qua kinh tế hoạt động thật, không chỉ xem giá. |
| G11 | [Nhiệm vụ, thành tựu, quà, hoạt động, sự kiện, VIP và thư](G11_MISSIONS_EVENTS_MAIL_VIP.md) | Người chơi có mục tiêu, tiến trình, nguồn thưởng định kỳ và mailbox hợp lệ. |
| G12 | [Hệ thống tăng lực chiến nâng cao và các nhánh Tướng còn thiếu](G12_HERO_ADVANCED_SYSTEMS.md) | Các nguồn tăng sức mạnh nâng cao trong scope hoạt động, có thuộc tính và LC thật, có nguồn nhận và thao tác hoàn chỉnh. |
| G13 | [Bang hội, Khiêu chiến, PvP, Boss và xếp hạng](G13_SOCIAL_PVP_GUILD_BOSS.md) | Các mode cạnh tranh/xã hội thuộc scope hoạt động trên server riêng, có quyền, tiến trình và thưởng hợp lệ. |
| G14 | [Hoàn thiện cây tính năng client, HUD mới, tài nguyên và Việt hóa](G14_FULL_CLIENT_FEATURE_PARITY.md) | Các nhánh còn thiếu của snapshot đã khóa được tích hợp theo client–server, có bằng chứng UI/native và Việt hóa. |
| G15 | [Đóng gói release độc lập và nghiệm thu tổng thể](G15_RELEASE_FINAL_ACCEPTANCE.md) | Bản release game hoàn chỉnh trong scope đã duyệt, có thể chạy trên máy sạch và bảo trì/cập nhật độc lập. |

**Mốc chơi được:** G03 khởi tạo đúng → G04 đánh ải và kiếm đồ → G05 dùng đồ → G06 ghép tướng/xếp đội → G07 tăng lực chiến và chơi tiếp. Không chờ G14 để bắt đầu chơi. G02 chỉ cập nhật shell/HUD và phân loại toàn bộ delta; mỗi module nâng cấp UI/Lua theo Goal sở hữu; G14 hoàn thiện phần dư.

## 4. Quy tắc ưu tiên và chống loạn việc

- Nguồn ưu tiên: quyết định mới nhất được chủ dự án xác nhận → README này và file Goal được kích hoạt (phạm vi/thứ tự/gate) → AGENTS.md, chuẩn kiến trúc, TASKS.md, FEATURE_MATRIX.csv và các quy tắc an toàn hiện có → bản Master Goal lưu trữ (phạm vi dài hạn). Không bỏ qua ràng buộc an toàn, quyền hoặc chất lượng của tài liệu cũ. Nếu xung đột kỹ thuật thực sự, ghi lý do và giải quyết, không tự suy giảm gate.
- G01 chuẩn hóa phần chỉ dẫn `UI/UX First` nếu còn tồn tại, để không có hai lệnh ưu tiên cạnh tranh. Không xóa lịch sử, không sửa trạng thái đã nghiệm thu nếu không có bằng chứng mới. Nếu phần nào đã đạt, tái sử dụng evidence đúng phiên bản và kiểm regression phù hợp, không làm lại.
- Mỗi Goal có phạm vi hữu hạn; chốt danh sách feature/module/target revision trước khi sửa. Không đòi mọi version tương lai trong một Goal. Phát hiện mới gán vào Goal đích; không tự chuyển việc. Với G12–G14 hoặc phạm vi quá lớn, đề xuất Goal con có gate và được owner đồng ý; vẫn chỉ chạy một Goal con tại một thời điểm.
- Subagents chỉ thực hiện phần độc lập thuộc Goal hiện hành theo `Docs/AGENT_WORKFLOW.md` hoặc đường dẫn AGENTS.md thực tế. Một session điều phối có quyền tích hợp; tránh ghi cùng file. Session nghiên cứu khác chỉ cung cấp evidence không sửa game source khi chưa bàn giao. Nếu worktree riêng, ghi branch/commit và người tích hợp; không merge tự động.
- Việc ngoài phạm vi chỉ được xử lý nếu là dependency bắt buộc, tối thiểu để gate hiện hành đạt; ghi ID và lý do. Không quay lại kiến trúc/Phase 1 vì một bug nhỏ.
- Blocker: hoàn thành các phần độc lập **trong Goal hiện tại**; ghi `BLOCKED`, `WAITING_USER` hoặc `DEFERRED` trong PENDING_USER_ACTIONS.md với bằng chứng, quyền cần, ảnh hưởng, cách tiếp tục. Không nhảy Goal khác. Nếu toàn bộ phần còn lại bị chặn, dừng và báo owner. Chủ dự án có thể duyệt loại trừ một mục không thiết yếu hoặc điều chỉnh phạm vi; ghi riêng `DEFERRED_BY_OWNER`, Goal đích và dependency, không chuyển trạng thái feature thành completed. Không loại trừ một gate gameplay cốt lõi chỉ để chuyển Goal.
- Giới hạn quota/session không đồng nghĩa hoàn thành. Chốt checkpoint có thể tiếp tục, mở session mới vẫn chạy **cùng Goal ID**, không tạo Goal mới.

## 5. Quy tắc kỹ thuật bất biến

- Stack: C# .NET 10, Modular Monolith, SQLite (config DB và player DB tách biệt), một Cocos/Lua client, Android Java Bridge; Battle Engine test độc lập; một authoritative source cho thuộc tính, FC và gameplay.
- Source, config, assets, runtime, output tách biệt; cấu hình đường dẫn, giữ target structure và ghi sai khác có lý do. Không tạo implementation, interface, tool hoặc tracker trùng chức năng.
- Tái sử dụng Lua/runtime/resource/layout/HUD/config/controller **được phép sử dụng**; chỉ trích xuất trong phạm vi quyền hợp lệ, không vượt bảo vệ, không thu tài khoản/token/dữ liệu cá nhân, không gọi hệ thống server game gốc. Giữ nguyên game gốc, kho tham chiếu, DB vận hành; chỉ thao tác Dev MSI được phép. Không triển khai host chính/migration live khi chưa được ủy quyền.
- Server quyết định ownership, progression, số dư, phí, battle, thắng/thua, reward, transaction. Không tin client-declared kết quả, không fake thắng, FC, item hoặc quyền sở hữu; retry/idempotency/revision/rollback/validation phải có test phù hợp.
- Dữ liệu **Baseline** = đã xác minh có provenance; **Authored** = rule nội dung riêng của Trận Ký Loạn Thế, có config/revision và bằng chứng kiểm, các định mức kinh tế/tỷ lệ/công thức quan trọng cần owner duyệt; **Fixture** = chỉ test, không release. Không giả authored là parity original; không yêu cầu mọi dữ liệu gốc phải có mới thực hiện phần độc lập.
- Thiết kế gameplay mới: không hướng dẫn tân thủ bắt buộc; Main tạo ngay và ở ô chủ tướng; các tướng khác ưu tiên kiếm mảnh/ghép; xếp đội hình theo gate có sẵn; tăng LC từ chơi thật. Không tự cấp tất cả tướng hay bịa số lượng phần thưởng.
- Tận dụng resource manager, renderer/config, logical mapping và manifest; không thay đổi bytes/quality/pivots/timelines/atlas gốc; native render khác checksum. Việt hóa song song theo màn hình thuộc Goal hiện hành, tập trung Config/Localization, giữ placeholder/ID/color code và font dấu tiếng Việt.
- Không sửa hệ điều hành, dữ liệu cá nhân, app khác; không xóa/ghi đè tham chiếu gốc, không force-push/irreversible operations; backup trước migration. Quản lý disk/cache/output theo AGENTS.

## 6. Điểm tham chiếu lịch sử (không phải trạng thái hiện tại)

Báo cáo Codex ngày 17/12/2026: Analyzer ở `C:/GameRebuild/Tools/ClientUpdateAnalyzer`; game 放开那三国2 bản 2.2.8 (7775), packaged script 1.4.4199, đối chiếu Dev 0.4.2-localdev build 49 trên MSI Pie64. 63.682 file gốc, 11.785 file Dev; 52.179 đường dẫn chỉ gốc, 282 chỉ Dev, 4.524 khác nội dung, 6.979 trùng SHA-256; rà 305 module, 18/18 test Analyzer, UNCHANGED khi chạy lại. Hot Update đang chạy chưa xác minh do giới hạn Android. Báo cáo ở `C:/GameAssets/ClientSnapshots/.../reports`, gồm `TASKS.proposed.md`. Không mặc định mọi file chỉ gốc là thiếu feature. Chỉ sử dụng snapshot mới nhất có thể truy cập hợp lệ và freeze theo Goal.

Repo từng được rà tại commit `36f0468a5fdf7d6c2ce0334014578fdef9552085`: `TASKS.md` ưu tiên UI/UX First; Create() tạo Main nhưng không thấy insert trực tiếp formation, PlaceStarter() là thao tác riêng; tutorial stage 100001 bị guard; recruitment read-only (`DrawSupported=false`); LC tổng chưa công bố đầy đủ. Đây là gợi ý tìm lỗi, không phải khẳng định những vấn đề này vẫn còn ở HEAD local. G03/G04/G10 phải kiểm lại source hiện tại.

7 nhánh có bằng chứng chặn bổ sung theo Analyzer: xác nhận mua nhanh + refresh shop (G10); nâng sao + tiến cấp tự động (G07/G12); xác nhận thu hồi và đánh giá tướng (G12); càn quét kiếm mảnh (G06/G09). `hero_recycle.lua` từng lệch source/APK, kiểm lại tại G12. Không coi static analysis là gameplay acceptance.

Codex Memories có thông tin GameAssets/GameRebuild theo báo cáo, nhưng chưa xác minh toàn bộ lịch sử. Git, source, tracker và bằng chứng là nguồn authoritative; Memories chỉ bổ trợ.

## 7. Quản lý trạng thái trong file hiện có

Không tạo tracker riêng. Thêm mục ngắn **Active Goal** vào TASKS.md (hoặc sử dụng mục tương đương đã có) và tham chiếu Goal roadmap trong AGENTS.md. Chỉ dùng một active Goal/Goal con.

```yaml
active_goal: G01
state: IN_PROGRESS # NOT_STARTED | IN_PROGRESS | BLOCKED | READY_FOR_REVIEW | COMPLETED
scope_ref: Docs/Goals/G01_SOURCE_STRUCTURE_GIT.md
checkpoint_commit: <actual git sha>
branch: <actual branch>
client_build_sha256: <actual hash or not_applicable>
config_revision: <actual revision or not_applicable>
verified_gates: <short evidence links>
remaining_gates: <actual unmet gates>
blockers: <existing PENDING_USER_ACTIONS IDs>
next_task: <next action within current goal>
```

**Áp dụng cho G01–G15.** [TASKS.md](../../TASKS.md) là nguồn chi tiết. Trước khi triển khai, đối chiếu từng gate với source, Git, kết quả cũ và dependency. Ghi ưu tiên, ID được tiếp nối, phần đã làm và bằng chứng, việc đang làm, còn thiếu, blocker và cách kiểm, bước kế tiếp. Trong lúc làm, cập nhật tracker theo thay đổi thực. Ghi việc thuộc Goal khác vào backlog, không tự triển khai.

[Checklist.md](Checklist.md) giữ đủ 15 Goal và ô con cho từng đầu ra. Mỗi Goal ghi ngày bắt đầu và ngày hoàn thành khi có, trạng thái, ID TASKS, việc đã làm và còn lại, tiêu chí, kết quả build/test/MSI hoặc lý do không áp dụng, giới hạn, Git SHA, trạng thái push, quyết định chủ dự án, Goal kế và điều kiện mở. Chỉ tích ô con có bằng chứng. Trạng thái phối hợp WAITING_USER và DEFERRED chỉ ở PENDING_USER_ACTIONS, không phải trạng thái Goal.

Khi đủ mọi gate và checkpoint cuối đã được ghi, đặt `READY_FOR_REVIEW` rồi dừng. Giữ ô chính trống và chưa ghi ngày hoàn thành. Chỉ khi chủ dự án nghiệm thu rõ ràng mới ghi ngày, đánh dấu ô chính và đặt `COMPLETED`. Phải có quyết định kích hoạt riêng mới thực thi Goal tiếp. Trạng thái Goal độc lập với UI_PACKAGED, UI_READY, LOGIC_READY và INTEGRATED.

Mỗi checkpoint: cập nhật đúng TASKS/FEATURE_MATRIX, SOURCE_STRUCTURE nếu có, PENDING_USER_ACTIONS nếu cần; ghi evidence theo SHA/commit/environment, dùng focused test và full regression khi tác động lớn; không build/test lại inputs giống nhau nếu evidence còn đúng.

## 8. Git và bàn giao

- Kiểm diff, status, branch, remote, các thay đổi có sẵn và từng tệp được stage. Chốt theo nhóm có thể kiểm chứng, kèm tài liệu Goal và checklist. Không commit secrets, APK, build artifacts, DB người chơi, backup hoặc tài nguyên không được phép.
- Push khi có quyền lên remote chính xác `EmBeHocCode/TranKyLoanThe`, không force-push; nếu remote diverged hoặc thiếu quyền, giữ commit local và ghi blocker, không tự reset. Không tuyên bố đã push nếu chưa xác minh remote. Nếu owner chấp thuận bàn giao local thay cho push, ghi rõ lý do và checkpoint.
- Đối chiếu SHA đích trên GitHub bằng `git ls-remote --heads origin main` hoặc branch được chỉ định. Ghi commit đã xác minh, kết quả các gate, giới hạn, thay đổi tracker, điều kiện Goal kế và phần còn thiếu. Mã commit chứa bản ghi bàn giao cuối được báo sau khi đối chiếu remote. Không tự kích hoạt Goal kế.

## 9. Đối chiếu nguồn và phạm vi dài hạn

- `Reference/MASTER_GOAL_ORIGINAL.txt`: nguyên văn Master Goal 606 dòng do chủ dự án gửi, gồm target tree, resource tree, module tree, content workflow, release tree, Analyzer và cross-session. Lưu để bảo toàn yêu cầu, **không phải prompt thực thi toàn khối**.
- `Reference/GAMEPLAY_FIRST_ORIGINAL.txt`: nguyên văn Gameplay First 531 dòng. Thiết kế không tutorial bắt buộc và ưu tiên ghép mảnh được giữ ở G03/G06; các yêu cầu khác phân vào từng Goal.
- Bảng đối chiếu định hướng: source/Git → G01; resources/UI/snapshot → G02,G05,G08,G14; account/character/formation → G03,G06; battle/campaign/dungeon → G04,G09; economy/inventory/reward → G04,G05,G10,G11; hero/equipment/attribute/FC → G03,G06,G07,G12; data-driven/config/import/export → G08; recruitment/shop → G10; mission/achievement/activity/VIP/mail → G11; guild/arena/ranking/boss → G13; toàn bộ feature mới, localization, residual → G14; release và acceptance → G15. Quy tắc bảo mật/Git/continuity áp dụng mọi Goal.
- G01 phải đối chiếu **ID thực tế** từ workspace, vì hai văn bản nguồn không chứa toàn văn TASKS.md hiện hành; roadmap không tự xác nhận mọi ID đã có mapping đầy đủ. Bất kỳ requirement nào còn thiếu nơi phụ trách phải được phân công trước khi nghiệm thu G01.
