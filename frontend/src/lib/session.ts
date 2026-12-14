import { cookies } from "next/headers";

// Token nằm trong cookie httpOnly: JavaScript trên trình duyệt không đọc được,
// nên XSS không lấy trộm được token. Chỉ route handler của Next (phía server) đọc/ghi.
export const ACCESS_COOKIE = "bs_access";
export const REFRESH_COOKIE = "bs_refresh";

export type AuthTokens = {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
};

const secure = process.env.NODE_ENV === "production";

export async function saveSession(tokens: AuthTokens) {
  const jar = await cookies();
  const base = { httpOnly: true, secure, sameSite: "lax" as const, path: "/" };
  jar.set(ACCESS_COOKIE, tokens.accessToken, { ...base, expires: new Date(tokens.accessTokenExpiresAt) });
  jar.set(REFRESH_COOKIE, tokens.refreshToken, { ...base, expires: new Date(tokens.refreshTokenExpiresAt) });
}

export async function clearSession() {
  const jar = await cookies();
  jar.delete(ACCESS_COOKIE);
  jar.delete(REFRESH_COOKIE);
}

export async function readSession() {
  const jar = await cookies();
  return {
    accessToken: jar.get(ACCESS_COOKIE)?.value,
    refreshToken: jar.get(REFRESH_COOKIE)?.value,
  };
}
