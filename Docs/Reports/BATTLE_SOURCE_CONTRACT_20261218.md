# Battle source contract checkpoint · 2026-12-18

## Kết luận ngắn

Client gốc có reader và battle runtime đầy đủ, nhưng các SQLite battle trong snapshot được lưu ở cột `babeltime` dưới dạng payload bắt đầu bằng `FEFEFEFE`. Lua không chứa decoder payload này. `BaseDBReader_client.lua` chỉ nhận dữ liệu đã được native `CConfigurationManager` trả về theo cột, sau đó áp dụng handler `array`, `array2`, `array3`, `attr_map`, `script` và chuyển số.

Vì chưa có contract xuất cột hoặc runtime native được phép dùng trong phiên này, không được nhập trực tiếp payload vào C#, không suy ra chỉ số, lưới, seed, wave, kỹ năng tướng, sao hoặc reward từ chuỗi opaque hay fixture.

## Nguồn đã đối chiếu

- Lua reader gốc
  - `C:/GameAssets/assets/scripts/game/dbReader/BaseDBReader_client.lua`
  - `C:/GameAssets/assets/scripts/game/dbReader/DbControllor.lua`
  - `C:/GameAssets/assets/scripts/game/dbReader/MonsterReader.lua`
  - `C:/GameAssets/assets/scripts/game/dbReader/MonsterTmplReader.lua`
  - `C:/GameAssets/assets/scripts/game/dbReader/HeroReader.lua`
  - `C:/GameAssets/assets/scripts/game/dbReader/SkillReader.lua`
  - `C:/GameAssets/assets/scripts/game/dbReader/TeamReader.lua`
  - `C:/GameAssets/assets/scripts/game/dbReader/CopyReader.lua`
  - `C:/GameAssets/assets/scripts/game/dbReader/CopyChapterReader.lua`
- SQLite tham chiếu
  - `monster.db`, `hero.db`, `skill.db`, `fightBaseData.db`, `team.db`, `copy.db`
  - Các bảng có `id` và `babeltime`, payload opaque bắt đầu bằng `FEFEFEFE`.
- Runtime C# hiện tại
  - `Server/src/GameServer.Configuration/AssetCatalog.BattleSkills.cs`
  - `Server/src/GameServer.Modules/Campaign/Application/CampaignService.Deployment.cs`
  - `Server/src/GameServer.Modules/Campaign/Application/CampaignService.Victories.cs`

## Contract đã xác minh

1. Reader chọn database và table theo `getDBNameConfig`.
2. Native table trả column names và row values. Row `id=0` chứa handler metadata.
3. `createCache` áp dụng handler theo từng cột. Chuỗi escaped `\\~` được phục hồi trước khi parse mảng.
4. `MonsterReader` hợp nhất `monster_tmpl` với override của `monster`.
5. `HeroReader` biến `base_attrs`, `grow_attrs`, `progress_attrs`, `hero_upgrade_base` và `hero_upgrade_grow` thành map số.
6. `CopyReader` chuyển bảng `strongh` thành `CopyDto`; `CopyChapterReader` ghép bảng `copy` và `copy_small`.
7. `SkillReader` giữ script skill dưới dạng Lua function. Không có decoder payload trong các reader này.

## Tình trạng Dev hiện tại

Catalog Dev gần nhất vẫn có battle damage rules, một skill và opponent IDs đã nhập. Chưa có đủ `battleGrid`, hero attack mapping, hai phe, wave start, seed, star rule và reward rule đã xác minh. Vì vậy `CampaignService.PrepareDeployment` phải tiếp tục trả lỗi trung thực `battle_grid_unverified` hoặc lỗi contract tương ứng.

Luồng preflight hiện tại đã đúng ranh giới. Nó kiểm stage, thể lực, đội hình, vị trí, catalog và chủ tướng mà không mở trận giả, không trừ thể lực và không ghi victory.

## Điều kiện mở blocker

Cần một trong các nguồn sau, có hash và revision gắn với snapshot

- Export hợp lệ từ runtime native gốc cho các bảng battle cần dùng.
- Catalog Dev được review có đầy đủ grid, stats, hero attacks, wave, seed, star và reward.
- Contract client/server đã xác minh cho một stage đầu, đủ để tạo `WaveStart` và settlement.

Khi có nguồn, chỉ nhập qua `AssetCatalog` revision mới, chạy test Battle/Regression, build Dev và kiểm native MSI. Không dùng payload opaque làm dữ liệu gameplay.

## Giới hạn kiểm thử

- `Tools/test_content.py` đạt 21/21.
- Không có .NET SDK, LuaJIT CLI hoặc ADB CLI trong phiên này nên chưa build/cài APK mới.
- Không có native export mới, không nâng `UI_READY`, `LOGIC_READY`, `INTEGRATED` hoặc `COMPLETED` cho battle/campaign.
