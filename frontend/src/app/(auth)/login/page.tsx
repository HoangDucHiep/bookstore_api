"use client";

import Link from "next/link";
import { Suspense } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { api } from "@/lib/client";
import { ApiForm, Field } from "@/components/Form";
import { useCart } from "@/components/CartProvider";
import { useSession } from "@/components/SessionProvider";

function LoginForm() {
  const router = useRouter();
  const next = useSearchParams().get("next") ?? "/";
  const session = useSession();
  const { refresh: refreshCart } = useCart();
  return (
    <>
      <h1 className="text-4xl mb-6">Đăng nhập</h1>
      <ApiForm
        submitLabel="Đăng nhập"
        onSubmit={async (v) => {
          await api("auth/login", { json: { email: v.email, password: v.password } });
          // Cập nhật tên và số giỏ hàng trên header ngay, không cần tải lại trang.
          await Promise.all([session.reload(), refreshCart()]);
          // Chỉ cho phép đường dẫn nội bộ để tránh bị dẫn sang trang lạ.
          router.push(next.startsWith("/") && !next.startsWith("//") ? next : "/");
          router.refresh();
        }}
      >
        <Field label="Email" name="email" type="email" autoComplete="email" />
        <Field label="Mật khẩu" name="password" type="password" autoComplete="current-password" />
      </ApiForm>
      <p className="mt-5"><Link href="/forgot-password" className="text-teal underline underline-offset-4">Quên mật khẩu?</Link></p>
      <p className="mt-2">Chưa có tài khoản? <Link href="/register" className="text-teal underline underline-offset-4">Tạo tài khoản</Link></p>
    </>
  );
}

export default function LoginPage() {
  // useSearchParams cần Suspense khi trang được dựng sẵn.
  return <Suspense><LoginForm /></Suspense>;
}
