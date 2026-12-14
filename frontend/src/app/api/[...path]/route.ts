import { API_PREFIX } from "@/lib/config";
import { clearSession, readSession, saveSession, type AuthTokens } from "@/lib/session";

// Trình duyệt chỉ gọi /api/... của Next (cùng origin nên không cần CORS).
// File này chuyển tiếp sang backend, gắn Bearer token từ cookie và tự refresh khi gặp 401.

type Ctx = { params: Promise<{ path: string[] }> };

async function callApi(url: string, req: Request, body: ArrayBuffer | undefined, accessToken?: string) {
  const headers = new Headers();
  const type = req.headers.get("content-type");
  if (type) headers.set("content-type", type);
  const lang = req.headers.get("accept-language");
  if (lang) headers.set("accept-language", lang);
  // Backend lấy IP khách để tạo link VNPay và rate limit; Next đứng giữa nên phải chuyển tiếp.
  const forwarded = req.headers.get("x-forwarded-for");
  if (forwarded) headers.set("x-forwarded-for", forwarded);
  if (accessToken) headers.set("authorization", `Bearer ${accessToken}`);
  return fetch(url, { method: req.method, headers, body, cache: "no-store" });
}

async function refresh(refreshToken: string): Promise<string | null> {
  const res = await fetch(`${API_PREFIX}/auth/refresh`, {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify({ refreshToken }),
    cache: "no-store",
  });
  if (!res.ok) return null;
  const tokens = (await res.json()) as AuthTokens;
  await saveSession(tokens);
  return tokens.accessToken;
}

function relay(res: Response, bodyOverride?: BodyInit | null) {
  const headers = new Headers();
  const type = res.headers.get("content-type");
  if (type) headers.set("content-type", type);
  const retry = res.headers.get("retry-after");
  if (retry) headers.set("retry-after", retry);
  const location = res.headers.get("location");
  if (location) headers.set("location", location);
  const noBody = res.status === 204 || res.status === 304;
  return new Response(noBody ? null : (bodyOverride ?? res.body), { status: res.status, headers });
}

async function handle(req: Request, ctx: Ctx) {
  const { path } = await ctx.params;
  const route = path.join("/");
  const url = `${API_PREFIX}/${route}${new URL(req.url).search}`;
  const hasBody = req.method !== "GET" && req.method !== "HEAD";
  const body = hasBody ? await req.arrayBuffer() : undefined;
  const session = await readSession();

  // Đăng xuất: backend cần refresh token để thu hồi; trình duyệt không có nó nên lấy từ cookie.
  if (route === "auth/logout") {
    if (session.refreshToken) {
      await fetch(`${API_PREFIX}/auth/logout`, {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({ refreshToken: session.refreshToken }),
        cache: "no-store",
      }).catch(() => undefined);
    }
    await clearSession();
    return new Response(null, { status: 204 });
  }

  let accessToken = session.accessToken;
  if (!accessToken && session.refreshToken && route !== "auth/login") {
    accessToken = (await refresh(session.refreshToken)) ?? undefined;
  }

  let res = await callApi(url, req, body, accessToken);

  if (res.status === 401 && session.refreshToken && !route.startsWith("auth/")) {
    const renewed = await refresh(session.refreshToken);
    if (renewed) res = await callApi(url, req, body, renewed);
    else await clearSession();
  }

  // Đăng nhập: giữ token trong cookie, không trả về cho trình duyệt.
  if (route === "auth/login" && res.ok) {
    await saveSession((await res.json()) as AuthTokens);
    return Response.json({ ok: true });
  }

  return relay(res);
}

export { handle as GET, handle as POST, handle as PUT, handle as PATCH, handle as DELETE };
