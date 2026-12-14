"use client";

import { useEffect, useState } from "react";
import { api } from "@/lib/client";
import { ApiForm, Field } from "@/components/Form";
import { Loading } from "@/components/Loading";

type Me = { email: string; fullName: string; phone: string | null };

export default function ProfilePage() {
  const [me, setMe] = useState<Me | null>(null);
  const [saved, setSaved] = useState("");

  useEffect(() => { api<Me>("me").then(setMe); }, []);
  if (!me) return <Loading />;

  return (
    <div className="max-w-md space-y-12">
      <section>
        <h1 className="text-4xl mb-2">Hồ sơ</h1>
        <p className="text-ink2 mb-6">{me.email}</p>
        <ApiForm submitLabel="Lưu thay đổi" onSubmit={async (v) => { await api("me", { method: "PUT", json: { fullName: v.fullName, phone: v.phone || null } }); setSaved("Đã lưu."); }}>
          <Field label="Họ và tên" name="fullName" autoComplete="name" />
          <Field label="Số điện thoại" name="phone" type="tel" required={false} />
        </ApiForm>
        {saved && <p role="status" className="mt-3 text-ok">{saved}</p>}
      </section>

      <section>
        <h2 className="text-2xl mb-4">Đổi mật khẩu</h2>
        <ApiForm submitLabel="Đổi mật khẩu" onSubmit={async (v) => { await api("auth/change-password", { json: { currentPassword: v.currentPassword, newPassword: v.newPassword } }); setSaved("Đã đổi mật khẩu."); }}>
          <Field label="Mật khẩu hiện tại" name="currentPassword" type="password" autoComplete="current-password" />
          <Field label="Mật khẩu mới" name="newPassword" type="password" autoComplete="new-password" hint="Ít nhất 8 ký tự, gồm chữ hoa, chữ thường và chữ số." />
        </ApiForm>
      </section>
    </div>
  );
}
