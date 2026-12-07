# DcInk

Ứng dụng Windows ghi chú bài học và vẽ bản vẽ offline, xây dựng bằng **C# + WPF (`InkCanvas`)**.

## Tính năng hiện tại
- **Canvas một trang cố định (1200 × 840 px)** chạy hoàn toàn offline qua `DcInk.exe`.
- **Hỗ trợ chuột và bút cảm ứng**: bật lực nhấn (`IgnorePressure = false`), làm mịn nét (`FitToCurve`), tự chuyển sang tẩy nét khi lật đầu tẩy của bút, và hiển thị trạng thái lực nhấn trực tiếp trên thanh trạng thái.
- **Công cụ vẽ & tẩy**: **Bút**, **Đánh dấu**, **Tẩy nét**, **Tẩy điểm** (chỉnh được cỡ tẩy), chọn màu và cỡ nét.
- **Hoàn tác / Làm lại** (`Undo`/`Redo`) cho mọi thao tác vẽ, tẩy nét, tẩy điểm và xóa hết.
- **Tự lưu cục bộ (`.isf`)**: tự động lưu tại `%LocalAppData%\DcInk\autosave.isf` sau mỗi thay đổi và khi đóng ứng dụng, mở lại đúng nguyên nét vẽ và dữ liệu lực nhấn.
- **Xuất PNG** toàn bộ trang 1200 × 840 px.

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
| `Ctrl + Z` | Hoàn tác |
| `Ctrl + Shift + Z` hoặc `Ctrl + Y` | Làm lại |
| `Ctrl + S` | Xuất PNG |
