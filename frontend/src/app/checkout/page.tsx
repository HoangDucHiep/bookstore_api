"use client";

import { Suspense, useEffect, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { api, ApiError } from "@/lib/client";
import { vnd } from "@/lib/format";
import type { Address, CartWithCoupon, Order, PaymentMethod } from "@/lib/types";
import { AddressForm } from "@/components/AddressForm";
import { Bill } from "@/components/Bill";
import { ErrorNote, Loading } from "@/components/Loading";
import { btn } from "@/components/buttons";

function Checkout() {
  const router = useRouter();
  const coupon = useSearchParams().get("coupon") ?? "";
  const [cart, setCart] = useState<CartWithCoupon | null>(null);
  const [addresses, setAddresses] = useState<Address[] | null>(null);
  const [addressId, setAddressId] = useState("");
  const [adding, setAdding] = useState(false);
  const [method, setMethod] = useState<PaymentMethod>("VNPay");
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    Promise.all([
      api<CartWithCoupon>(`cart${coupon ? `?couponCode=${encodeURIComponent(coupon)}` : ""}`),
      api<{ items: Address[] }>("me/addresses?pageSize=100"),
    ])
      .then(([c, a]) => {
        setCart(c);
        setAddresses(a.items);
        setAddressId((a.items.find((x) => x.isDefault) ?? a.items[0])?.id ?? "");
        setAdding(a.items.length === 0);
      })
      .catch((e) => {
        if (e instanceof ApiError && e.status === 401) router.push("/login?next=/checkout");
        else setError(e.message);
      });
  }, [coupon, router]);

  async function placeOrder() {
    setBusy(true);
    setError("");
    try {
      const order = await api<Order>("orders", { json: { addressId, paymentMethod: method, couponCode: coupon || null, note: note || null } });
      if (method === "VNPay") {
        const pay = await api<{ paymentUrl: string }>("payments/vnpay/create", { json: { orderId: order.id } });
        window.location.href = pay.paymentUrl;
        return;
      }
      router.push(`/orders/${order.id}`);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Không đặt được hàng");
      setBusy(false);
    }
  }

  if (!cart || !addresses) return <div className="mx-auto max-w-[1200px] px-6 py-10">{error ? <ErrorNote message={error} /> : <Loading />}</div>;

  const preview = cart.couponPreview;
  const discount = preview?.isValid ? preview.discount : 0;

  return (
    <div className="mx-auto max-w-[1200px] px-6 py-10">
      <h1 className="text-4xl mb-6">Thanh toán</h1>
      <div className="grid gap-10 lg:grid-cols-[1fr_380px]">
        <div className="space-y-10">
          <section>
            <h2 className="text-2xl mb-3">Địa chỉ giao hàng</h2>
            <ul className="space-y-2">
              {addresses.map((a) => (
                <li key={a.id}>
                  <label className="flex gap-3 border border-rule bg-sheet p-4 rounded-md cursor-pointer has-[:checked]:border-ink has-[:checked]:border-2">
                    <input type="radio" name="address" checked={addressId === a.id} onChange={() => { setAddressId(a.id); setAdding(false); }} />
                    <span><b>{a.receiverName}</b>, {a.phone}<br />{a.addressLine}, {a.wardName}, {a.provinceName}</span>
                  </label>
                </li>
              ))}
            </ul>
            {adding ? (
              <div className="mt-4 max-w-md">
                <AddressForm onSaved={(a) => { setAddresses([...addresses, a]); setAddressId(a.id); setAdding(false); }} />
              </div>
            ) : (
              <button onClick={() => setAdding(true)} className="mt-3 font-semibold text-teal underline underline-offset-4">Thêm địa chỉ mới</button>
            )}
          </section>

          <section>
            <h2 className="text-2xl mb-3">Hình thức thanh toán</h2>
            {([["VNPay", "Thanh toán online qua VNPay"], ["COD", "Trả tiền khi nhận hàng"]] as const).map(([value, label]) => (
              <label key={value} className="flex items-center gap-3 py-1.5">
                <input type="radio" name="method" checked={method === value} onChange={() => setMethod(value)} /> {label}
              </label>
            ))}
          </section>

          <section>
            <label htmlFor="note" className="text-2xl block mb-3">Ghi chú</label>
            <textarea id="note" value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} rows={3} className="w-full border-[1.5px] border-ink2 rounded-md p-3 bg-sheet" />
          </section>
        </div>

        <Bill
          rows={[
            { label: "Tạm tính", value: vnd(cart.subtotal) },
            ...(discount > 0 ? [{ label: `Mã ${preview!.couponCode}`, value: `-${vnd(discount)}`, tone: "sale" as const }] : []),
            { label: "Phí giao hàng", value: "Tính khi đặt hàng" },
          ]}
          totalLabel="Tạm tính sau giảm"
          total={preview?.isValid ? preview.totalAfterDiscount : cart.subtotal}
        >
          <button onClick={placeOrder} disabled={busy || !addressId} className={`${btn} w-full`}>{busy ? "Đang đặt hàng..." : "Đặt hàng"}</button>
          {error && <ErrorNote message={error} />}
          <p className="text-sm text-ink2">Giá và tồn kho được kiểm tra lại khi bạn đặt hàng. Tổng tiền cuối cùng hiện ở trang đơn hàng.</p>
        </Bill>
      </div>
    </div>
  );
}

export default function CheckoutPage() {
  return <Suspense><Checkout /></Suspense>;
}
