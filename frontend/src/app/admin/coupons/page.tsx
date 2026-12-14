"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/client";
import { dateVi, vnd } from "@/lib/format";
import { ApiForm, Field } from "@/components/Form";
import { AdminTable } from "@/components/AdminTable";
import { Loading } from "@/components/Loading";

type Coupon = {
  id: string; code: string; type: "Percent" | "FixedAmount"; value: number; minOrderAmount: number; maxDiscountAmount: number | null;
  usageLimit: number | null; usedCount: number; perUserLimit: number; startsAt: string; expiresAt: string; isActive: boolean;
};

const toLocal = (iso: string) => iso.slice(0, 16); // định dạng của input datetime-local

export default function AdminCoupons() {
  const [rows, setRows] = useState<Coupon[] | null>(null);
  const [editing, setEditing] = useState<Coupon | "new" | null>(null);
  const [version, setVersion] = useState(0);
  const [error, setError] = useState("");

  useEffect(() => { api<{ items: Coupon[] }>("admin/coupons?pageSize=100").then((r) => setRows(r.items)); }, [version]);

  async function remove(c: Coupon) {
    if (!confirm(`Xóa mã ${c.code}?`)) return;
    try { await api(`admin/coupons/${c.id}`, { method: "DELETE" }); setVersion((v) => v + 1); }
    catch (e) { setError(e instanceof Error ? e.message : "Không xóa được"); }
  }

  if (!rows) return <Loading />;
  const cur = editing && editing !== "new" ? editing : undefined;

  return (
    <div>
      <div className="flex items-baseline justify-between mb-5">
        <h1 className="text-4xl">Mã giảm giá</h1>
        <button onClick={() => setEditing("new")} className="font-semibold text-teal underline underline-offset-4">Thêm mã</button>
      </div>
      {error && <p role="alert" className="text-sale mb-3">{error}</p>}
      <AdminTable head={["Mã", "Giảm", "Đơn tối thiểu", "Đã dùng", "Hạn", "Trạng thái", ""]}>
        {rows.map((c) => (
          <tr key={c.id}>
            <td className="font-bold">{c.code}</td>
            <td>{c.type === "Percent" ? `${c.value}%${c.maxDiscountAmount ? `, tối đa ${vnd(c.maxDiscountAmount)}` : ""}` : vnd(c.value)}</td>
            <td>{vnd(c.minOrderAmount)}</td>
            <td>{c.usedCount}{c.usageLimit ? ` / ${c.usageLimit}` : ""}</td>
            <td>{dateVi(c.expiresAt)}</td>
            <td>{c.isActive ? "Đang bật" : "Đã tắt"}</td>
            <td className="text-right whitespace-nowrap">
              <button onClick={() => setEditing(c)} className="underline underline-offset-4 mr-4">Sửa</button>
              <button onClick={() => remove(c)} className="underline underline-offset-4">Xóa</button>
            </td>
          </tr>
        ))}
      </AdminTable>

      {editing && (
        <div className="mt-8 max-w-md border-t-2 border-ink pt-5">
          <h2 className="text-2xl mb-4">{cur ? `Sửa ${cur.code}` : "Thêm mã"}</h2>
          <ApiForm
            key={cur?.id ?? "new"}
            submitLabel="Lưu"
            onSubmit={async (v) => {
              const body = {
                code: v.code, type: v.type, value: Number(v.value), minOrderAmount: Number(v.minOrderAmount || 0),
                maxDiscountAmount: v.maxDiscountAmount ? Number(v.maxDiscountAmount) : null,
                usageLimit: v.usageLimit ? Number(v.usageLimit) : null, perUserLimit: Number(v.perUserLimit || 1),
                startsAt: new Date(v.startsAt).toISOString(), expiresAt: new Date(v.expiresAt).toISOString(), isActive: v.isActive === "on",
              };
              if (cur) await api(`admin/coupons/${cur.id}`, { method: "PUT", json: body });
              else await api("admin/coupons", { json: body });
              setEditing(null);
              setVersion((x) => x + 1);
            }}
          >
            <Field label="Mã" name="code" defaultValue={cur?.code} />
            <div>
              <label htmlFor="type" className="block font-bold mb-1">Loại</label>
              <select id="type" name="type" defaultValue={cur?.type ?? "Percent"} className="w-full min-h-11 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet">
                <option value="Percent">Phần trăm</option>
                <option value="FixedAmount">Số tiền cố định</option>
              </select>
            </div>
            <Field label="Giá trị (% hoặc đồng)" name="value" type="number" defaultValue={cur?.value} />
            <Field label="Đơn tối thiểu" name="minOrderAmount" type="number" required={false} defaultValue={cur?.minOrderAmount ?? 0} />
            <Field label="Giảm tối đa (loại phần trăm)" name="maxDiscountAmount" type="number" required={false} defaultValue={cur?.maxDiscountAmount} />
            <Field label="Giới hạn lượt dùng (để trống là không giới hạn)" name="usageLimit" type="number" required={false} defaultValue={cur?.usageLimit} />
            <Field label="Số lượt mỗi người" name="perUserLimit" type="number" defaultValue={cur?.perUserLimit ?? 1} />
            <Field label="Bắt đầu" name="startsAt" type="datetime-local" defaultValue={cur ? toLocal(cur.startsAt) : undefined} />
            <Field label="Hết hạn" name="expiresAt" type="datetime-local" defaultValue={cur ? toLocal(cur.expiresAt) : undefined} />
            <label className="flex items-center gap-2"><input type="checkbox" name="isActive" defaultChecked={cur?.isActive ?? true} /> Đang bật</label>
          </ApiForm>
        </div>
      )}
    </div>
  );
}
