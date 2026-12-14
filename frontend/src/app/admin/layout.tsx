"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { api } from "@/lib/client";
import { Loading } from "@/components/Loading";

const LINKS = [
  ["/admin", "Tổng quan"], ["/admin/books", "Sách"], ["/admin/categories", "Danh mục"], ["/admin/authors", "Tác giả"],
  ["/admin/publishers", "Nhà xuất bản"], ["/admin/coupons", "Mã giảm giá"], ["/admin/orders", "Đơn hàng"],
  ["/admin/users", "Người dùng"], ["/admin/emails", "Email gửi đi"],
];

// Chặn ở giao diện cho gọn; quyền thật do backend kiểm ([Authorize(Roles = "Admin")]).
export default function AdminLayout({ children }: { children: React.ReactNode }) {
  const router = useRouter();
  const [ok, setOk] = useState(false);

  useEffect(() => {
    api<{ role: string }>("me")
      .then((me) => (me.role === "Admin" ? setOk(true) : router.replace("/")))
      .catch(() => router.replace("/login?next=/admin"));
  }, [router]);

  if (!ok) return <div className="mx-auto max-w-[1200px] px-6 py-10"><Loading /></div>;

  return (
    <div className="mx-auto max-w-[1300px] px-6 py-8 grid gap-8 md:grid-cols-[190px_1fr]">
      <nav aria-label="Quản trị" className="space-y-2 font-semibold">
        {LINKS.map(([href, label]) => <Link key={href} href={href} className="block hover:underline">{label}</Link>)}
      </nav>
      <div className="min-w-0">{children}</div>
    </div>
  );
}
