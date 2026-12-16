# IX.5 · Kho giao diện 1.4.4199

[Build client](../Client/README.md) dùng cùng Cocos, Lua, Android bridge và các tài nguyên đã có. Preview là một biến thể của cùng source, ID `vn.trankyloan.the.localdev.preview`. Biến thể này có bootstrap riêng, chỉ dùng layout tĩnh, tắt touch của panel được xem và bỏ quyền INTERNET trên Android. Launcher và APK gameplay trước đó vẫn thuộc Dev.

## Kết quả

- **3.915 layout .pb** đã nằm trong APK preview. Kiểm CRC từng mục với đúng file gốc. **2.900 layout** có phụ thuộc khớp tĩnh. **1.015 layout** có phụ thuộc chưa thể chứng minh, trong đó có ảnh bọc FE, tham chiếu frame và placeholder của editor. Các file đọc được tương ứng được lưu theo đường dẫn gốc trong pack.
- Luồng preview được thử bằng LuaJIT với các API Cocos mô phỏng. APK được build, xác minh chữ ký và kiểm manifest bằng aapt2. Giao diện của build mới vẫn chờ kiểm trực quan trên thiết bị.
- HUD, hình nền, menu, panel, scene, popup, audio và animation đang có ở bản gameplay được giữ. Chuyển scene, Lua controller, timeline và tài nguyên animation theo từng màn cần ca runtime riêng.

## Kiểm trực tiếp Dev V4 ngày 17/12/2026

Bản ký có SHA-256 bắt đầu bằng 4fef5744. Chỉ gắn bằng chứng native cho đúng SHA-256 của APK. NATIVE_PARTIAL chỉ xác nhận phần đã quan sát trên MSI. NATIVE_READ_PARTIAL ghi nhận màn hình đọc dữ liệu, NATIVE_SAVE_PARTIAL ghi nhận một thao tác lưu đã kiểm lại trong SQLite và HTTP. Chưa đánh dấu các luồng này đã tích hợp đầy đủ.

- Bản đồ 1001 từng thiếu model do chọn PNG, tiếp đó lỗi màu viền và thiếu kiểu ScrollView. Dùng biến thể PVR.CCZ, PictureOffsetReader và kiểu widget của BaseJsonUI. Ảnh 27-story, 30-chapter, 31-stage, 32-lineup và 33-save nằm trong Build/MSI/V4-ef5cfd1. Chỉ xác nhận hình đã hiện ở ải đầu. 203 tệp body được giữ nguyên, chưa kiểm thị giác từng tệp.
- Quân Hoàng Cân 1 hiện 99/99, tiêu hao 5, EXP dự kiến 20. Chưa có kết quả trận. Trở về từ Bố Trận đã lưu nhưng đưa về chọn chương. Chưa xác nhận đúng ngăn xếp màn hình gốc. Còn nhãn Trung, lực chiến trống, hiệu ứng và mốc mở khóa ngoài cấp 1 chưa được kiểm trên thiết bị.
- APK có 96 layout, 73 khớp tĩnh và 23 cần kiểm thêm. Các ghi chú lịch sử dưới đây mô tả các bản dựng trước.

## Đọc FEATURE_MATRIX

Client gameplay ngày 16/12/2026 đóng gói 85 module Lua nguyên vẹn trong môi trường riêng. Dùng các bảng sự kiện gốc, TabButtonList và thứ tự ô của HeroConst. Các callback đã nối dùng HTTP/JSON. Proxy mạng gốc không được khởi tạo. Những phương thức phụ thuộc backend chưa có trả thông báo chưa hỗ trợ.

APK gameplay có 78 layout khớp byte. Chỉ mục tĩnh ghi 57 đã khớp phụ thuộc và 21 còn vướng. LuaJIT chạy widget mô phỏng và kiểm tên trên 51 layout. Nền Túi, Đội hình, Tướng, Trang bị, hiệu ứng nhân vật và atlas HUD vẫn cần thử Cocos. Xem [ma trận](../FEATURE_MATRIX.csv) và [checkpoint](../TASKS.md).

Bản gameplay `Build/ChoiceV4/Gameplay-V4-choice-audio-unsigned.apk` dùng menu nhóm 2 và callback ô quà tăng cấp. Hai tham chiếu cần kiểm ở Cocos gồm nền `big_bg_gongnengdi.jpg` bọc FE và ảnh `public_big_dengjilibao.png` chỉ có biến thể PVR.CCZ. Chưa kiểm hiển thị icon, tooltip hay chuyển tab trên máy. Chặn nhận khi thiếu bản chiếu đã duyệt hoặc thời điểm mở server.

Bộ chọn trang bị dùng CheckBox_12, các nhóm chưa mặc và đã mặc cùng callback chuyển của ArmSelectItem. Chưa kiểm thứ tự theo duyên. HeroLvUpItemIcon và BaseItemIcon hiển thị số lượng 4 vật phẩm theo exp_item, kiểm hero_provide_exp và giữ kích thước mặc định 80 khi không có ITEM_ICON_TYPE_77. Hai nút gốc của HeroLvUpUIAdapter gửi lệnh riêng sau khi LevelUpExpReader kiểm tổng EXP, cấp đích và số lượng vật phẩm theo định mức server. Chặn gửi lặp, định mức lệch và hồ sơ cũ. Chỉ thử bằng cấu hình tổng hợp. Còn hiệu ứng, hướng dẫn tìm nguyên liệu và kiểm Cocos.

Tab Tiến cấp dùng UI_heroDetail_progress, sự kiện, âm thanh, chỉ báo thiếu nguyên liệu và chi phí của HeroProgressUIAdapter. Kiểm tra bước và từng chi phí với reader trước khi cho phép gửi một lần. Đã thử LuaJIT và HTTP riêng. Icon tướng dùng khung chung. Quà thiên phú, hiệu ứng, hướng dẫn lấy vật phẩm và tiến cấp tự động chưa nghiệm thu.

Tab Thông tin dùng HeroAttrUIAdapter.pushBackItem và AttrItemAttr. Khi chưa có chỉ số server, setHtid đọc riêng thông số mẫu và hiện nhãn “Mẫu”. Khi đủ dữ liệu, tab hiển thị bảy giá trị cơ bản. Tab Tăng cấp gọi HeroLvUpUIAdapter.updateValue. Tab Tiến cấp chỉ hiện dự báo khi khớp revision nhân vật, revision cấu hình và mã bước. ArmSelectItem.addAttr dùng thứ tự base_ids, AffixReader giữ định dạng phần trăm. Chưa kiểm nhãn, thao tác cuộn và ảnh mặc định của UI_heroDetail_detailBg trên Cocos.

Hai túi dùng sự kiện của `SpendGoldPanel` trên `UI_current_buy`. Dấu ra trận theo template hoặc prototype của đội hình chính. `BagSoulFragmentCell` và `BagFragmentCell` điều khiển trạng thái nút và hiệu ứng `hechenganniuTX`. Đã so byte ba file hiệu ứng và thử lời gọi bằng widget mô phỏng, chưa xác nhận render hay trạng thái trợ trận và duyên.

Khung sự kiện dùng HeadFrameNode trong ô quà. Kiểm quyền và quy đổi bằng LuaJIT với bản ghi thử. Chưa xác nhận khung động hoặc nguồn quà thật. Túi dùng BaseItemBatchUsePanel trên UI_Bag_ItemUsePanel, chọn 1, tăng giảm 1/10, min, max và hủy. BagItemBatchUsePanel cũ dùng chung layout nhưng đã ngừng dùng theo ghi chú Lua. Đã nối initTouchBox và sự kiện chọn thưởng của BagItemChoosePanel, BagChooseCell cùng BagItemPanel.onChooseItemCellCallBack. So thứ tự, mã, lượng và giới hạn với máy chủ. Khi lệch, chỉ cho xem và không gửi lệnh. LuaJIT dùng bàn phím mô phỏng. Âm thanh 64 và 65 tra bằng sound.db. Có 182 file UI khớp byte, chưa xác minh tên file mà reader chọn cho hai ID hoặc phát âm trên Cocos.

Menu Túi dùng nhóm 7 của `function_button`. Đã kiểm riêng callback ghép mảnh, chọn ô, xem tướng, kiểm EXP, mặc và tháo trang bị thường. Thử nghiệm dùng dữ liệu tổng hợp. Chưa kiểm chuyển trực tiếp từ Cocos sang server V4.

Túi và Đội hình dùng chung ArmExtMainPanel, TabButtonList, ArmInfoUIAdapter và ArmStrengthUIAdapter. Tab thường đọc phí bằng EquipLvUpReader. Khi thiếu chính sách server, client chỉ cho xem phí cục bộ nếu đọc được và không gửi lệnh tăng cấp. Đã thử riêng widget và API với dữ liệu tổng hợp. Nền big_bg_gongnengdi.jpg, big_bg_zhuangbei.jpg và hiệu ứng sau cường hóa chưa nghiệm thu. Tab tinh luyện dùng ArmAdvanceUIAdapter, MaterialIcon và ProgressBarAdapter. Node 22 và if_progress giới hạn thao tác. LuaJIT đã thử xem trước, hủy và nút 1/10. Còn chờ hiển thị Cocos. Các tab chưa nối báo chưa hỗ trợ.

Chỉ khi có tệp `gameplay_catalog.request` gồm đúng 32 ký tự hex thường trong thư mục ngoài riêng của ứng dụng Dev, Lua mới yêu cầu reader hiện có đọc danh mục số. Kết quả `gameplay-catalog-<mã>.json` nằm cùng thư mục, không tự nhập vào server. Đã chạy reader trên MSI bằng bản Dev 1.4.4199, kiểm revision và nhập riêng 15 nhóm đã rà vào server thử 5169. Dữ liệu cần kiểm tra gồm sức chứa và bậc giá VIP 0, định mức ghép, thuộc tính trang bị, vật phẩm và đường EXP. Đọc đường EXP theo chỉ mục hero dùng chung với thuộc tính và tiến cấp, độc lập với item_soul. Bỏ đường EXP đứt đoạn và ghi số tướng bị bỏ qua trong levelSkipped. Không thu thập hồ sơ hoặc phiên đăng nhập.

Kiểm lại danh sách 1.015 layout đang vướng cho thấy 753 lượt tham chiếu đến payload FE, 605 lượt chưa khớp file hoặc frame và 324 lượt ảnh mặc định của trình biên tập cần thử runtime. Một layout có thể có nhiều lượt. Nền Đội hình, Bố trận, Túi và đổi giới tính vẫn cần kiểm trực tiếp trên Cocos với dữ liệu được cấp quyền. [Trạng thái và bằng chứng](../Reports/DEVELOPMENT_STATUS.md)

| Cột | Bằng chứng được phép ghi |
|---|---|
| `UI_PACKAGED` | `ALL_LINKED`, `SOME_LINKED`, `NONE` so tên layout đã liên kết với APK gameplay, phân biệt hoa thường. `NO_LINK` khi thiếu ánh xạ. Không suy ra đủ dependency. |
| `UI_READY` | `VERIFIED_BASELINE_SLICE` khi màn hoặc thao tác đã qua ca baseline. `GAMEPLAY_PACKAGED_RUNTIME_UNVERIFIED` khi luồng đã có trong APK gameplay và còn chờ Cocos. `PREVIEW_STAGED_RUNTIME_UNVERIFIED` khi có layout đủ tham chiếu tĩnh. `DEPENDENCY_PENDING` khi có phụ thuộc chưa khớp. |
| `LOGIC_READY` | `VERIFIED_API_SLICE` cho phần API đã kiểm. `FIXTURE_VERIFIED_PARTIAL` cho quy tắc thử tổng hợp. `READ_ONLY_FIXTURE` chỉ kiểm điều kiện, không cập nhật cấp. |
| `INTEGRATED` | `CLIENT_AND_API_TESTED_SEPARATELY` cho callback LuaJIT và HTTP kiểm riêng. `RUNTIME_UNVERIFIED` ở UI_READY vẫn cần Cocos. Server chưa gắn UI ghi `SERVER_ONLY`. |

`Build/Phase4Next/UI-Catalog-v2/layouts.csv` có kết quả từng layout. `Tools/project_ui_readiness.py` nối báo cáo này với FEATURE_MATRIX hiện có. Các nhóm ẩn, biến thể region, animation và popup phụ thuộc runtime vẫn giữ trạng thái riêng.

```powershell
python Tools/project_ui_readiness.py Reports/FEATURE_MATRIX.csv Build/Phase4Next/UI-Catalog-v2/layouts.csv Build/next-full.csv --gameplay-apk Build/ChoiceV4/Gameplay-V4-choice-audio-unsigned.apk --summary Build/next-public.csv
```

Sau khi kiểm tra mã duy nhất, số dòng và kết quả test, cập nhật bản đầy đủ trong Reports và bản công khai tại root. Chỉ đưa bản công khai lên Git. `NOT_ASSESSED` trong cột milestone2_status chỉ ra mã chưa có kết luận riêng ở mốc này. Trạng thái nghiệm thu I–XIV theo TASKS.md.

BagItemCell.selected chọn đường dùng đơn, dùng nhiều hoặc mở hộp chọn. Adapter gọi HTTP cục bộ, chỉ chạy callback thành công sau khi server xác nhận. Dùng lại BagItemProxy.checkIsExpire, LessTimeLabelAdapter và TimeUtil. Đồng hồ trên nhãn để hiển thị, quyết định giao dịch thuộc server. LuaJIT đã thử nhãn và mã lô vượt giới hạn số nguyên chính xác của Lua. Chưa thử nhịp đồng hồ, đóng mở panel và âm thanh trên Cocos thật. directObservations ghi nhận điều kiện của hộp từ quà tăng cấp, ghép mảnh, mốc chương và hộp lồng nhau, không tự bật quyền phát quà.

BagGuidePanel dùng chung cho ô EXP, tiến cấp và mảnh ở ba túi tướng, trang bị, vật phẩm. Lua đọc link, strongh_link và hero_legend_link qua reader của client. Có thể xem số sở hữu khi server thiếu định mức. Chỉ chuyển sang đích đã nối và đủ điều kiện. Lượt có hạn đã kiểm trên fixture. Chưa xác minh càn quét và reset. 115 icon nguồn đã đối chiếu. Kiểm thử widget mô phỏng chưa xác nhận hiển thị native.

CopyChapterReader tra ID thường trong copy trước, sau đó mới dùng copy_small.copy_elite. Liệt truyện có bảng riêng. Giới hạn lấy từ strongh.default_limit theo CopyDto. Dấu ? biểu thị chưa có lượt còn lại. CopyInfoDataController cần số lần reset và số lần đã vượt ải. CopyData cần danh sách chương, bản đồ ải mở, chương tiên quyết, cấp hoặc lực chiến tối đa. Chỉ hiện số lượt khi khớp loại, chương, ải và giới hạn từ server. Chưa bật đánh ải hoặc càn quét.

Bản gameplay dùng hai phương thức đọc của CopyProxy và CurrentConfigReader trong phạm vi tách biệt để sắp chương và xem trước tối đa ba chương. Bảng nguồn không khởi tạo proxy chiến đấu. Đã thử tab thường, tinh anh, điều kiện tiên quyết, mốc thưởng và khóa nút nhận bằng widget mô phỏng. Chưa xác minh cuộn, hiệu ứng, số sao, duyên hay điều hướng vào trận trên thiết bị. Không có cấu hình hoặc tiến trình thì hiện thông báo và không suy đoán số lượt.

CopyFresherRewardPanel giữ callback nhận khi đủ mốc. Chỉ chuyển sang HTTP cục bộ nếu máy chủ trả claimRevision. Đã thử bấm lặp, túi đầy và tải lại mốc bằng widget LuaJIT. Kiểm riêng adapter Java → HTTP → SQLite với phần thưởng tổng hợp. Chưa kiểm trên MSI. Trạng thái operation:copy-chest vẫn giữ nguyên vì đó là getChapterStarReward.

NormalCopySelectListItem dùng lại CopyChapterDto để hiển thị tổng sao khi ngưỡng client và server khớp. LuaJIT kiểm 0/3, 2/3, 3/3, ẩn số khi thiếu hoặc lệch và gọi hiệu ứng fubenjian. Đã đối chiếu byte ba tệp hiệu ứng và năm ảnh tên tính năng. Widget mô phỏng chưa xác nhận hiển thị Cocos. Chưa bật gợi ý rương, hướng dẫn hoặc vào trận.

HeroLvUpUIAdapter kiểm EXP được cấp với vật phẩm và LevelUpExpReader. Tổng vượt ngưỡng chỉ được chấp nhận dưới trần khi có grantedExp khớp. Đã kiểm riêng Java → HTTP → SQLite và callback LuaJIT trên cấu hình thử.
