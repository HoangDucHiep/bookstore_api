"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/client";
import { dateVi } from "@/lib/format";
import { AdminTable, Pager } from "@/components/AdminTable";
import { Loading } from "@/components/Loading";

type User = { id: string; email: string; fullName: string; role: string; emailConfirmed: boolean; isActive: boolean; createdAt: string };
type Page = { items: User[]; page: number; totalPages: number };

export default function AdminUsers() {
  const [data, setData] = useState<Page | null>(null);
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState("");
  const [version, setVersion] = useState(0);
  const [error, setError] = useState("");

  useEffect(() => {
    api<Page>(`admin/users?page=${page}&pageSize=20${query ? `&search=${encodeURIComponent(query)}` : ""}`).then(setData);
  }, [page, query, version]);

  async function toggle(u: User) {
    try { await api(`admin/users/${u.id}/active`, { method: "PUT", json: { isActive: !u.isActive } }); setError(""); setVersion((v) => v + 1); }
    catch (e) { setError(e instanceof Error ? e.message : "Không đổi được trạng thái"); }
  }

  return (
    <div>
      <h1 className="text-4xl mb-5">Người dùng</h1>
      <form onSubmit={(e) => { e.preventDefault(); setPage(1); setQuery(search); }} className="mb-5 flex gap-3">
        <label htmlFor="s" className="sr-only">Tìm người dùng</label>
        <input id="s" value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Tìm theo tên hoặc email" className="min-h-10 w-72 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet" />
        <button className="font-semibold text-teal underline underline-offset-4">Tìm</button>
      </form>
      {error && <p role="alert" className="text-sale mb-3">{error}</p>}
      {!data ? <Loading /> : (
        <>
          <AdminTable head={["Họ tên", "Email", "Vai trò", "Ngày tạo", "Trạng thái", ""]}>
            {data.items.map((u) => (
              <tr key={u.id}>
                <td>{u.fullName}</td><td>{u.email}{!u.emailConfirmed && <span className="text-sm text-ink2"> (chưa xác nhận)</span>}</td>
                <td>{u.role}</td><td>{dateVi(u.createdAt)}</td><td>{u.isActive ? "Hoạt động" : "Đã khóa"}</td>
                <td className="text-right"><button onClick={() => toggle(u)} className="underline underline-offset-4">{u.isActive ? "Khóa" : "Mở khóa"}</button></td>
              </tr>
            ))}
          </AdminTable>
          <Pager page={data.page} totalPages={data.totalPages} onPage={setPage} />
        </>
      )}
    </div>
  );
}
