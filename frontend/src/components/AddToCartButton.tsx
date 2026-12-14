"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { ApiError } from "@/lib/client";
import { useCart } from "./CartProvider";
import { useToast } from "./Toast";

export function AddToCartButton({ bookId, title, quantity = 1, className = "", children = "Thêm vào giỏ" }: {
  bookId: string;
  title: string;
  quantity?: number;
  className?: string;
  children?: React.ReactNode;
}) {
  const router = useRouter();
  const { add } = useCart();
  const toast = useToast();
  const [state, setState] = useState<"idle" | "busy" | "done">("idle");

  async function onClick() {
    setState("busy");
    try {
      await add(bookId, quantity, title);
      setState("done");
      setTimeout(() => setState("idle"), 1500);
    } catch (e) {
      setState("idle");
      // 401: chưa đăng nhập, chuyển tới trang đăng nhập rồi quay lại.
      if (e instanceof ApiError && e.status === 401) {
        router.push(`/login?next=${encodeURIComponent(location.pathname)}`);
        return;
      }
      toast({ message: e instanceof Error ? e.message : "Không thêm được vào giỏ", tone: "error" });
    }
  }

  return (
    <button onClick={onClick} disabled={state === "busy"} className={className}>
      {state === "busy" ? "Đang thêm..." : state === "done" ? "Đã thêm" : children}
    </button>
  );
}
