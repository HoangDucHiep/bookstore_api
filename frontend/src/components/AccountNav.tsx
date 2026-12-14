"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { api } from "@/lib/client";
import { useCart } from "./CartProvider";
import { useSession } from "./SessionProvider";

export function AccountNav() {
  const router = useRouter();
  const { me, clear } = useSession();
  const { reset } = useCart();

  async function logout() {
    await api("auth/logout", { method: "POST" });
    clear();
    reset();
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
