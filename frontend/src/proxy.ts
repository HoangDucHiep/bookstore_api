import { NextResponse, type NextRequest } from "next/server";

// Chặn sớm các trang cần đăng nhập. Đây chỉ là tiện ích UX: quyền thật vẫn do backend kiểm.
export function proxy(request: NextRequest) {
  if (!request.cookies.has("bs_refresh")) {
    const url = new URL("/login", request.url);
    url.searchParams.set("next", request.nextUrl.pathname + request.nextUrl.search);
    return NextResponse.redirect(url);
  }
}

export const config = {
  matcher: ["/account/:path*", "/checkout", "/orders/:path*", "/admin/:path*"],
};
