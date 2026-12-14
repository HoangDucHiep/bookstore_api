"use client";

import { useState } from "react";
import Link from "next/link";
import { AddToCartButton } from "./AddToCartButton";
import { btn, btnLine } from "./buttons";
import { WishlistButton } from "./WishlistButton";

export function BuyBox({ bookId, title, stock, discontinued }: { bookId: string; title: string; stock: number; discontinued: boolean }) {
  const [qty, setQty] = useState(1);

  if (discontinued || stock <= 0) {
    return <p className="mt-5 font-semibold text-sale">{discontinued ? "Ngừng kinh doanh" : "Hết hàng"}</p>;
  }

  const stepBtn = "size-10 grid place-items-center font-bold disabled:opacity-40";
  return (
    <div className="mt-4 space-y-3">
      <p className="text-ok font-semibold">Còn hàng <span className="font-normal text-ink2">({stock} cuốn)</span></p>
      <div className="flex items-center gap-3">
        <span className="font-semibold">Số lượng</span>
        <div className="flex items-center border-2 border-ink rounded-md">
          <button aria-label="Giảm" onClick={() => setQty((q) => Math.max(1, q - 1))} disabled={qty <= 1} className={stepBtn}>−</button>
          <span className="w-10 text-center" aria-live="polite">{qty}</span>
          <button aria-label="Tăng" onClick={() => setQty((q) => Math.min(stock, q + 1))} disabled={qty >= stock} className={stepBtn}>+</button>
        </div>
      </div>
      <AddToCartButton bookId={bookId} title={title} quantity={qty} className={`${btn} w-full`}>Thêm vào giỏ hàng</AddToCartButton>
      <Link href="/cart" className={`${btnLine} w-full`}>Xem giỏ hàng</Link>
      <WishlistButton bookId={bookId} />
      <p className="text-sm text-ink2">Hủy đơn khi chưa giao sẽ hoàn kho và hoàn mã giảm giá.</p>
    </div>
  );
}
