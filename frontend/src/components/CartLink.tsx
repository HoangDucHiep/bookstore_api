"use client";

import Link from "next/link";
import { useCart } from "./CartProvider";

export function CartLink() {
  const { count } = useCart();
  return (
    <Link href="/cart" aria-label={count > 0 ? `Giỏ hàng, ${count} cuốn` : "Giỏ hàng"}>
      Giỏ hàng
      {/* key đổi theo số lượng để chạy lại hiệu ứng mỗi lần số thay đổi */}
      {count > 0 && <span key={count} className="ml-1 inline-block animate-[pop_0.35s_ease-out]">({count})</span>}
    </Link>
  );
}
