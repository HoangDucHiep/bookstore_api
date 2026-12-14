"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { api, ApiError } from "@/lib/client";

export function AddToCartButton({ bookId, quantity = 1, className = "", children = "Thêm vào giỏ" }: {
  bookId: string;
  quantity?: number;
  className?: string;
  children?: React.ReactNode;
}) {
  const router = useRouter();
  const [state, setState] = useState<"idle" | "busy" | "done">("idle");
  const [error, setError] = useState("");

  async function add() {
    setState("busy");
    setError("");
    try {
      await api("cart/items", { json: { bookId, quantity } });
      setState("done");
      router.refresh();
    } catch (e) {
      // 401: chưa đăng nhập, chuyển tới trang đăng nhập rồi quay lại.
      if (e instanceof ApiError && e.status === 401) {
        router.push(`/login?next=${encodeURIComponent(location.pathname)}`);
        return;
      }
      setError(e instanceof Error ? e.message : "Không thêm được vào giỏ");
      setState("idle");
    }
  }

  return (
    <span className="inline-flex flex-col">
      <button onClick={add} disabled={state === "busy"} className={className}>
        {state === "done" ? "Đã thêm vào giỏ" : children}
      </button>
      {error && <span role="alert" className="text-sale text-sm mt-1">{error}</span>}
    </span>
  );
}
