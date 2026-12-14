import Link from "next/link";

export function Footer() {
  return (
    <footer className="bg-sheet border-t-2 border-ink mt-16">
      <div className="mx-auto max-w-[1200px] px-6 py-10 grid gap-8 md:grid-cols-4">
        <div className="md:col-span-1">
          <div className="text-2xl font-bold">BookStore</div>
          <p className="mt-2 text-ink2">Nhà sách trực tuyến. Đặt sách, trả tiền khi nhận hàng hoặc qua VNPay.</p>
        </div>
        <FooterCol title="Mua sách" links={[["Tất cả sách", "/books"], ["Giỏ hàng", "/cart"], ["Đơn hàng của tôi", "/orders"]]} />
        <FooterCol title="Tài khoản" links={[["Đăng nhập", "/login"], ["Tạo tài khoản", "/register"], ["Hồ sơ", "/account"]]} />
      </div>
      <p className="mx-auto max-w-[1200px] px-6 pb-8 text-sm text-ink2">Dự án portfolio. Ảnh bìa lấy từ Open Library.</p>
    </footer>
  );
}

function FooterCol({ title, links }: { title: string; links: [string, string][] }) {
  return (
    <div>
      <div className="font-bold mb-2">{title}</div>
      <ul className="space-y-1 text-ink2">
        {links.map(([label, href]) => (
          <li key={href}><Link href={href} className="hover:text-ink">{label}</Link></li>
        ))}
      </ul>
    </div>
  );
}
