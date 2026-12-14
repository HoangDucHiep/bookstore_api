import Link from "next/link";

export default function AccountLayout({ children }: { children: React.ReactNode }) {
  return (
    <div className="mx-auto max-w-[1000px] px-6 py-10 grid gap-10 md:grid-cols-[200px_1fr]">
      <nav aria-label="Tài khoản" className="space-y-2 font-semibold">
        <Link href="/account" className="block hover:underline">Hồ sơ</Link>
        <Link href="/account/addresses" className="block hover:underline">Sổ địa chỉ</Link>
        <Link href="/account/wishlist" className="block hover:underline">Yêu thích</Link>
        <Link href="/orders" className="block hover:underline">Đơn hàng</Link>
      </nav>
      <div>{children}</div>
    </div>
  );
}
