# Trận Ký Loạn Thế — phạm vi và nghiệm thu

## 1. Chỉ dẫn hiện hành

[Goal chính](GOAL_TranKyLoanThe.md) là tài liệu thực thi duy nhất. Các nhóm G01–G15 giữ chi tiết kỹ thuật, tiêu chí và bằng chứng. Quy trình cũ yêu cầu kích hoạt từng nhóm đã được thay thế. Các bản Reference giữ nguyên để tra cứu.

## 2. Tiếp tục từ checkpoint

Đọc AGENTS.md, TASKS.md, FEATURE_MATRIX.csv, PENDING_USER_ACTIONS.md và phần liên quan trong Checklist. Kiểm Git, bản cài, gói cập nhật, nguồn và giới hạn. Tiếp tục cây Tướng, nối luồng chơi thật song song. Sau mỗi mốc, ghi bằng chứng rồi làm tiếp theo dependency.

## 3. Nhóm yêu cầu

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

## 4. Ưu tiên và điều phối

Giữ đầy đủ phạm vi. Chốt revision theo nguồn đã xác minh. Tách APK và Hot Update, đối chiếu chênh lệch trước khi nhập bản mới. Hoàn thiện các tab, chi tiết và tương tác của menu mẹ đang làm. Ưu tiên đồng thời luồng đăng nhập → đội hình → chiến đấu → thưởng và lên cấp → phát triển → lưu và tải lại.

Mỗi file có một đầu mối sửa. Phiên chính tích hợp và kiểm MSI. Ghi BLOCKED, WAITING_USER hoặc DEFERRED cùng điều kiện quay lại, rồi làm phần độc lập còn khả thi. Không coi giới hạn phiên là nghiệm thu.

## 5. Quy tắc kỹ thuật bất biến

- Stack: C# .NET 10, Modular Monolith, SQLite (config DB và player DB tách biệt), một Cocos/Lua client, Android Java Bridge; Battle Engine test độc lập; một authoritative source cho thuộc tính, FC và gameplay.
- Source, config, assets, runtime, output tách biệt; cấu hình đường dẫn, giữ target structure và ghi sai khác có lý do. Không tạo implementation, interface, tool hoặc tracker trùng chức năng.
- Tái sử dụng Lua/runtime/resource/layout/HUD/config/controller **được phép sử dụng**; chỉ trích xuất trong phạm vi quyền hợp lệ, không vượt bảo vệ, không thu tài khoản/token/dữ liệu cá nhân, không gọi hệ thống server game gốc. Giữ nguyên game gốc, kho tham chiếu, DB vận hành; BASE chỉ quan sát và điều hướng không đổi dữ liệu, DEV được thử trên môi trường riêng. Không triển khai host chính/migration live khi chưa được ủy quyền.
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
active_goal: TranKyLoanThe
state: IN_PROGRESS # NOT_STARTED | IN_PROGRESS | BLOCKED | READY_FOR_REVIEW | COMPLETED
scope_ref: Docs/Goals/GOAL_TranKyLoanThe.md
checkpoint_commit: <actual git sha>
branch: <actual branch>
client_build_sha256: <actual hash or not_applicable>
config_revision: <actual revision or not_applicable>
verified_gates: <short evidence links>
remaining_gates: <actual unmet gates>
blockers: <existing PENDING_USER_ACTIONS IDs>
next_task: <next action within current goal>
```

Ghi trạng thái riêng từng nhánh và bằng chứng đúng bản trong TASKS, Checklist và FEATURE_MATRIX. Các mốc trung gian chưa hoàn thành toàn bộ Goal. Chỉ chốt theo mục 15 và 16 của tài liệu chính.

## 8. Git và bàn giao

- Kiểm diff, status, branch, remote, các thay đổi có sẵn và từng tệp được stage. Chốt theo nhóm có thể kiểm chứng, kèm tài liệu Goal và checklist. Không commit secrets, APK, build artifacts, DB người chơi, backup hoặc tài nguyên không được phép.
- Push khi có quyền lên remote chính xác `EmBeHocCode/TranKyLoanThe`, không force-push; nếu remote diverged hoặc thiếu quyền, giữ commit local và ghi blocker, không tự reset. Không tuyên bố đã push nếu chưa xác minh remote. Nếu owner chấp thuận bàn giao local thay cho push, ghi rõ lý do và checkpoint.
- Đối chiếu SHA đích trên GitHub bằng `git ls-remote --heads origin main` hoặc branch được chỉ định. Ghi commit đã xác minh, kết quả các gate, giới hạn, thay đổi tracker, điều kiện Goal kế và phần còn thiếu. Mã commit chứa bản ghi bàn giao cuối được báo sau khi đối chiếu remote. Tiếp tục theo dependency của Goal chính.

## 9. Đối chiếu nguồn và phạm vi dài hạn

- `Reference/MASTER_GOAL_ORIGINAL.txt`: nguyên văn Master Goal 606 dòng do chủ dự án gửi, gồm target tree, resource tree, module tree, content workflow, release tree, Analyzer và cross-session. Lưu để bảo toàn yêu cầu, **không phải prompt thực thi toàn khối**.
- `Reference/GAMEPLAY_FIRST_ORIGINAL.txt`: nguyên văn Gameplay First 531 dòng. Thiết kế không tutorial bắt buộc và ưu tiên ghép mảnh được giữ ở G03/G06; các yêu cầu khác phân vào từng Goal.
- Bảng đối chiếu định hướng: source/Git → G01; resources/UI/snapshot → G02,G05,G08,G14; account/character/formation → G03,G06; battle/campaign/dungeon → G04,G09; economy/inventory/reward → G04,G05,G10,G11; hero/equipment/attribute/FC → G03,G06,G07,G12; data-driven/config/import/export → G08; recruitment/shop → G10; mission/achievement/activity/VIP/mail → G11; guild/arena/ranking/boss → G13; toàn bộ feature mới, localization, residual → G14; release và acceptance → G15. Quy tắc bảo mật/Git/continuity áp dụng mọi Goal.
- G01 phải đối chiếu **ID thực tế** từ workspace, vì hai văn bản nguồn không chứa toàn văn TASKS.md hiện hành; roadmap không tự xác nhận mọi ID đã có mapping đầy đủ. Bất kỳ requirement nào còn thiếu nơi phụ trách phải được phân công trước khi nghiệm thu G01.
