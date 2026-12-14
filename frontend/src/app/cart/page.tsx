"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { api, ApiError } from "@/lib/client";
import { vnd } from "@/lib/format";
import type { CartWithCoupon } from "@/lib/types";
import { Bill } from "@/components/Bill";
import { ErrorNote, Loading } from "@/components/Loading";
import { btn, btnLine } from "@/components/buttons";

export default function CartPage() {
  const router = useRouter();
  const [cart, setCart] = useState<CartWithCoupon | null>(null);
  const [coupon, setCoupon] = useState("");
  const [applied, setApplied] = useState("");
  const [error, setError] = useState("");

  const [version, setVersion] = useState(0);
  const reload = () => setVersion((v) => v + 1);

  useEffect(() => {
    let stale = false;
    api<CartWithCoupon>(`cart${applied ? `?couponCode=${encodeURIComponent(applied)}` : ""}`)
      .then((c) => { if (!stale) { setCart(c); setError(""); } })
      .catch((e) => {
        if (stale) return;
        if (e instanceof ApiError && e.status === 401) router.push("/login?next=/cart");
        else setError(e.message ?? "Không tải được giỏ hàng");
      });
    return () => { stale = true; };
  }, [applied, version, router]);

  async function setQty(bookId: string, quantity: number) {
    try {
      await api(`cart/items/${bookId}`, { method: "PUT", json: { quantity } });
      reload();
    } catch (e) { setError(e instanceof Error ? e.message : "Không cập nhật được"); }
  }
  async function remove(bookId: string) {
    await api(`cart/items/${bookId}`, { method: "DELETE" });
    reload();
  }

  if (!cart) return <div className="mx-auto max-w-[1200px] px-6 py-10">{error ? <ErrorNote message={error} /> : <Loading />}</div>;

  if (cart.items.length === 0) {
    return (
      <div className="mx-auto max-w-[1200px] px-6 py-10">
        <h1 className="text-4xl mb-4">Giỏ hàng</h1>
        <p className="mb-5">Giỏ hàng đang trống.</p>
        <Link href="/books" className={btn}>Chọn sách</Link>
      </div>
    );
  }

  const preview = cart.couponPreview;
  const discount = preview?.isValid ? preview.discount : 0;
  const rows = [
    { label: "Tạm tính", value: vnd(cart.subtotal) },
    ...(discount > 0 ? [{ label: `Mã ${preview!.couponCode}`, value: `-${vnd(discount)}`, tone: "sale" as const }] : []),
    { label: "Phí giao hàng", value: "Tính ở bước thanh toán" },
  ];

  return (
    <div className="mx-auto max-w-[1200px] px-6 py-10">
      <h1 className="text-4xl mb-6">Giỏ hàng</h1>
      {error && <ErrorNote message={error} />}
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
                    <span className="w-10 text-center">{i.quantity}</span>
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
          <form onSubmit={(e) => { e.preventDefault(); setApplied(coupon.trim().toUpperCase()); }}>
            <label htmlFor="coupon" className="font-bold">Mã giảm giá</label>
            <div className="flex gap-2 mt-2">
              <input id="coupon" value={coupon} onChange={(e) => setCoupon(e.target.value)} placeholder="Nhập mã" className="flex-1 min-w-0 min-h-11 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet uppercase" />
              <button className={btnLine}>Áp dụng</button>
            </div>
            {preview && (
              <p className={`mt-2 text-sm ${preview.isValid ? "text-ok" : "text-sale"}`}>
                {preview.isValid ? `Đã áp dụng ${preview.couponCode}.` : (preview.message ?? "Mã không hợp lệ.")}
              </p>
            )}
          </form>
          <Bill rows={rows} totalLabel="Tạm tính sau giảm" total={preview?.isValid ? preview.totalAfterDiscount : cart.subtotal}>
            <Link
              href={`/checkout${preview?.isValid ? `?coupon=${preview.couponCode}` : ""}`}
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
