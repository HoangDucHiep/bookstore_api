"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { api, ApiError } from "@/lib/client";
import { dateVi, vnd } from "@/lib/format";
import type { OrderListItem } from "@/lib/types";
import { OrderStatusBadge } from "@/components/OrderStatusBadge";
import { ErrorNote, Loading } from "@/components/Loading";
import { btn } from "@/components/buttons";

type Page = { items: OrderListItem[]; page: number; totalPages: number };

export default function OrdersPage() {
  const router = useRouter();
  const [page, setPage] = useState(1);
  const [data, setData] = useState<Page | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    api<Page>(`orders?page=${page}&pageSize=10`)
      .then(setData)
      .catch((e) => (e instanceof ApiError && e.status === 401 ? router.push("/login?next=/orders") : setError(e.message)));
  }, [page, router]);

  return (
    <div className="mx-auto max-w-[900px] px-6 py-10">
      <h1 className="text-4xl mb-6">Đơn hàng của tôi</h1>
      {error && <ErrorNote message={error} />}
      {!data && !error && <Loading />}
      {data && data.items.length === 0 && (
        <div><p className="mb-4">Bạn chưa có đơn hàng nào.</p><Link href="/books" className={btn}>Chọn sách</Link></div>
      )}
      {data && data.items.length > 0 && (
        <ul className="border-t-2 border-ink">
          {data.items.map((o) => (
            <li key={o.id} className="grid grid-cols-[1fr_auto] gap-4 py-5 border-b border-rule items-center">
              <div>
                <Link href={`/orders/${o.id}`} className="font-bold hover:underline">{o.orderNumber}</Link>
                <div className="text-ink2">Đặt ngày {dateVi(o.createdAt)}, {o.itemCount} cuốn, {vnd(o.total)}</div>
                <div className="mt-1"><OrderStatusBadge status={o.status} /></div>
              </div>
              <Link href={`/orders/${o.id}`} className="font-semibold text-teal underline underline-offset-4">Xem chi tiết</Link>
            </li>
          ))}
        </ul>
      )}
      {data && data.totalPages > 1 && (
        <div className="flex items-center gap-6 mt-6">
          <button disabled={page <= 1} onClick={() => setPage(page - 1)} className="font-semibold text-teal underline disabled:opacity-40">Trang trước</button>
          <span>Trang {page} / {data.totalPages}</span>
          <button disabled={page >= data.totalPages} onClick={() => setPage(page + 1)} className="font-semibold text-teal underline disabled:opacity-40">Trang sau</button>
        </div>
      )}
    </div>
  );
}
