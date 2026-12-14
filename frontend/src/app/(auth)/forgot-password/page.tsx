"use client";

import { useState } from "react";
import { api } from "@/lib/client";
import { ApiForm, Field } from "@/components/Form";

export default function ForgotPasswordPage() {
  const [done, setDone] = useState(false);
  return (
    <>
      <h1 className="text-4xl mb-6">Quên mật khẩu</h1>
      {done ? (
        // Backend luôn trả cùng một thông điệp để không lộ email nào đã đăng ký; giao diện cũng vậy.
        <p>Nếu email tồn tại trong hệ thống, chúng tôi đã gửi hướng dẫn đặt lại mật khẩu.</p>
      ) : (
        <ApiForm submitLabel="Gửi hướng dẫn" onSubmit={async (v) => { await api("auth/forgot-password", { json: { email: v.email } }); setDone(true); }}>
          <Field label="Email" name="email" type="email" autoComplete="email" />
        </ApiForm>
      )}
    </>
  );
}
