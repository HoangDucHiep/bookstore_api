"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/client";
import type { Address, Province, Ward } from "@/lib/types";
import { ApiForm, Field } from "./Form";

const selectClass = "w-full min-h-11 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet";

// Địa chỉ theo mô hình hai cấp (Tỉnh/Thành phố, Phường/Xã) sau sáp nhập; không có quận/huyện.
export function AddressForm({ initial, onSaved }: { initial?: Address; onSaved: (a: Address) => void }) {
  const [provinces, setProvinces] = useState<Province[]>([]);
  const [wards, setWards] = useState<Ward[]>([]);
  const [province, setProvince] = useState(initial?.provinceCode ?? "");

  useEffect(() => { api<Province[]>("provinces").then(setProvinces).catch(() => setProvinces([])); }, []);
  useEffect(() => {
    if (!province) return;
    let stale = false;
    api<Ward[]>(`provinces/${province}/wards`).then((w) => { if (!stale) setWards(w); }).catch(() => setWards([]));
    return () => { stale = true; };
  }, [province]);

  return (
    <ApiForm
      submitLabel="Lưu địa chỉ"
      onSubmit={async (v) => {
        const body = { receiverName: v.receiverName, phone: v.phone, provinceCode: province, wardCode: v.wardCode, addressLine: v.addressLine, isDefault: v.isDefault === "on" };
        const saved = initial
          ? await api<Address>(`me/addresses/${initial.id}`, { method: "PUT", json: body })
          : await api<Address>("me/addresses", { json: body });
        onSaved(saved);
      }}
    >
      <Field label="Người nhận" name="receiverName" />
      <Field label="Số điện thoại" name="phone" type="tel" autoComplete="tel" />
      <div>
        <label htmlFor="province" className="block font-bold mb-1">Tỉnh / Thành phố</label>
        <select id="province" required value={province} onChange={(e) => { setProvince(e.target.value); setWards([]); }} className={selectClass}>
          <option value="">Chọn tỉnh / thành phố</option>
          {provinces.map((p) => <option key={p.code} value={p.code}>{p.name}</option>)}
        </select>
      </div>
      <div>
        <label htmlFor="wardCode" className="block font-bold mb-1">Phường / Xã</label>
        <select id="wardCode" name="wardCode" required defaultValue={initial?.wardCode ?? ""} key={province} className={selectClass}>
          <option value="">Chọn phường / xã</option>
          {wards.map((w) => <option key={w.code} value={w.code}>{w.name}</option>)}
        </select>
      </div>
      <div>
        <label htmlFor="addressLine" className="block font-bold mb-1">Số nhà, tên đường</label>
        <input id="addressLine" name="addressLine" required defaultValue={initial?.addressLine} className="w-full min-h-11 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet" />
      </div>
      <label className="flex items-center gap-2"><input type="checkbox" name="isDefault" defaultChecked={initial?.isDefault} /> Đặt làm địa chỉ mặc định</label>
    </ApiForm>
  );
}
