# DcInk

Ứng dụng Windows ghi chú bài học và vẽ bản vẽ offline, xây dựng bằng **C# + WPF (`InkCanvas`)**.

## Tính năng hiện tại
- **Giao diện kính mờ & đồng bộ theme Windows**: dùng nền kính mờ Acrylic/Mica Windows 11, thanh công cụ nổi bo góc, cột Sổ trang trong suốt, chuyển trang nhanh `◀ 1/N ▶`, tự động đổi **Sáng / Tối** theo hệ thống Windows (hoặc chọn thủ công trong **`⋯` → `Giao diện`**).
- **Sổ nhiều trang**: dải preview trang gọn nhẹ bên trái (chỉ hiện ảnh thu nhỏ, thu gọn bằng `F9`), tạo trang mới, đổi tên/xóa trang qua menu `⋯` trên từng trang; mỗi trang giữ **kiểu giấy riêng (`Trơn`, `Kẻ dòng`, `Ô ly`)**, nhiều layer và lịch sử `Undo`/`Redo` độc lập trên canvas cố định **1200 × 840 px**.
- **Quản lý đa lớp (Layers) bên phải (`F10`)**: thanh tool **Layer** riêng hỗ trợ thêm/xóa/đổi tên layer, bật/tắt hiển thị (`👁`), khóa chỉnh sửa (`🔒`), chỉnh độ mờ trực tiếp (`5% – 100%`), sắp xếp thứ tự trên/dưới (`↑`/`↓`), nhân bản và gộp xuống dưới (`⤓`); lưu tự động theo từng trang và ghép đúng lớp khi xuất PNG/PDF.
- **Thu phóng linh hoạt**: mở mặc định ở chế độ **Vừa trang** (không bị thừa thanh cuộn), hỗ trợ **100%**, thanh trượt zoom **25% – 250%** và `Ctrl + cuộn chuột`, vẫn giữ nguyên tọa độ nét vẽ gốc và khổ xuất ảnh 1200 × 840 px.
- **Hỗ trợ chuột và bút cảm ứng**: bật lực nhấn (`IgnorePressure = false`), làm mịn nét (`FitToCurve`), tự chuyển sang tẩy nét khi lật đầu tẩy của bút, và hiển thị trạng thái lực nhấn trực tiếp trên thanh trạng thái.
- **Công cụ vẽ, hình, tẩy & chọn vùng**: **Bút**, **Đánh dấu**, **Tẩy nét**, **Tẩy điểm** (chỉnh được cỡ tẩy), **Chọn vùng (`L`)** (khoanh lasso, kéo di chuyển và **đổi kích thước góc** với hoàn tác một bước), **Hình (`S`)** (**Đường thẳng**, **Mũi tên**, **Chữ nhật**, giữ `Shift` để căn thẳng/vuông), chọn màu, cỡ nét và **Xóa toàn bộ nét**.
- **Tự lưu cục bộ**: lưu cấu trúc sổ (kèm kiểu giấy từng trang) tại `%LocalAppData%\DcInk\notebook.json` và nét vẽ từng trang (`.isf`) trong `%LocalAppData%\DcInk\pages\`, tự động khôi phục đúng trang đang mở và toàn bộ nét vẽ khi mở lại `DcInk.exe`.
- **Xuất PNG & PDF offline**: xuất trang hiện tại ra **PNG** hoặc xuất toàn bộ sổ ra **PDF nhiều trang** kèm đúng nền giấy (`Trơn` / `Kẻ dòng` / `Ô ly`) của từng trang (render 192 DPI, không cần thư viện ngoài).

## Yêu cầu & chạy trên Windows
- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (hoặc .NET 10+ Desktop Runtime để chạy file đã build)

### Build và chạy
```powershell
dotnet build -c Release
.\bin\Release\net10.0-windows\DcInk.exe
```

Hoặc chạy trực tiếp trong quá trình phát triển:
```powershell
dotnet run
```

## Phím tắt

| Phím | Chức năng |
| --- | --- |
| `B` | Bút |
| `M` | Đánh dấu |
| `E` | Tẩy nét |
| `D` | Tẩy điểm |
| `L` | Chọn vùng (lasso), di chuyển & đổi kích thước nét |
| `S` | Công cụ Hình (Đường thẳng / Mũi tên / Chữ nhật; giữ `Shift` để căn thẳng/vuông) |
| `Esc` | Bỏ vùng chọn / hủy kéo hình |
| `Ctrl + Z` | Hoàn tác (trên trang hiện tại) |
| `Ctrl + Shift + Z` hoặc `Ctrl + Y` | Làm lại (trên trang hiện tại) |
| `Ctrl + N` | Tạo trang mới |
| `F2` | Đổi tên trang đang chọn |
| `F9` | Ẩn / hiện dải preview trang bên trái |
| `F10` | Ẩn / hiện thanh Layer bên phải |
| `Ctrl + 0` | Vừa trang |
| `Ctrl + 1` | Thu phóng 100% |
| `Ctrl + (+ / -)` hoặc `Ctrl + cuộn chuột` | Phóng to / thu nhỏ |
| `Ctrl + PageUp` / `Ctrl + PageDown` | Chuyển trang trước / sau |
| `Ctrl + S` | Lưu ngay sổ ghi chú |
| `Ctrl + P` | Xuất toàn bộ sổ ra PDF |
