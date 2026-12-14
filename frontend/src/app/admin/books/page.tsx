"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { api } from "@/lib/client";
import { vnd } from "@/lib/format";
import type { BookListItem } from "@/lib/types";
import { AdminTable, Pager } from "@/components/AdminTable";
import { Loading } from "@/components/Loading";
import { btnSm } from "@/components/buttons";

type Page = { items: BookListItem[]; page: number; totalPages: number; totalCount: number };

export default function AdminBooks() {
  const [data, setData] = useState<Page | null>(null);
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState("");
  const [version, setVersion] = useState(0);

  useEffect(() => {
    api<Page>(`admin/books?page=${page}&pageSize=20${query ? `&search=${encodeURIComponent(query)}` : ""}`).then(setData);
  }, [page, query, version]);

  async function remove(id: string) {
    if (!confirm("Xóa sách này? Sách đã bán vẫn giữ trong lịch sử đơn hàng.")) return;
    await api(`admin/books/${id}`, { method: "DELETE" });
    setVersion((v) => v + 1);
  }

  return (
    <div>
      <div className="flex flex-wrap items-baseline justify-between gap-4 mb-5">
        <h1 className="text-4xl">Sách {data && <span className="text-xl text-ink2">({data.totalCount})</span>}</h1>
        <Link href="/admin/books/new" className={btnSm}>Thêm sách</Link>
      </div>
      <form onSubmit={(e) => { e.preventDefault(); setPage(1); setQuery(search); }} className="mb-5 flex gap-3">
        <label htmlFor="s" className="sr-only">Tìm sách</label>
        <input id="s" value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Tìm theo tên hoặc ISBN" className="min-h-10 w-72 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet" />
        <button className="font-semibold text-teal underline underline-offset-4">Tìm</button>
      </form>
      {!data ? <Loading /> : (
        <>
          <AdminTable head={["Tên", "Giá bán", "Tồn kho", "Danh mục", ""]}>
            {data.items.map((b) => (
              <tr key={b.id}>
                <td><Link href={`/admin/books/${b.id}`} className="font-semibold hover:underline">{b.title}</Link></td>
                <td>{vnd(b.sellingPrice)}</td>
                <td className={b.stock < 10 ? "text-sale font-semibold" : ""}>{b.stock}</td>
                <td>{b.categoryName}</td>
                <td className="text-right whitespace-nowrap">
                  <Link href={`/admin/books/${b.id}`} className="underline underline-offset-4 mr-4">Sửa</Link>
                  <button onClick={() => remove(b.id)} className="underline underline-offset-4">Xóa</button>
                </td>
              </tr>
            ))}
          </AdminTable>
          <Pager page={data.page} totalPages={data.totalPages} onPage={setPage} />
        </>
      )}
    </div>
  );
}
