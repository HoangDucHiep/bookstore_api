"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/client";
import { AdminTable, Pager } from "@/components/AdminTable";
import { Loading } from "@/components/Loading";

type Item = { id: string; toEmail: string; subject: string; status: "Pending" | "Sent" | "Failed"; retryCount: number; lastError: string | null; scheduledAt: string; sentAt: string | null };
type Page = { items: Item[]; page: number; totalPages: number };

export default function AdminEmails() {
  const [data, setData] = useState<Page | null>(null);
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState("");

  useEffect(() => { api<Page>(`admin/email-outbox?page=${page}&pageSize=20${status ? `&status=${status}` : ""}`).then(setData); }, [page, status]);

  return (
    <div>
      <div className="flex flex-wrap items-baseline justify-between gap-4 mb-5">
        <h1 className="text-4xl">Email gửi đi</h1>
        <label>Trạng thái{" "}
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }} className="ml-2 min-h-10 border-[1.5px] border-ink2 rounded-md px-2 bg-sheet">
            <option value="">Tất cả</option><option value="Pending">Đang chờ</option><option value="Sent">Đã gửi</option><option value="Failed">Lỗi</option>
          </select>
        </label>
      </div>
      {!data ? <Loading /> : (
        <>
          <AdminTable head={["Người nhận", "Tiêu đề", "Trạng thái", "Số lần thử", "Lỗi cuối"]}>
            {data.items.map((e) => (
              <tr key={e.id}><td>{e.toEmail}</td><td>{e.subject}</td><td>{e.status}</td><td>{e.retryCount}</td><td className="text-sale">{e.lastError}</td></tr>
            ))}
          </AdminTable>
          <Pager page={data.page} totalPages={data.totalPages} onPage={setPage} />
        </>
      )}
    </div>
  );
}
