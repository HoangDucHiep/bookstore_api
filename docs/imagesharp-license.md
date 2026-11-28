# Giấy phép ImageSharp

Dự án dùng `SixLabors.ImageSharp` 4.x. Bản Release yêu cầu license Six Labors (lấy tại https://sixlabors.com/pricing/, có gói miễn phí cho open source); bản Debug build được không cần khóa.

Khóa được cung cấp qua biến môi trường `SixLaborsLicenseKey` (hoặc file `sixlabors.lic` ở gốc repo). Tuyệt đối không commit khóa: `sixlabors.lic` và `*.lic` đã nằm trong `.gitignore`.

- **Dev local:** Debug không cần gì. Để build Release, đặt biến môi trường `SixLaborsLicenseKey` hoặc tạo `sixlabors.lic`.
- **CI:** thêm GitHub secret `SIXLABORS_LICENSE_KEY`; workflow `ci.yml` truyền vào các bước build, test và docker build.
- **Docker:** khóa được truyền bằng BuildKit secret, chỉ mount ở bước `dotnet publish`, không vào layer hay image cuối:
  `SixLaborsLicenseKey=... docker build --secret id=sixlabors,env=SixLaborsLicenseKey -t bookstore-api .`
  Thiếu khóa thì bước publish dừng với lỗi "No Six Labors license found".
