"use client";

import Link from "next/link";
import { useState } from "react";
import { api } from "@/lib/client";
import { ApiForm, Field } from "@/components/Form";

export default function RegisterPage() {
  const [sentTo, setSentTo] = useState<string | null>(null);

  if (sentTo) {
    return (
      <>
        <h1 className="text-4xl mb-4">Kiểm tra email của bạn</h1>
        <p>Chúng tôi đã gửi liên kết xác nhận tới <b>{sentTo}</b>. Bấm vào liên kết đó để kích hoạt tài khoản rồi đăng nhập.</p>
        <p className="mt-4"><Link href="/login" className="text-teal underline underline-offset-4">Đến trang đăng nhập</Link></p>
      </>
    );
  }

  return (
    <>
      <h1 className="text-4xl mb-6">Tạo tài khoản</h1>
      <ApiForm
        submitLabel="Tạo tài khoản"
        onSubmit={async (v) => {
          await api("auth/register", { json: { fullName: v.fullName, email: v.email, password: v.password } });
          setSentTo(v.email);
        }}
      >
        <Field label="Họ và tên" name="fullName" autoComplete="name" />
        <Field label="Email" name="email" type="email" autoComplete="email" hint="Chúng tôi gửi email xác nhận để bạn kích hoạt tài khoản." />
        <Field label="Mật khẩu" name="password" type="password" autoComplete="new-password" hint="Ít nhất 8 ký tự, gồm chữ hoa, chữ thường và chữ số." />
      </ApiForm>
      <p className="mt-5">Đã có tài khoản? <Link href="/login" className="text-teal underline underline-offset-4">Đăng nhập</Link></p>
    </>
  );
}
