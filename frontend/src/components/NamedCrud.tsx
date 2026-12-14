"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/client";
import { ApiForm } from "./Form";
import { AdminTable } from "./AdminTable";
import { Loading } from "./Loading";

type Row = Record<string, string | null | undefined> & { id: string };
type FieldDef = { name: string; label: string; required?: boolean; parent?: boolean };

// Màn quản trị CRUD đơn giản dùng chung cho danh mục, tác giả, nhà xuất bản.
export function NamedCrud({ title, path, fields, columns }: {
  title: string; path: string; fields: FieldDef[]; columns: { key: string; label: string }[];
}) {
  const [rows, setRows] = useState<Row[] | null>(null);
  const [editing, setEditing] = useState<Row | "new" | null>(null);
  const [version, setVersion] = useState(0);
  const [error, setError] = useState("");

  useEffect(() => { api<{ items: Row[] }>(`admin/${path}?pageSize=100`).then((r) => setRows(r.items)); }, [path, version]);

  async function remove(row: Row) {
    if (!confirm("Xóa mục này?")) return;
    try { await api(`admin/${path}/${row.id}`, { method: "DELETE" }); setError(""); setVersion((v) => v + 1); }
    catch (e) { setError(e instanceof Error ? e.message : "Không xóa được"); }
  }

  if (!rows) return <Loading />;
  const current = editing && editing !== "new" ? editing : undefined;

  return (
    <div>
      <div className="flex items-baseline justify-between mb-5">
        <h1 className="text-4xl">{title}</h1>
        <button onClick={() => setEditing("new")} className="font-semibold text-teal underline underline-offset-4">Thêm mới</button>
      </div>
      {error && <p role="alert" className="text-sale mb-3">{error}</p>}
      <AdminTable head={[...columns.map((c) => c.label), ""]}>
        {rows.map((r) => (
          <tr key={r.id}>
            {columns.map((c) => <td key={c.key}>{r[c.key] ?? ""}</td>)}
            <td className="text-right whitespace-nowrap">
              <button onClick={() => setEditing(r)} className="underline underline-offset-4 mr-4">Sửa</button>
              <button onClick={() => remove(r)} className="underline underline-offset-4">Xóa</button>
            </td>
          </tr>
        ))}
      </AdminTable>
      {editing && (
        <div className="mt-8 max-w-md border-t-2 border-ink pt-5">
          <h2 className="text-2xl mb-4">{current ? "Sửa" : "Thêm mới"}</h2>
          <ApiForm
            key={current?.id ?? "new"}
            submitLabel="Lưu"
            onSubmit={async (v) => {
              const body: Record<string, string | null> = {};
              for (const f of fields) body[f.name] = v[f.name] ? v[f.name] : null;
              if (current) await api(`admin/${path}/${current.id}`, { method: "PUT", json: body });
              else await api(`admin/${path}`, { json: body });
              setEditing(null);
              setVersion((x) => x + 1);
            }}
          >
            {fields.map((f) =>
              f.parent ? (
                <div key={f.name}>
                  <label htmlFor={f.name} className="block font-bold mb-1">{f.label}</label>
                  <select id={f.name} name={f.name} defaultValue={current?.[f.name] ?? ""} className="w-full min-h-11 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet">
                    <option value="">Không có</option>
                    {rows.filter((r) => r.id !== current?.id).map((r) => <option key={r.id} value={r.id}>{r.name}</option>)}
                  </select>
                </div>
              ) : (
                <div key={f.name}>
                  <label htmlFor={f.name} className="block font-bold mb-1">{f.label}</label>
                  <input id={f.name} name={f.name} required={f.required} defaultValue={current?.[f.name] ?? ""} className="w-full min-h-11 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet" />
                </div>
              ),
            )}
          </ApiForm>
        </div>
      )}
    </div>
  );
}
