"use client";

import { use, useEffect, useState } from "react";
import { api } from "@/lib/client";
import { vnd } from "@/lib/format";
import type { Order, OrderStatus } from "@/lib/types";
import { STATUS_LABEL } from "@/lib/types";
import { Bill } from "@/components/Bill";
import { OrderStatusBadge } from "@/components/OrderStatusBadge";
import { ErrorNote, Loading } from "@/components/Loading";
import { btn, btnLine } from "@/components/buttons";

type Detail = Order & { customer: { email: string; fullName: string }; paidAt: string | null; cancelReason: string | null };

// Luồng hợp lệ do backend quyết định; giao diện chỉ gợi ý bước kế tiếp thường gặp.
const NEXT: Partial<Record<OrderStatus, OrderStatus>> = { Processing: "Shipping", Shipping: "Completed" };

export default function AdminOrder({ params }: { params: Promise<{ id: string }> }) {
  const { id } = use(params);
  const [order, setOrder] = useState<Detail | null>(null);
  const [error, setError] = useState("");
  const [version, setVersion] = useState(0);

  useEffect(() => { api<Detail>(`admin/orders/${id}`).then(setOrder).catch((e) => setError(e.message)); }, [id, version]);

  async function move(status: OrderStatus) {
    const reason = status === "Cancelled" ? prompt("Lý do hủy đơn:") ?? "" : undefined;
    if (status === "Cancelled" && !reason) return;
    try { await api(`admin/orders/${id}/status`, { method: "PUT", json: { status, reason } }); setError(""); setVersion((v) => v + 1); }
    catch (e) { setError(e instanceof Error ? e.message : "Không đổi được trạng thái"); }
  }

  if (!order) return <div>{error ? <ErrorNote message={error} /> : <Loading />}</div>;
  const next = NEXT[order.status];
  const a = order.shippingAddress;

  return (
    <div>
      <h1 className="text-4xl">Đơn {order.orderNumber}</h1>
      <p className="text-ink2 mt-1">{order.customer.fullName}, {order.customer.email}</p>
      <div className="mt-2"><OrderStatusBadge status={order.status} /></div>
      {error && <div className="mt-3"><ErrorNote message={error} /></div>}
      <div className="grid gap-10 lg:grid-cols-[1fr_380px] mt-8">
        <div className="space-y-6">
          <ul className="border-t-2 border-ink">
            {order.items.map((i) => (
              <li key={i.bookId} className="flex justify-between py-3 border-b border-rule"><span>{i.title} x {i.quantity}</span><b>{vnd(i.lineTotal)}</b></li>
            ))}
          </ul>
          <p>{a.receiverName}, {a.phone}<br />{a.addressLine}, {a.ward}, {a.province}</p>
          {order.cancelReason && <p className="text-sale">Lý do hủy: {order.cancelReason}</p>}
        </div>
        <Bill
          rows={[
            { label: "Tạm tính", value: vnd(order.subtotal) },
            { label: "Giảm giá", value: `-${vnd(order.discountAmount)}` },
            { label: "Phí giao hàng", value: vnd(order.shippingFee) },
          ]}
          total={order.total}
        >
          {next && <button onClick={() => move(next)} className={`${btn} w-full`}>Chuyển sang: {STATUS_LABEL[next]}</button>}
          {(order.status === "Pending" || order.status === "Processing") && <button onClick={() => move("Cancelled")} className={`${btnLine} w-full`}>Hủy đơn</button>}
        </Bill>
      </div>
    </div>
  );
}
