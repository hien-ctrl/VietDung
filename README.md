# Viết Đúng

**Sửa lỗi gõ tiếng Việt và tiếng Anh khi soạn thảo trên Windows.** Viết Đúng kiểm tra từ vừa gõ sau khi bạn nhấn phím cách, sửa cả đoạn văn bản đã dán và cho phép hoàn tác khi ứng dụng đoán sai. Bạn có thể bổ sung từ điển cá nhân và đặt ngoại lệ cho từng ứng dụng.

**Windows 10 và 11** · .NET Framework 4.8 · C# và WPF · [Các bản tải về](https://github.com/hien-ctrl/VietDung/releases)

![Màn hình Viết Đúng 1.2 với ô soạn thảo, từ điển và thiết lập tự học](docs/offline.png)

## Chọn phiên bản

| Phiên bản | Phù hợp khi | Tải về |
| --- | --- | --- |
| **Ngoại tuyến 1.2** | Bạn muốn sửa nhanh bằng từ điển trên máy, tự học từ các lần sửa thủ công và không cần API. | [Gói Windows và tiện ích Chrome/Edge](https://github.com/hien-ctrl/VietDung/releases/download/v1.2.0/VietDung-1.2-Windows.zip) |
| **AI 2.0.1** | Bạn cần kiểm tra theo ngữ cảnh với Gemini, OpenAI hoặc Groq. Khi chưa cấu hình AI, bạn vẫn dùng được từ điển trên máy. | [Gói Windows có AI](https://github.com/hien-ctrl/VietDung/releases/download/v2.0.1/VietDung-AI-2.0.1-Windows.zip) |

## Bắt đầu trong một phút

1. Thoát phiên bản cũ ở khay hệ thống. Giải nén **một** trong hai gói và mở `VietDung-1.2.exe` hoặc `VietDung-AI-2.0.1.exe`. Chương trình chưa ký số. Bạn có thể tự biên dịch từ mã nguồn bên dưới.
2. Bật **Tự sửa khi gõ**. Trong ô **Soạn thảo**, gõ `đnag` rồi nhấn **Space**. Thử tiếp `khôgn` và nhấn **Space**. Kết quả mong đợi là **đang không**.
3. Với văn bản có sẵn, dán vào ô soạn thảo và bấm **Sửa cả đoạn**. Kiểm tra tên riêng và thuật ngữ trước khi sao chép.
4. Chọn **Thu xuống khay** để tiếp tục sử dụng trong các ứng dụng tương thích. Nhấp đúp biểu tượng cạnh đồng hồ để mở lại. Nút **X** sẽ thoát chương trình.

| Phím | Thao tác |
| --- | --- |
| **Ctrl + Alt + F8** | Tạm dừng hoặc tiếp tục tự sửa. |
| **Ctrl + Alt + Z** | Hoàn tác lần sửa gần nhất. |
| **L** | Ở bản 1.2, nhấn riêng phím L trong 15 giây để lùi từng lần sửa. |
| **Ctrl + Enter** | Ở bản AI, kiểm tra vùng chọn hoặc nội dung ô soạn thảo trong ứng dụng. |

Nếu tổ hợp phím bị ứng dụng khác chiếm, xem trạng thái trong **Cài đặt** hoặc dùng các nút trên giao diện.

## Tùy chỉnh cho công việc của bạn

### Học từ cách bạn sửa lỗi

Trong bản 1.2, bật **Tự học** và sửa cùng một lỗi bằng tay ở hai lần gõ riêng biệt. Vào **Tự học → Từ thường sai** để xem cặp từ đạt 2/2. Chọn **Ghi nhớ** nếu muốn ứng dụng tự sửa cặp này trong những lần sau.

### Kiểm tra theo ngữ cảnh

Trong bản 2.0.1, mở **Kết nối AI**, chọn nhà cung cấp và nhập khóa của bạn. Bấm **Kiểm tra** rồi **Lưu và bật AI**. Nên thử chế độ **Thủ công** trước. Bôi đen nội dung, nhấn **Ctrl + Enter**, đọc đề xuất và chọn **Áp dụng** hoặc **Bỏ qua**. Mỗi lần kiểm tra thủ công nhận tối đa 2.000 ký tự.

### Dùng trên Chrome và Edge

Gói ngoại tuyến có [tiện ích cho trình duyệt](Chrome-Edge/). Mở `chrome://extensions` hoặc `edge://extensions`, bật chế độ nhà phát triển, chọn **Tải tiện ích đã giải nén** và trỏ đến thư mục `Chrome-Edge`. Trong tab cần gõ, bấm biểu tượng Viết Đúng rồi chọn **Bật cho thẻ này**. Tắt nhóm trình duyệt trong ứng dụng Windows để tránh sửa hai lần.

## Dữ liệu và giới hạn

- Viết Đúng hỗ trợ bộ gõ tiếng Việt sẵn có. Một số ô nhập tùy biến không cho phép đọc hoặc sửa vùng chữ cạnh con trỏ. Hãy dùng ô soạn thảo tích hợp khi gặp tình huống này.
- Bản 1.2 xử lý tại máy. Chức năng tự học theo dõi phần chữ gần con trỏ, lưu cặp từ và số lần chỉnh sửa. Hãy thêm ứng dụng nhạy cảm vào **Ngoại lệ** hoặc tạm dừng trước khi nhập dữ liệu riêng tư.
- Khi dùng AI, đoạn văn cần kiểm tra được gửi tới nhà cung cấp đã chọn. Dịch vụ có thể tính phí. Nếu bật **Lưu khóa trên máy này**, ứng dụng dùng Windows DPAPI theo tài khoản hiện tại. Có thể giữ khóa chỉ trong phiên đang dùng.
- Xem [hướng dẫn ngoại tuyến](docs/offline.txt) và [hướng dẫn bản AI](docs/ai.txt) để quản lý hồ sơ, xuất từ điển, cấu hình và gỡ cài đặt.

## Biên dịch và kiểm thử

Trên Windows có .NET Framework 4.8, mở PowerShell tại thư mục gốc của kho. Ví dụ sau biên dịch bản ngoại tuyến. Đổi `offline` thành `ai` để biên dịch bản AI.

```powershell
Set-Location .\offline
.\build.cmd
.\build.cmd test
.\Test.exe
```

Bộ kiểm thử AI dùng phản hồi HTTP mô phỏng, không cần khóa thật. Nếu đã cài Node.js, chạy thêm `node web-test.js` và `node web-input-test.js` trong thư mục [offline/](offline/) để kiểm tra tiện ích trình duyệt.
