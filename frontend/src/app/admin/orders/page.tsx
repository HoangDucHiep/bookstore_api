"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { api } from "@/lib/client";
import { dateVi, vnd } from "@/lib/format";
import type { OrderStatus, PaymentMethod, PaymentStatus } from "@/lib/types";
import { STATUS_LABEL } from "@/lib/types";
import { AdminTable, Pager } from "@/components/AdminTable";
import { OrderStatusBadge } from "@/components/OrderStatusBadge";
import { Loading } from "@/components/Loading";

type Row = { id: string; orderNumber: string; status: OrderStatus; paymentMethod: PaymentMethod; paymentStatus: PaymentStatus; total: number; customerEmail: string; customerFullName: string; createdAt: string };
type Page = { items: Row[]; page: number; totalPages: number };

export default function AdminOrders() {
  const [data, setData] = useState<Page | null>(null);
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState("");

  useEffect(() => {
    api<Page>(`admin/orders?page=${page}&pageSize=20${status ? `&status=${status}` : ""}`).then(setData);
  }, [page, status]);

  return (
    <div>
      <div className="flex flex-wrap items-baseline justify-between gap-4 mb-5">
        <h1 className="text-4xl">Đơn hàng</h1>
        <label>Trạng thái{" "}
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }} className="ml-2 min-h-10 border-[1.5px] border-ink2 rounded-md px-2 bg-sheet">
            <option value="">Tất cả</option>
            {(Object.keys(STATUS_LABEL) as OrderStatus[]).map((s) => <option key={s} value={s}>{STATUS_LABEL[s]}</option>)}
          </select>
        </label>
      </div>
      {!data ? <Loading /> : (
        <>
          <AdminTable head={["Mã đơn", "Khách hàng", "Ngày", "Tổng", "Thanh toán", "Trạng thái"]}>
            {data.items.map((o) => (
              <tr key={o.id}>
                <td><Link href={`/admin/orders/${o.id}`} className="font-semibold hover:underline">{o.orderNumber}</Link></td>
                <td>{o.customerFullName}<div className="text-sm text-ink2">{o.customerEmail}</div></td>
                <td>{dateVi(o.createdAt)}</td>
                <td>{vnd(o.total)}</td>
                <td>{o.paymentMethod}, {o.paymentStatus === "Paid" ? "đã trả" : o.paymentStatus === "Refunded" ? "đã hoàn" : "chưa trả"}</td>
                <td><OrderStatusBadge status={o.status} /></td>
              </tr>
            ))}
          </AdminTable>
          <Pager page={data.page} totalPages={data.totalPages} onPage={setPage} />
        </>
      )}
    </div>
  );
}
