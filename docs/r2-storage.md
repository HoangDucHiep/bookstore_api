# Cloudflare R2 Storage

Bật bằng `Storage__Provider=R2` (mặc định là `Local`); ứng dụng dừng ngay lúc khởi động nếu thiếu biến `R2__*`:

- `R2__AccountId`: Cloudflare Account ID (endpoint `https://<AccountId>.r2.cloudflarestorage.com`)
- `R2__AccessKeyId` / `R2__SecretAccessKey`: cặp khóa API token có quyền Object Read & Write trên bucket
- `R2__BucketName`: tên bucket R2
- `R2__PublicBaseUrl`: domain công khai (`https://pub-...r2.dev` hoặc custom domain) để ghép URL ảnh trả về
