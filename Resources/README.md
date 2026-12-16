# Nguồn tài nguyên

[sources.json](sources.json) là đường dẫn dùng khi build. `C:/GameAssets/base.apk` và `assets` là nguồn tham chiếu. `exported/res` và `exported/ui_layouts` là dữ liệu đã xử lý. `TRANKY_ASSET_ROOT` cho phép chọn vị trí kho hợp lệ khác. Cấu trúc repo giữ manifest và source; APK, SQLite, nguồn lớn và khóa thử nghiệm nằm ngoài Git.

## Thêm template vào các cơ chế đã hỗ trợ

Với tướng, `motionKey` là tên bộ chuyển động có sẵn, đúng chữ hoa và thường, không kèm đường dẫn hoặc phần mở rộng. Importer kiểm STAND và atlas, rồi gắn `motionSha256` cho cả XMLB, PLISTB và PVR.CCZ. Chỉ khai báo khóa có trong thư viện được phép. Khóa bị thiếu, mơ hồ hoặc trỏ tới chuyển động con chưa khớp sẽ chặn import. Template cũ chỉ có icon vẫn dùng được.

`modelDisplay` điều chỉnh riêng model ở `lobby`, `formation` và `detail`. Dùng `scale` tương đối với tỷ lệ của màn hình, `offset` theo tọa độ cục bộ và `anchor` trong khoảng 0–1. Nếu dùng `size`, kích thước khung thay tỷ lệ gốc trước khi nhân `scale`, với `aspect` là `fit`, `fill` hoặc `stretch`. Crop chỉ dành cho texture trong `display`. Không cắt xương, đổi pivot hoặc ghi lại ảnh gốc. Tham chiếu model trong ví dụ dưới là dữ liệu thử, chưa xác minh quan hệ giữa tướng và trang phục gốc.

1. Dùng biến môi trường TRANKY_ASSET_ROOT, kế đến Resources/Baseline nếu có, cuối cùng là sources.json. Tài nguyên bổ sung riêng đặt dưới Resources/Local với đường dẫn gameImage/icon tương ứng. Không ghi đè file baseline. File gốc và các manifest chi tiết không đưa lên Git.
2. [Ví dụ thử](../Config/Gameplay/Examples/loadout.fixture.json) khai báo item thường 19999, tướng 900001 và trang bị 179999. Mỗi template cần key duy nhất, ảnh đúng loại, tên và chất lượng. bagType định tuyến túi, prototypeId định danh dòng tướng, equipType định tuyến ô trang bị. [Ví dụ thưởng](../Config/Gameplay/Examples/rewards.fixture.json) chỉ dành cho Testing, cần chương, lượt và kết quả server hợp lệ. Việc nhập template không cấp quyền sở hữu.
3. Từ repo, dùng thư mục thử mới. Export có thể chọn --module item, hero hoặc equipment. SQL chỉ nhận câu INSERT literal vào content_input theo mẫu exporter, không chạy SQL tùy ý.

```powershell
New-Item -ItemType Directory Build/ContentExample
python Tools/content.py import Config/Gameplay/Examples/loadout.fixture.json Build/ContentExample/content.json
python Tools/content.py validate Build/ContentExample/content.json
python Tools/content.py export Build/ContentExample/content.json Build/ContentExample/all.sql
python Tools/content.py export Build/ContentExample/content.json Build/ContentExample/hero.csv --module hero
./Scripts/BuildClient.ps1 -Unsigned -Destination Build/ContentExample/game.apk -ServerUrl http://127.0.0.1:5107 -ContentPack Build/ContentExample/content.json
python Tools/content.py manifest Build/ContentExample/game.apk Build/ContentExample/manifest.local.json
```

4. Sau khi build server, chạy RunServer.ps1 với -Environment Testing -Port 5107 -ImportBaseline -ContentPack Build/ContentExample/content.json và hai đường dẫn DB mới dưới Build. Truyền đường dẫn tuyệt đối của rewards.fixture.json qua Catalog__VerifiedFragmentRules riêng cho tiến trình thử. Dừng bằng StopServer.ps1 -Port 5107. Khi revision header thiếu hoặc lệch, server trả 409. SHA-256 dùng để so khớp, không thay chữ ký hay kiểm quyền.
5. Nội dung tự phát triển dùng origin authored. Chỉ gói fixture mới được dùng số liệu thử. Chưa có cơ chế cho kỹ năng mới hoặc animation mới chỉ bằng ba loại template này. Túi và Đội hình dùng display.bag và display.formation. Danh sách tướng và kho đồ ưu tiên display.roster và display.equipment, sau đó mới dùng display.bag. Quà dùng display.reward trên ảnh bên trong PriceIcon và giữ nguyên khung, số lượng. Hỗ trợ scale, offset, anchor, crop, size và aspect fit/fill/stretch trên widget tương thích. Hình gốc không đổi. Camera, nhân vật ở sảnh và trận đánh còn cần tích hợp riêng.

## Tra cứu kho ngoài APK

Dùng `library` của content.py với tên tệp mới. Để trống `--pack` nếu chỉ lập chỉ mục baseline. Ví dụ sau nối thêm ba template thử đã kiểm tra ở trên.

```powershell
$index = 'Resources/Manifests/4199-example.local.sqlite3'
python Tools/content.py library $index --pack Build/ContentExample/content.json
python Tools/content.py lookup $index --template 900001 --module hero
python Tools/content.py lookup $index --key fixture.hero.900001
python Tools/content.py lookup $index --category UI/HUD --name main_head --limit 3
python Tools/content.py lookup $index --path jsonUI/UI_main_head.pb
```

Chỉ mục riêng dùng `sources.json` và `TRANKY_ASSET_ROOT`. Đặt file ngoài các thư mục tài nguyên. Các lớp baseline, processed và local cùng giữ đường dẫn Cocos. Tìm theo tên file hoặc tên trong pack. Chỉ liên kết ID và key đã xác minh bằng hash của pack, không đoán ID từ tên ảnh. Không nhập DB người chơi hoặc đưa chỉ mục lên Git.

- `resources` lưu định dạng, dung lượng, SHA-256 và kích thước khi có bằng chứng. Với baseline cùng dung lượng, dùng lại SHA-256 và chữ ký từ decode_all.csv. Thay đổi cùng dung lượng cần lập lại bằng chứng nguồn. File processed và local được tính hash trực tiếp. Chỉ `png_checked` đã qua kiểm tra chunk, CRC và scanline PNG.
- `links` ghi đầu ra, widget, atlas và trang Spine. `armature_candidate` chỉ là gợi ý trùng tên. Chi tiết frame, pivot và timeline nằm trong sidecar hiện có. `issues` liệt kê lỗi, đường dẫn thiếu hoặc chưa xác minh. Một file có thể có nhiều vấn đề. `duplicate_streams` đếm cả bản nguyên byte giữa các lớp.
- `metadata.library_revision` định danh chỉ mục. `content_revision` định danh pack riêng, không dùng hai revision thay cho nhau. Không sử dụng chỉ mục làm bằng chứng render native hoặc thay thế manifest của gói phát hành.

## HUD theo cấu hình

Dùng lại chỉ mục có sẵn ở chế độ đọc. Thêm `--hud` vào `lookup` để nối tạm bằng ID của ma trận. Ví dụ `python Tools/content.py lookup $index --hud --key button:5/17`, `--key unlock:10` hoặc `--name hetiji`. ID vị trí nút và node khác ID template. Không nhập bản xuất runtime vào Git.

Build đọc đúng phiên bản `runtimeUnlockExport`, lọc các trường số và đường dẫn theo MenuButtonDto, MainMenuBtn và OpenFuncTipsBtn. APK giữ bảng liên kết riêng `assets/hud.json`. Chỉ ghi đường dẫn có căn cứ, không suy diễn trường icon hoặc nhãn số. Revision của bảng liên kết khác revision số của function_node. BuildRelease so revision số với seed. `HUD_ASSET` ghi kiểm tra PNG hoặc giới hạn của hoạt ảnh, độc lập với trạng thái layout và UI_READY. Nhiều nút có thể dùng cùng một texture.

## Model tướng

Build dùng metadata XMLB và PLISTB đã xuất trong processedMetadata cùng bản nền. Đọc tên armature, động tác STAND, tên frame và biên texture PVR có xoay. Danh sách nạp trong hero_visuals.lua sinh từ cùng tập với hero-models.json. Các bộ có tham chiếu thiếu bị loại khỏi tập nạp và ghi trong heroVisuals.pending của manifest. directIdle chỉ xét track trực tiếp của STAND. Chưa xác nhận animation lồng, skin, hào quang, kỹ năng, dữ liệu Spine hoặc render Cocos. Các tệp gốc trong kho tham chiếu không thay đổi.

### Tra các frame chưa được nối

Chạy `python Tools/content.py lookup <index.sqlite3> --atlas-gaps --path jsonUI/UI_recruit_main.pb`. Bỏ `--path` để kiểm các tham chiếu chưa giải quyết trong chỉ mục. Lệnh chỉ đọc. So SHA-256 của PLIST gốc với chỉ mục, kiểm tên có phân biệt hoa thường, tọa độ sau xoay, kích thước, offset và liên kết tới texture. Hai gói cùng tên frame sẽ trả ambiguous. Trạng thái texture lấy từ chỉ mục, không phải kết quả giải mã hoặc hiển thị trên thiết bị. Kết quả có thông tin tài nguyên chi tiết, chỉ giữ trong Build cục bộ.
