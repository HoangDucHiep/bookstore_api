"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { api, ApiError } from "@/lib/client";
import { vnd } from "@/lib/format";
import type { CouponPreview } from "@/lib/types";
import { Bill } from "@/components/Bill";
import { useCart } from "@/components/CartProvider";
import { useSession } from "@/components/SessionProvider";
import { Loading } from "@/components/Loading";
import { btn, btnLine } from "@/components/buttons";

export default function CartPage() {
  const router = useRouter();
  const { me } = useSession();
  const { cart, setQty, remove } = useCart();
  const [coupon, setCoupon] = useState("");
  const [applied, setApplied] = useState("");
  const [preview, setPreview] = useState<CouponPreview | null>(null);
  const subtotal = cart?.subtotal ?? 0;

  useEffect(() => { if (me === null) router.push("/login?next=/cart"); }, [me, router]);

  // Giảm giá phụ thuộc tổng tiền nên hỏi lại server, nhưng chờ người dùng ngừng bấm rồi mới gọi.
  useEffect(() => {
    if (!applied) return;
    let stale = false;
    const timer = setTimeout(() => {
      api<{ couponPreview?: CouponPreview | null }>(`cart?couponCode=${encodeURIComponent(applied)}`)
        .then((c) => { if (!stale) setPreview(c.couponPreview ?? null); })
        .catch((e) => { if (!stale && e instanceof ApiError) setPreview(null); });
    }, 400);
    return () => { stale = true; clearTimeout(timer); };
  }, [applied, subtotal]);

  if (!cart) return <div className="mx-auto max-w-[1200px] px-6 py-10"><Loading /></div>;

  if (cart.items.length === 0) {
    return (
      <div className="mx-auto max-w-[1200px] px-6 py-10">
        <h1 className="text-4xl mb-4">Giỏ hàng</h1>
        <p className="mb-5">Giỏ hàng đang trống.</p>
        <Link href="/books" className={btn}>Chọn sách</Link>
      </div>
    );
  }

  const activePreview = applied ? preview : null;
  const discount = activePreview?.isValid ? activePreview.discount : 0;
  const rows = [
    { label: "Tạm tính", value: vnd(cart.subtotal) },
    ...(discount > 0 ? [{ label: `Mã ${activePreview!.couponCode}`, value: `-${vnd(discount)}`, tone: "sale" as const }] : []),
    { label: "Phí giao hàng", value: "Tính ở bước thanh toán" },
  ];

  return (
    <div className="mx-auto max-w-[1200px] px-6 py-10">
      <h1 className="text-4xl mb-6">Giỏ hàng</h1>
      <div className="grid gap-10 lg:grid-cols-[1fr_380px]">
        <ul className="border-t-2 border-ink">
          {cart.items.map((i) => (
            <li key={i.id} className="flex gap-5 py-5 border-b border-rule">
              {/* eslint-disable-next-line @next/next/no-img-element */}
              {i.primaryThumbnailUrl && <img src={i.primaryThumbnailUrl} alt="" className="w-20 h-28 object-cover shadow-[3px_4px_0_rgba(15,46,45,0.18)]" />}
              <div className="flex-1">
                <Link href={`/books/${i.slug}`} className="font-bold hover:underline">{i.title}</Link>
                {!i.isValid && <p className="text-sale text-sm">{i.invalidReason ?? "Không thể mua cuốn này"}</p>}
                <div className="mt-3 flex items-center gap-4">
                  <div className="flex items-center border-2 border-ink rounded-md">
                    <button aria-label="Giảm" disabled={i.quantity <= 1} onClick={() => setQty(i.bookId, i.quantity - 1)} className="size-10 disabled:opacity-40">−</button>
                    <span className="w-10 text-center" aria-live="polite">{i.quantity}</span>
                    <button aria-label="Tăng" disabled={i.quantity >= i.stock} onClick={() => setQty(i.bookId, i.quantity + 1)} className="size-10 disabled:opacity-40">+</button>
                  </div>
                  <button onClick={() => remove(i.bookId)} className="underline underline-offset-4">Xóa</button>
                </div>
              </div>
              <div className="text-right">
                <b>{vnd(i.lineTotal)}</b>
                <div className="text-sm text-ink2">{vnd(i.sellingPrice)} mỗi cuốn</div>
              </div>
            </li>
          ))}
        </ul>

        <div className="space-y-6">
          <form onSubmit={(e) => { e.preventDefault(); setPreview(null); setApplied(coupon.trim().toUpperCase()); }}>
            <label htmlFor="coupon" className="font-bold">Mã giảm giá</label>
            <div className="flex gap-2 mt-2">
              <input id="coupon" value={coupon} onChange={(e) => setCoupon(e.target.value)} placeholder="Nhập mã" className="flex-1 min-w-0 min-h-11 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet uppercase" />
              <button className={btnLine}>Áp dụng</button>
            </div>
            {activePreview && (
              <p className={`mt-2 text-sm ${activePreview.isValid ? "text-ok" : "text-sale"}`}>
                {activePreview.isValid ? `Đã áp dụng ${activePreview.couponCode}.` : (activePreview.message ?? "Mã không hợp lệ.")}
              </p>
            )}
          </form>
          <Bill rows={rows} totalLabel="Tạm tính sau giảm" total={activePreview?.isValid ? activePreview.totalAfterDiscount : cart.subtotal}>
            <Link
              href={`/checkout${activePreview?.isValid ? `?coupon=${activePreview.couponCode}` : ""}`}
              aria-disabled={cart.hasInvalidItems}
              className={`${btn} w-full ${cart.hasInvalidItems ? "pointer-events-none opacity-50" : ""}`}
            >
              Thanh toán
            </Link>
            {cart.hasInvalidItems && <p className="text-sale text-sm">Hãy xóa các cuốn không hợp lệ trước khi thanh toán.</p>}
          </Bill>
        </div>
      </div>
    </div>
  );
}
