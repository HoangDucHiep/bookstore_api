// Địa chỉ backend. Chỉ dùng phía server (route handler, Server Component), không lộ ra trình duyệt.
export const API_BASE_URL = (process.env.API_BASE_URL ?? "http://localhost:8080").replace(/\/$/, "");
export const API_PREFIX = `${API_BASE_URL}/api/v1`;
