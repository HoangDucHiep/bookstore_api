"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { api } from "@/lib/client";

type Me = { fullName: string; role: string };

// Hỏi backend ai đang đăng nhập (qua cookie httpOnly) để hiển thị đúng menu; lỗi 401 nghĩa là khách.
export function AccountNav() {
  const router = useRouter();
  const [me, setMe] = useState<Me | null | undefined>(undefined);

  useEffect(() => {
    api<Me>("me").then(setMe).catch(() => setMe(null));
  }, []);

  async function logout() {
    await api("auth/logout", { method: "POST" });
    setMe(null);
    router.push("/");
    router.refresh();
  }

  if (me === undefined) return <span className="w-24" aria-hidden />;
  if (!me) return <Link href="/login">Đăng nhập</Link>;
  return (
    <>
      {me.role === "Admin" && <Link href="/admin">Quản trị</Link>}
      <Link href="/account">{me.fullName}</Link>
      <button onClick={logout} className="font-semibold">Đăng xuất</button>
    </>
  );
}
