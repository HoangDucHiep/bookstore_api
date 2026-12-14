"use client";

import { ApiError, toApiError } from "@/lib/api";

/** Gọi API từ trình duyệt qua proxy /api của Next (token nằm trong cookie httpOnly). */
export async function api<T = unknown>(path: string, init?: { method?: string; json?: unknown; form?: FormData }): Promise<T> {
  const res = await fetch(`/api/${path.replace(/^\//, "")}`, {
    method: init?.method ?? (init?.json || init?.form ? "POST" : "GET"),
    headers: init?.json ? { "content-type": "application/json" } : undefined,
    body: init?.form ?? (init?.json ? JSON.stringify(init.json) : undefined),
  });
  if (!res.ok) throw await toApiError(res);
  if (res.status === 204) return undefined as T;
  return res.json() as Promise<T>;
}

export { ApiError };
