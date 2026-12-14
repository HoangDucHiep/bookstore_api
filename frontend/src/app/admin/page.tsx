"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { api } from "@/lib/client";
import { vnd } from "@/lib/format";
import { STATUS_LABEL, type OrderStatus } from "@/lib/types";
import { Loading } from "@/components/Loading";

type Overview = { totalRevenue: number; ordersByStatus: { status: OrderStatus; count: number }[]; totalCustomers: number; lowStockThreshold: number; lowStockBooks: { id: string; title: string; slug: string; stock: number }[] };
type Revenue = { totalRevenue: number; points: { period: string; revenue: number; orderCount: number }[] };
type Top = { id: string; title: string; slug: string; soldCount: number }[];

export default function AdminHome() {
  const [overview, setOverview] = useState<Overview | null>(null);
  const [revenue, setRevenue] = useState<Revenue | null>(null);
  const [top, setTop] = useState<Top>([]);

  useEffect(() => {
    api<Overview>("admin/stats/overview").then(setOverview);
    // Backend bắt buộc có from/to; mặc định xem 30 ngày gần nhất.
    const to = new Date();
    const from = new Date(to.getTime() - 29 * 86_400_000);
    const day = (d: Date) => d.toISOString().slice(0, 10);
    api<Revenue>(`admin/stats/revenue?from=${day(from)}&to=${day(to)}&groupBy=Day`).then(setRevenue).catch(() => setRevenue(null));
    api<Top>("admin/stats/top-books?limit=5").then(setTop).catch(() => setTop([]));
  }, []);

  if (!overview) return <Loading />;
  const orders = overview.ordersByStatus.reduce((n, s) => n + s.count, 0);
  const max = Math.max(1, ...(revenue?.points.map((p) => p.revenue) ?? [1]));

  return (
    <div className="space-y-10">
      <h1 className="text-4xl">Tổng quan</h1>
      <dl className="grid gap-6 sm:grid-cols-3">
        {[["Doanh thu", vnd(overview.totalRevenue)], ["Đơn hàng", String(orders)], ["Khách hàng", String(overview.totalCustomers)]].map(([k, v]) => (
          <div key={k} className="border-t-2 border-ink pt-2"><dt className="text-ink2">{k}</dt><dd className="text-3xl font-bold">{v}</dd></div>
        ))}
      </dl>

      {revenue && revenue.points.length > 0 && (
        <section>
          <h2 className="text-2xl mb-4">Doanh thu 30 ngày gần nhất</h2>
          <div className="flex items-end gap-1 h-40 border-b-2 border-ink" role="img" aria-label="Biểu đồ cột doanh thu theo ngày">
            {revenue.points.map((p) => (
              <div key={p.period} title={`${p.period}: ${vnd(p.revenue)}`} style={{ height: `${(p.revenue / max) * 100}%` }} className="flex-1 min-h-px bg-teal" />
            ))}
          </div>
        </section>
      )}

      <div className="grid gap-10 md:grid-cols-3">
        <section>
          <h2 className="text-2xl mb-3">Đơn theo trạng thái</h2>
          <ul>{overview.ordersByStatus.map((s) => <li key={s.status} className="flex justify-between py-1.5 border-b border-rule"><span>{STATUS_LABEL[s.status]}</span><b>{s.count}</b></li>)}</ul>
        </section>
        <section>
          <h2 className="text-2xl mb-3">Bán chạy</h2>
          <ul>{top.map((b) => <li key={b.id} className="flex justify-between gap-3 py-1.5 border-b border-rule"><Link href={`/books/${b.slug}`} className="hover:underline">{b.title}</Link><b>{b.soldCount}</b></li>)}</ul>
        </section>
        <section>
          <h2 className="text-2xl mb-3">Sắp hết hàng (dưới {overview.lowStockThreshold})</h2>
          {overview.lowStockBooks.length === 0 ? <p className="text-ink2">Không có.</p> : (
            <ul>{overview.lowStockBooks.map((b) => <li key={b.id} className="flex justify-between gap-3 py-1.5 border-b border-rule"><Link href={`/admin/books/${b.id}`} className="hover:underline">{b.title}</Link><b>{b.stock}</b></li>)}</ul>
          )}
        </section>
      </div>
    </div>
  );
}
