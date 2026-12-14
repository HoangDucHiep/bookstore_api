"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { api, ApiError } from "@/lib/client";

export function WishlistButton({ bookId }: { bookId: string }) {
  const router = useRouter();
  const [saved, setSaved] = useState(false);

  async function save() {
    try {
      await api(`wishlist/${bookId}`, { method: "POST" });
      setSaved(true);
    } catch (e) {
      if (e instanceof ApiError && e.status === 401) router.push(`/login?next=${encodeURIComponent(location.pathname)}`);
      else if (e instanceof ApiError && e.status === 409) setSaved(true); // đã có trong danh sách yêu thích
    }
  }

  return <button onClick={save} className="font-semibold text-teal underline underline-offset-4 self-start">{saved ? "Đã lưu vào yêu thích" : "Lưu lại"}</button>;
}
