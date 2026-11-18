# Deploy lên AWS EC2 bằng Docker Compose

Một máy EC2 chạy ba container: `caddy` (HTTPS), `api` và `db` (Postgres). Chỉ Caddy mở cổng 80/443. File dùng: `docker-compose.prod.yml` và `Caddyfile` ở gốc repo.

Vì sao chọn EC2 thay vì nền tảng PaaS miễn phí: máy không bị ngủ, nên job nền (hủy đơn hết hạn, gửi email) và IPN của VNPay luôn chạy. Chi phí và hạn mức free tier của AWS thay đổi theo thời điểm và theo loại tài khoản, hãy kiểm tra trang Billing của bạn trước khi tạo tài nguyên.

## 1. Chuẩn bị

- Tài khoản AWS, và khóa SSH (key pair) tạo trong EC2.
- Một domain miễn phí ở https://www.duckdns.org (VD `bookstore-demo.duckdns.org`). VNPay yêu cầu IPN URL có HTTPS nên cần một tên miền, không dùng IP trần được.
- Khóa Resend (`Resend__ApiKey`) và địa chỉ gửi (`Email__From`). Gói miễn phí thường chỉ gửi được tới email của chính bạn trừ khi bạn xác minh domain, xem `docs/resend-email.md`.
- Khóa Six Labors (`SixLaborsLicenseKey`), xem `docs/imagesharp-license.md`.
- Cặp `TmnCode` và `HashSecret` của VNPay sandbox.

## 2. Tạo máy EC2

1. EC2, Launch instance: Ubuntu Server 24.04 LTS, loại máy được đánh dấu "Free tier eligible" trong console, ổ đĩa 20 GB.
2. Security group: cổng 22 chỉ cho IP của bạn, cổng 80 và 443 cho mọi nơi (`0.0.0.0/0`).
3. Cấp một Elastic IP và gắn vào máy để IP không đổi khi khởi động lại. Kiểm tra mục phí IPv4 công cộng trong Billing.
4. Vào DuckDNS, tạo subdomain và trỏ về Elastic IP.

## 3. Cài đặt trên máy

```bash
ssh -i <key>.pem ubuntu@<elastic-ip>

# Docker
curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker ubuntu && exit   # đăng nhập lại để nhận quyền

# Máy 1 GB RAM dễ hết bộ nhớ khi build .NET: thêm 2 GB swap
sudo fallocate -l 2G /swapfile && sudo chmod 600 /swapfile
sudo mkswap /swapfile && sudo swapon /swapfile
```

## 4. Lấy code và cấu hình

```bash
git clone https://github.com/HoangDucHiep/bookstore_api.git
cd bookstore_api
nano .env.prod      # nội dung ở dưới
chmod 600 .env.prod
```

Nội dung `.env.prod` (đây là file chứa bí mật: không commit, không gửi cho ai):

```text
DOMAIN=<subdomain>.duckdns.org
POSTGRES_PASSWORD=<mật khẩu mạnh, ngẫu nhiên>
Jwt__Secret=<chuỗi ngẫu nhiên từ 32 ký tự trở lên>
Admin__Email=<email admin>
Admin__Password=<mật khẩu admin mạnh>
DemoSeed__CustomerEmail=customer@bookstore.local
DemoSeed__CustomerPassword=<mật khẩu khách demo>
Email__From=<địa chỉ gửi, vd onboarding@resend.dev>
Resend__ApiKey=<khóa Resend>
SixLaborsLicenseKey=<khóa Six Labors>
VnPay__TmnCode=<TmnCode>
VnPay__HashSecret=<HashSecret>
VnPay__BaseUrl=https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html
Cors__AllowedOrigins=
```

`VnPay__ReturnUrl` và `VnPay__IpnUrl` do compose tự ghép từ `DOMAIN`, không cần điền. Gợi ý tạo chuỗi ngẫu nhiên: `openssl rand -base64 36`.

Demo công khai nên **đổi mật khẩu mặc định** của admin và khách demo, vì tài khoản demo nằm trong README.

## 5. Chạy

```bash
set -a; . ./.env.prod; set +a
docker compose -f docker-compose.prod.yml up -d --build
docker compose -f docker-compose.prod.yml logs -f api
```

`set -a` nạp biến vào môi trường của lệnh, cần thiết để Docker đọc `SixLaborsLicenseKey` làm BuildKit secret. API tự áp migration (`Database__AutoMigrate=true`), tạo admin và dữ liệu demo khi khởi động (môi trường `Demo`).

Kiểm tra:
- `https://<domain>/health` trả 200.
- `https://<domain>/swagger` mở được Swagger (bật bằng `Swagger__Enabled=true`).
- Lần đầu Caddy cần vài chục giây để xin chứng chỉ. Cổng 80 và 443 phải mở ra Internet.

## 6. Đăng ký VNPay

Điền form đăng ký sandbox tại trang VNPay với:
- Địa chỉ Website: `https://<domain>/`
- IPN URL: `https://<domain>/api/v1/payments/vnpay/ipn`

VNPay gửi `TmnCode` và `HashSecret` mới về email. Cập nhật `.env.prod` rồi chạy lại bước 5 (`up -d` tạo lại container với cấu hình mới). Sau đó thử một giao dịch thật, lần này IPN sẽ tự đến.

## 7. Cập nhật, sao lưu, dọn dẹp

Khi đã bật CD (mục 9), mỗi lần merge vào `main` sẽ tự deploy. Cập nhật bằng tay (build ngay trên máy):

```bash
git pull
set -a; . ./.env.prod; set +a
docker compose -f docker-compose.prod.yml up -d --build

# Sao lưu DB
docker compose -f docker-compose.prod.yml exec -T db pg_dump -U postgres bookstore > backup.sql
```

Khi không dùng nữa hãy dừng hoặc xóa máy EC2 và Elastic IP để tránh phát sinh phí.

## 8. Lưu ý

- Swagger công khai là chủ ý để có link demo. Rate limiter (5 request/phút/IP cho `auth/*`) vẫn bảo vệ các endpoint đăng nhập.
- `ForwardedHeaders__KnownNetworks=172.16.0.0/12` là dải mạng bridge mặc định của Docker, nơi Caddy chạy. Nhờ đó rate limiter thấy IP thật của khách. Nếu thấy mọi người dùng chung một giới hạn, kiểm tra lại dải mạng bằng `docker network inspect`.
- Ảnh upload lưu trên đĩa của máy (volume `uploads`). Mất máy là mất ảnh; dùng R2 (`docs/r2-storage.md`) nếu cần bền hơn.
- Email demo chỉ gửi được tới người nhận mà Resend cho phép, xem `docs/resend-email.md`.

## 9. Deploy tự động (CD)

`.github/workflows/cd.yml` chạy sau mỗi lần CI xanh trên `main`:

```text
CI xanh trên main
  → build image Docker trên GitHub Actions, đẩy lên GHCR với tag = SHA commit (và latest)
  → SSH vào EC2, chạy scripts/deploy-ec2.sh <sha>: git pull, docker compose pull api, up -d
  → curl https://<EC2_HOST>/health tới khi trả 200 (tối đa 2 phút)
```

Build trên runner của GitHub thay vì trên máy 1 GB RAM, và khóa Six Labors chỉ cần nằm ở GitHub secret.

### Thiết lập một lần

1. **Khóa SSH riêng cho GitHub** (trên máy của bạn, không dùng khóa cá nhân):
   ```bash
   ssh-keygen -t ed25519 -f gh-deploy -N "" -C "github-deploy"
   ```
   Thêm nội dung `gh-deploy.pub` vào cuối `~/.ssh/authorized_keys` của user `ubuntu` trên EC2.
2. **Fingerprint của server** (trên máy của bạn): `ssh-keyscan <domain>`. Giữ lại toàn bộ kết quả.
3. **GitHub, Settings → Environments:** tạo environment `production`. Có thể bật *Required reviewers* để mỗi lần deploy phải bấm duyệt.
4. **Secrets của environment `production`:**

   | Secret | Giá trị |
   |---|---|
   | `EC2_HOST` | Domain của máy (vd `bookstore.hoanghiep.online`); dùng cho cả SSH lẫn kiểm tra `/health` |
   | `EC2_SSH_KEY` | Toàn bộ nội dung file `gh-deploy` (khóa riêng) |
   | `EC2_KNOWN_HOSTS` | Kết quả `ssh-keyscan` ở bước 2 |

   `SIXLABORS_LICENSE_KEY` đã có ở secret của repo.
5. **Cổng 22:** runner của GitHub dùng IP thay đổi liên tục, nên security group phải cho SSH từ mọi nơi (`0.0.0.0/0`). Bù lại, chỉ cho đăng nhập bằng khóa: trong `/etc/ssh/sshd_config` đặt `PasswordAuthentication no`, rồi `sudo systemctl restart ssh`. Cách chặt hơn là AWS SSM Run Command (không mở cổng 22), đổi lại phải cấu hình IAM.
6. **Lần đầu sau khi merge:** CD đẩy package `bookstore_api` lên GHCR ở chế độ private. Vào GitHub → Packages → `bookstore_api` → Package settings → đổi *visibility* sang **Public**, để EC2 kéo image không cần đăng nhập. Sau đó chạy lại job CD (Actions → CD → *Re-run jobs*).

### Quay lại bản cũ

Mỗi image có tag là SHA commit. Trên EC2:

```bash
bash ~/bookstore_api/scripts/deploy-ec2.sh <sha-của-bản-cũ>
```

Migration chỉ chạy tiến khi API khởi động. Trước khi deploy bản có migration đổi schema, hãy sao lưu DB (mục 7), vì quay lại image cũ không tự đảo ngược schema.

