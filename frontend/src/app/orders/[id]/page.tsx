"use client";

import Link from "next/link";
import { use, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { api, ApiError } from "@/lib/client";
import { dateVi, vnd } from "@/lib/format";
import type { Order, OrderStatus } from "@/lib/types";
import { Bill } from "@/components/Bill";
import { OrderStatusBadge } from "@/components/OrderStatusBadge";
import { ErrorNote, Loading } from "@/components/Loading";
import { btn, btnLine } from "@/components/buttons";

const STEPS: OrderStatus[] = ["Pending", "Processing", "Shipping", "Completed"];

export default function OrderPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = use(params);
  const router = useRouter();
  const [order, setOrder] = useState<Order | null>(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [version, setVersion] = useState(0);

  useEffect(() => {
    api<Order>(`orders/${id}`)
      .then(setOrder)
      .catch((e) => (e instanceof ApiError && e.status === 401 ? router.push(`/login?next=/orders/${id}`) : setError(e.message)));
  }, [id, router, version]);

  async function cancel() {
    if (!confirm("Hủy đơn hàng này?")) return;
    setBusy(true);
    try {
      await api(`orders/${id}/cancel`, { json: { reason: "Khách hủy đơn" } });
      setVersion((v) => v + 1);
    } catch (e) { setError(e instanceof Error ? e.message : "Không hủy được đơn"); }
    setBusy(false);
  }

  async function payAgain() {
    setBusy(true);
    try {
      const pay = await api<{ paymentUrl: string }>("payments/vnpay/create", { json: { orderId: id } });
      window.location.href = pay.paymentUrl;
    } catch (e) { setError(e instanceof Error ? e.message : "Không tạo được thanh toán"); setBusy(false); }
  }

  if (!order) return <div className="mx-auto max-w-[1200px] px-6 py-10">{error ? <ErrorNote message={error} /> : <Loading />}</div>;

  const reached = STEPS.indexOf(order.status);
  const canceled = order.status === "Cancelled" || order.status === "Expired";
  const canPay = order.paymentMethod === "VNPay" && order.status === "Pending" && order.paymentStatus === "Unpaid";
  const canCancel = order.status === "Pending" || order.status === "Processing";
  const a = order.shippingAddress;

  return (
    <div className="mx-auto max-w-[1200px] px-6 py-10">
      <h1 className="text-4xl">Đơn {order.orderNumber}</h1>
      <p className="text-ink2 mt-1">Đặt ngày {dateVi(order.createdAt)}</p>
      <div className="mt-3"><OrderStatusBadge status={order.status} /></div>

      {!canceled && (
        <ol className="grid grid-cols-4 gap-1 mt-5 max-w-xl" aria-label="Tiến trình đơn hàng">
          {STEPS.map((s, i) => (
            <li key={s} className="text-sm">
              <div className={`h-1.5 ${i <= reached ? "bg-teal" : "bg-rule"}`} />
              <span className={i <= reached ? "font-semibold" : "text-ink2"}>{["Chờ thanh toán", "Xử lý", "Đang giao", "Hoàn tất"][i]}</span>
            </li>
          ))}
        </ol>
      )}
      {order.status === "Pending" && order.expiresAt && <p className="mt-3 text-sale">Đơn sẽ tự hủy lúc {new Date(order.expiresAt).toLocaleString("vi-VN")} nếu chưa thanh toán.</p>}
      {error && <div className="mt-3"><ErrorNote message={error} /></div>}

      <div className="grid gap-10 lg:grid-cols-[1fr_380px] mt-8">
        <div className="space-y-8">
          <ul className="border-t-2 border-ink">
            {order.items.map((i) => (
              <li key={i.bookId} className="flex justify-between gap-4 py-4 border-b border-rule">
                <div>
                  <Link href={`/books/${i.bookId}`} className="font-bold hover:underline">{i.title}</Link>
                  <div className="text-ink2 text-sm">{vnd(i.unitPrice)} x {i.quantity}</div>
                </div>
                <b>{vnd(i.lineTotal)}</b>
              </li>
            ))}
          </ul>
          <section>
            <h2 className="text-xl mb-1">Giao tới</h2>
            <p>{a.receiverName}, {a.phone}<br />{a.addressLine}, {a.ward}, {a.province}</p>
            {order.note && <p className="mt-2 text-ink2">Ghi chú: {order.note}</p>}
          </section>
        </div>

        <Bill
          rows={[
            { label: "Tạm tính", value: vnd(order.subtotal) },
            ...(order.discountAmount > 0 ? [{ label: `Mã ${order.couponCode ?? ""}`, value: `-${vnd(order.discountAmount)}`, tone: "sale" as const }] : []),
            { label: "Phí giao hàng", value: order.shippingFee === 0 ? "Miễn phí" : vnd(order.shippingFee) },
            { label: "Thanh toán", value: `${order.paymentMethod === "COD" ? "Khi nhận hàng" : "VNPay"}, ${order.paymentStatus === "Paid" ? "đã trả" : order.paymentStatus === "Refunded" ? "đã hoàn" : "chưa trả"}` },
          ]}
          total={order.total}
        >
          {canPay && <button onClick={payAgain} disabled={busy} className={`${btn} w-full`}>Thanh toán lại</button>}
          {canCancel && <button onClick={cancel} disabled={busy} className={`${btnLine} w-full`}>Hủy đơn</button>}
          {order.status === "Completed" && order.items[0] && <Link href={`/books/${order.items[0].bookId}#danh-gia`} className={`${btnLine} w-full`}>Viết đánh giá</Link>}
        </Bill>
      </div>
    </div>
  );
}
