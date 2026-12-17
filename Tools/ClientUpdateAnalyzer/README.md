# Client Update Analyzer · Trận Ký Loạn Thế

```powershell
python -B ./Tools/ClientUpdateAnalyzer run
```

Chạy trên Windows sau khi MSI đã cập nhật xong và còn mở. Đọc đường dẫn in ở cuối lệnh, bắt đầu từ `reports/README.md`. Thử trên máy này với Python 3.15, MSI Pie64 Android 9, HD-Adb 1.0.36 và Android Build Tools 35. Chỉ dùng thư viện chuẩn Python 3.11 trở lên.

## Quy trình

1. `probe` đọc cổng ADB loopback từ cấu hình MSI, kiểm tra kết nối và Package Manager. Nếu nhiều instance cùng hoạt động, chạy `run --instance Pie64`. Chỉ nhận kênh `com.babeltime.sg2.zyx` và Dev `vn.trankyloan.the.localdev`. Cần có cả hai trên cùng instance. Không tự chọn bản preview hay thay đổi cấu hình ADB.
2. `run` đối chiếu SHA-256 từng APK trên thiết bị. Tái sử dụng bản sao cục bộ trùng SHA-256 hoặc lấy qua ADB. Kiểm tra lại bản sao, sau đó xác minh nhãn chính xác 放开那三国2, package và phiên bản qua aapt2. Bản Dev dùng để lập chỉ mục tạm thời. Không lưu APK Dev trong snapshot.
3. Công cụ lập danh mục, so sánh với Dev và snapshot liền trước, đối chiếu source, kiểm checksum và đổi tên thư mục tạm. Nếu đầu vào, phiên bản công cụ và phạm vi đọc không đổi, `UNCHANGED` trỏ tới mốc đã xác minh và ghi thêm một sự kiện. `run --force` luôn tạo mốc mới, kể cả khi không có thay đổi.
4. Mở `reports/TASKS.proposed.md` để duyệt từng nhánh. Chỉ áp dụng sau khi xác minh riêng trên Dev. Công cụ không sửa TASKS.md, ma trận, mã game, cơ sở dữ liệu vận hành hoặc Goal.

## Lệnh tra cứu

```powershell
$tool = './Tools/ClientUpdateAnalyzer'
python -B $tool probe
python -B $tool list
python -B $tool verify latest
$ids = @(python -B $tool list)
if ($ids.Count -ge 2) {
    python -B $tool diff $ids[-2] latest
    python -B $tool diff $ids[0] latest --scope dev
    python -B $tool diff $ids[0] latest --scope sources
}
python -B -m unittest discover -s $tool -v
```

`diff` chấp nhận hai ID từ `list` hoặc `latest`, kiểm tra cả hai mốc rồi ghi kết quả mới trong `.comparisons`. Với `--scope base` mặc định, bên trái là mốc cũ, bên phải là mốc mới. Trong báo cáo `reports/dev`, bên trái là Dev đang cài và bên phải là bản gốc. Đường dẫn phân biệt hoa thường. Trùng nội dung ở đường dẫn khác là gợi ý đổi tên hoặc sao chép.

## Đọc snapshot

Đặt `TRANKY_SNAPSHOT_ROOT` để chọn thư mục cha của `放开那三国2`. Mặc định dùng ClientSnapshots dưới TRANKY_ASSET_ROOT hoặc assetRoot của Resources/sources.json. Dùng ổ ngoài repo cho bằng chứng riêng. Mỗi snapshot có ID UTC, versionName, versionCode và đầu SHA-256. Mỗi bản sao 2.2.8 cần khoảng 4 GB cộng chỗ tạm cho Dev và chỉ mục.

| Tệp | Nội dung |
|---|---|
| `capture.json`, `manifest.json`, `SHA256SUMS` | Phiên bản, giờ thu, MSI, nguồn APK, số mục hạn chế, phạm vi Hot Update, mốc trước, SHA-256. `verify` kiểm cả thiếu/thừa tệp. Checksum cục bộ phát hiện hỏng hoặc sai khác, không xác thực nhà phát hành. |
| `apk/`, `manifests/`, `hot/` | APK gốc và split do Android liệt kê, AndroidManifest.xml nhị phân tương ứng và tệp cập nhật tĩnh được phép. Không giải nén tùy ý. |
| `base.json`, `dev.json`, `sources.json` | Đường dẫn → SHA-256, kích thước, loại và chỉ dấu tĩnh nếu đọc được. Nguồn giới hạn ở định nghĩa Client, Server, schema, migration, gameplay, localization và ma trận. |
| `reports/dev/`, `reports/previous*/` | `diff.md`, `summary.json`, `changes.jsonl` có từng chênh lệch và thay đổi cấu trúc bảng, script hoặc message nếu đọc được. Mốc đầu chỉ có ghi chú trong `previous`. |
| `reports/static.json`, `features.md`, `features.json`, `TASKS.proposed.md` | Danh mục bằng chứng, bảng và protocol, nhánh bị chặn, phạm vi suy luận và đề xuất kiểm thử. Markdown chọn nhóm trọng tâm, JSON chứa toàn bộ. |

## Giới hạn và cách xử lý

- **Không kết nối được.** Kiểm tra MSI, instance và ADB hiện có bằng `probe`. Có thể chỉ rõ file tin cậy bằng `--adb`, `--conf` và với `run` có `--aapt2`. Nếu server ADB đang chạy khác phiên bản, chọn đúng adb.exe tương thích. Công cụ không đổi thiết lập hoặc khởi động lại dịch vụ. Khi thiếu nhãn, khác package hay thiếu Dev, không công bố mốc.
- **Hot Update.** Chỉ kiểm tra các thư mục cùng package trong Android/data (kể cả files và cache), Android/obb và Android/media. Chỉ lấy đường dẫn tài nguyên tĩnh phù hợp danh sách cho phép trong device.py và OBB chuẩn của package. OBB được lưu nguyên tệp và tính hash. Bỏ qua vùng hỗn hợp, nhật ký, dữ liệu cá nhân và định dạng không xác nhận. Chỉ kiểm tra quyền tại thư mục files riêng. Không root, không run-as, không giải mã, không truy cập server. Nếu bị từ chối, cần bản xuất tài nguyên tĩnh từ nguồn được cấp quyền để kiểm tra riêng. Không suy ra phiên bản chạy từ version.lua trong APK.
- **Độ tin cậy.** Thống kê Lua và message dựa trên cú pháp văn bản, không chạy mã. SQLite chỉ đọc tên bảng, cột và số dòng từ DB tĩnh. Không suy ra logic server hoặc migration thật. Tên module, UI và tài nguyên chỉ là đầu mối. Nhánh chặn cần cả mã tham chiếu, ma trận và mẫu mã Dev tương ứng. Quy tắc nằm trong `features.py` ở `GUIDES` và `GAPS`. Khi cập nhật game, cần rà lại quy tắc nếu cấu trúc thư mục hoặc handler thay đổi.
- **Lịch sử.** `.history` lưu từng lần công bố hoặc kiểm tra không đổi. `.cache` lưu kết quả phân tích theo SHA-256 và phiên bản bộ phân tích. APK mới vẫn phải đọc từng mục để xác minh nội dung trước khi dùng lại kết quả. Khi đổi cách phân tích, tăng `_SCHEMA` trong inventory.py. Nếu kiểm tra lỗi, giữ nguyên mốc lỗi và bản sao lưu, đối chiếu `SHA256SUMS` với lịch sử trước khi dùng lại. Không tự xóa thư mục.
- **Kiểm thử.** Bộ test chạy trong thư mục tạm, tách khỏi MSI. Để xác nhận một bản thật, dùng `run`, `verify` và kiểm lại `capture.json`. Không đưa APK, dữ liệu tham chiếu, báo cáo riêng hoặc cache vào Git.
