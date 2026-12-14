"use client";

import Link from "next/link";
import { Suspense, useState } from "react";
import { useSearchParams } from "next/navigation";
import { api } from "@/lib/client";
import { ApiForm, Field } from "@/components/Form";

function Reset() {
  const token = useSearchParams().get("token");
  const [done, setDone] = useState(false);

  if (!token) return <p role="alert" className="text-sale">Liên kết đặt lại mật khẩu không hợp lệ.</p>;
  if (done) return <p>Mật khẩu đã được đổi. <Link href="/login" className="text-teal underline underline-offset-4">Đăng nhập</Link></p>;

  return (
    <ApiForm submitLabel="Đổi mật khẩu" onSubmit={async (v) => { await api("auth/reset-password", { json: { token, newPassword: v.newPassword } }); setDone(true); }}>
      <Field label="Mật khẩu mới" name="newPassword" type="password" autoComplete="new-password" hint="Ít nhất 8 ký tự, gồm chữ hoa, chữ thường và chữ số." />
    </ApiForm>
  );
}

export default function ResetPasswordPage() {
  return (
    <>
      <h1 className="text-4xl mb-6">Đặt lại mật khẩu</h1>
      <Suspense><Reset /></Suspense>
    </>
  );
}
