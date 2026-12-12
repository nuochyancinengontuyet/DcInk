# DcInk 1.2

DcInk là ứng dụng Windows viết và vẽ ngoại tuyến bằng chuột hoặc bút cảm ứng. Ứng dụng dùng C# và WPF InkCanvas, tự lưu sổ trên máy và mở lại đúng trang gần nhất.

## Cuộn dọc và tự thêm trang

- DcInk mặc định xếp các trang theo chiều dọc. Nhấn `F8` hoặc chọn **Từng trang** và **Cuộn dọc** trên thanh tiêu đề để đổi cách xem.
- Cuộn chuột hoặc dùng `Page Up` và `Page Down` để xem các trang liền nhau. Bạn có thể viết trực tiếp lên bất kỳ trang nào đang hiện. Mỗi trang có các lớp và lịch sử hoàn tác riêng.
- Khi đã ở cuối sổ, cuộn xuống thêm hoặc nhấn `Page Down` để tạo một trang cùng kiểu giấy với trang cuối. Mỗi đợt cuộn liên tục chỉ tạo một trang.
- Để kéo bằng chuột, nhấn `H` rồi kéo tờ giấy lên hoặc giữ nút chuột giữa và kéo. Khi thấy **Thả để thêm trang**, thả chuột để tạo trang mới. Nhấn `B` để trở về bút viết.
- Tắt **Tự thêm trang** trên thanh dưới cùng khi chỉ muốn đọc. Bạn vẫn có thể bấm **Trang mới** hoặc nhấn `Ctrl+N`.

Hiệu ứng chuyển trang và đóng mở hai cột tuân theo cài đặt hiệu ứng hoạt hình của Windows. Với sổ dài, DcInk chỉ dựng vùng viết cho các trang trong tầm nhìn, các trang kế bên và trang đang chỉnh sửa.

## Ghi bài

- Chọn **Trang mới** để tạo một trang cùng kiểu giấy với trang hiện tại. Bấm tên trang phía trên để đổi tên. Bấm ngôi sao cạnh tên để thêm hoặc bỏ yêu thích.
- Dùng kính lúp trong **Sổ trang** hoặc `Ctrl+F`. Nhập tên có dấu hoặc không dấu, số thứ tự hay `#3` để đến trang 3. Bật **Yêu thích** để lọc. Dùng phím mũi tên và Enter hoặc bấm vào kết quả.
- Mở menu **⋯** dưới ảnh thu nhỏ để đổi tên, đánh dấu, nhân bản, sắp xếp hoặc xóa trang. Bản sao nằm sau bản gốc và có các lớp cùng nét vẽ riêng. Thứ tự trang cũng là thứ tự xuất PDF.
- Chọn mẫu ở **Kiểu giấy** hoặc **⋯ → Kiểu giấy**. Có giấy trơn, kẻ dòng, ô ly, chấm và Cornell. Trên giấy Cornell, ghi tiêu đề ở đầu, từ khóa ở cột trái, nội dung ở cột phải và tóm tắt ở cuối.
- Nhấn `F11` để ẩn cả hai cột khi viết. Nhấn lại để khôi phục bố cục. Khi cửa sổ hẹp, rê chuột lên biểu tượng để xem tên và phím tắt.

## Vẽ và chỉnh sửa

- Chọn màu nhanh hoặc bấm vòng màu để chọn trong bảng 40 màu và nhập mã HEX (ví dụ `#0F766E`). Bút và bút đánh dấu có màu, độ dày riêng. Bút hỗ trợ lực nhấn, làm mịn nét và tẩy bằng đầu bút đảo ngược.
- **Hình** hỗ trợ đường thẳng, mũi tên, chữ nhật, elip và tam giác. Giữ Shift khi kéo để căn góc theo bước 15°, tạo hình vuông, hình tròn hoặc tam giác đều.
- **Chọn** cho phép khoanh vùng nét vẽ để di chuyển và đổi kích thước. **Tẩy nét** xóa cả nét. **Tẩy điểm** xóa từng phần theo cỡ tẩy. Nút thùng rác trên thanh công cụ xóa nét của lớp đang chọn và có thể hoàn tác.
- Cột **Lớp vẽ** hỗ trợ thêm, đổi tên, nhân bản, gộp, sắp xếp, khóa, ẩn và điều chỉnh độ mờ từ 5% đến 100%. Mỗi trang có lịch sử hoàn tác riêng trong phiên làm việc.
- Khi phóng to, dùng **Di chuyển** hoặc kéo chuột giữa để xem vùng khác. `Ctrl + cuộn chuột` phóng theo vị trí con trỏ trong giới hạn cuộn. Thu phóng 25% – 250% giữ nguyên khổ giấy 1200 × 840.
- Nút **Xuất** lưu trang hiện tại thành PNG hoặc toàn bộ sổ thành PDF nhiều trang ở 192 DPI. Bản xuất có nền giấy và các lớp đang hiển thị.

## Phím tắt

| Phím | Chức năng |
| --- | --- |
| B / M | Viết / đánh dấu |
| E / D | Tẩy nét / tẩy điểm |
| L / S / H | Chọn vùng / vẽ hình / di chuyển khung nhìn |
| Esc | Hủy thao tác, bỏ chọn hoặc thoát tập trung |
| Ctrl+Z / Ctrl+Y hoặc Ctrl+Shift+Z | Hoàn tác / làm lại |
| Ctrl+N / Ctrl+D / F2 | Tạo / nhân bản / đổi tên trang |
| Ctrl+F | Tìm trang, lọc yêu thích |
| F8 | Chuyển giữa từng trang và cuộn dọc |
| Page Up / Page Down | Cuộn lên / xuống trong chế độ cuộn dọc |
| Ctrl+PageUp / Ctrl+PageDown | Trang trước / sau |
| Ctrl+S / Ctrl+P | Lưu ngay / xuất PDF |
| F9 / F10 / F11 | Sổ trang / giấy và lớp vẽ / tập trung |
| Ctrl+0 / Ctrl+1 | Vừa trang / 100% |
| Ctrl và phím cộng hoặc trừ | Phóng to / thu nhỏ |
| F1 | Xem phím tắt |

## Dữ liệu

Để sao lưu, đóng ứng dụng rồi sao chép toàn bộ thư mục `%LocalAppData%\DcInk`. Tệp `notebook.json` lưu thứ tự trang, yêu thích, mẫu giấy và thông tin lớp. Thư mục `pages` chứa nét vẽ ISF. Khi đóng ứng dụng, DcInk lưu chế độ xem, tùy chọn tự thêm trang, giao diện (**⋯ → Giao diện**), trạng thái các cột, màu và cỡ bút vào `workspace.json`.

DcInk đọc được sổ cũ dùng tệp ISF đơn. Khi chuyển định dạng, ứng dụng lưu nét trước khi cập nhật danh sách trang. Nếu có cảnh báo lỗi đọc, hãy sao lưu thư mục gốc trước khi vẽ lại trên lớp bị lỗi.

## Chạy trên Windows 10/11

Dùng .NET 10 Desktop Runtime để mở bản đã biên dịch. Để biên dịch và kiểm thử, dùng .NET SDK hỗ trợ `net10.0-windows` với gói Windows Desktop tương ứng.

```powershell
dotnet build -c Release
.\bin\Release\net10.0-windows\DcInk.exe
```

Dùng `dotnet run --project tests/DcInk.Smoke.csproj -c Release` để kiểm thử bố cục sổ 150 trang, thu phóng, tự thêm trang, hình học, chuyển đổi sổ cũ, lưu và đọc nhiều lớp, bảo vệ lớp lỗi, mẫu giấy và PDF. Bộ kiểm thử dùng thư mục tạm.
