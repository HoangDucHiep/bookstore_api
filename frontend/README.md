# BookStore Frontend

Next.js (App Router) + TypeScript + Tailwind CSS. Thiết kế "hiệu sách": xem `design/mockup.html`.

## Chạy local

```bash
cp .env.example .env.local   # API_BASE_URL trỏ tới backend
npm install
npm run dev                  # http://localhost:3000
```

Backend chạy ở `http://localhost:8080` (xem README gốc).

## Cách gọi API

Trình duyệt chỉ gọi `/api/...` của Next. Route handler `src/app/api/[...path]/route.ts` chuyển tiếp sang backend,
gắn `Authorization: Bearer` từ cookie httpOnly và tự refresh token khi gặp 401. Token không bao giờ xuất hiện trong JavaScript của trình duyệt.

| Biến | Ý nghĩa |
|---|---|
| `API_BASE_URL` | Địa chỉ backend (chỉ dùng phía server) |
