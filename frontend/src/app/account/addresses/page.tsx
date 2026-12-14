"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/client";
import type { Address } from "@/lib/types";
import { AddressForm } from "@/components/AddressForm";
import { Loading } from "@/components/Loading";

export default function AddressesPage() {
  const [items, setItems] = useState<Address[] | null>(null);
  const [editing, setEditing] = useState<Address | "new" | null>(null);
  const [version, setVersion] = useState(0);

  useEffect(() => { api<{ items: Address[] }>("me/addresses?pageSize=100").then((r) => setItems(r.items)); }, [version]);
  const refresh = () => { setEditing(null); setVersion((v) => v + 1); };

  async function remove(id: string) {
    if (!confirm("Xóa địa chỉ này?")) return;
    await api(`me/addresses/${id}`, { method: "DELETE" });
    refresh();
  }
  async function makeDefault(id: string) {
    await api(`me/addresses/${id}/default`, { method: "PUT" });
    refresh();
  }

  if (!items) return <Loading />;

  return (
    <div>
      <h1 className="text-4xl mb-6">Sổ địa chỉ</h1>
      {items.length === 0 && <p className="mb-4">Bạn chưa lưu địa chỉ nào.</p>}
      <ul className="border-t-2 border-ink">
        {items.map((a) => (
          <li key={a.id} className="py-4 border-b border-rule flex flex-wrap justify-between gap-3">
            <div>
              <b>{a.receiverName}</b>, {a.phone} {a.isDefault && <span className="ml-2 bg-sticker px-2 text-sm font-semibold">Mặc định</span>}
              <div className="text-ink2">{a.addressLine}, {a.wardName}, {a.provinceName}</div>
            </div>
            <div className="flex gap-4">
              {!a.isDefault && <button onClick={() => makeDefault(a.id)} className="underline underline-offset-4">Đặt mặc định</button>}
              <button onClick={() => setEditing(a)} className="underline underline-offset-4">Sửa</button>
              <button onClick={() => remove(a.id)} className="underline underline-offset-4">Xóa</button>
            </div>
          </li>
        ))}
      </ul>
      {editing ? (
        <div className="mt-8 max-w-md">
          <h2 className="text-2xl mb-4">{editing === "new" ? "Thêm địa chỉ" : "Sửa địa chỉ"}</h2>
          <AddressForm key={editing === "new" ? "new" : editing.id} initial={editing === "new" ? undefined : editing} onSaved={refresh} />
        </div>
      ) : (
        <button onClick={() => setEditing("new")} className="mt-6 font-semibold text-teal underline underline-offset-4">Thêm địa chỉ mới</button>
      )}
    </div>
  );
}
