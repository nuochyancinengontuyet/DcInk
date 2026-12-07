# DcInk

Ứng dụng Windows ghi chú bài học và vẽ bản vẽ offline, xây dựng bằng **C# + WPF (`InkCanvas`)**.

## Tính năng hiện tại
- Chạy offline trực tiếp qua `DcInk.exe`, không cần trình duyệt hay kết nối mạng.
- Vẽ mượt bằng chuột hoặc bút cảm ứng (hỗ trợ lực nhấn và đầu tẩy đảo ngược của bút cảm ứng).
- Công cụ **Bút**, **Đánh dấu**, **Tẩy nét**, chọn màu và cỡ nét.
- **Hoàn tác / Làm lại**, **Xóa hết**, và **Xuất PNG**.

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
| `Ctrl + Z` | Hoàn tác |
| `Ctrl + Shift + Z` hoặc `Ctrl + Y` | Làm lại |
| `Ctrl + S` | Xuất PNG |
