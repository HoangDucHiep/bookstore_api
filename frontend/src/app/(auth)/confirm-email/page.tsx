"use client";

import Link from "next/link";
import { Suspense, useEffect, useState } from "react";
import { useSearchParams } from "next/navigation";
import { api } from "@/lib/client";

function Confirm() {
  const token = useSearchParams().get("token");
  const [state, setState] = useState<"working" | "ok" | "fail">(token ? "working" : "fail");
  const [message, setMessage] = useState(token ? "" : "Liên kết xác nhận không hợp lệ.");

  useEffect(() => {
    if (!token) return;
    api("auth/confirm-email", { json: { token } })
      .then(() => setState("ok"))
      .catch((e: Error) => { setState("fail"); setMessage(e.message); });
  }, [token]);

  return (
    <>
      <h1 className="text-4xl mb-4">Xác nhận email</h1>
      {state === "working" && <p>Đang xác nhận...</p>}
      {state === "ok" && <p>Email đã được xác nhận. <Link href="/login" className="text-teal underline underline-offset-4">Đăng nhập</Link></p>}
      {state === "fail" && <p role="alert" className="text-sale">{message}</p>}
    </>
  );
}

export default function ConfirmEmailPage() {
  return <Suspense><Confirm /></Suspense>;
}
