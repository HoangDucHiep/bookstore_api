import Link from "next/link";
import type { Category } from "@/lib/api";
import { AccountNav } from "./AccountNav";
import { CartLink } from "./CartLink";

export function Header({ categories }: { categories: Category[] }) {
  // Chỉ hiện danh mục gốc trên thanh điều hướng; danh mục con nằm trong bộ lọc ở trang sách.
  const roots = categories.filter((c) => !c.parentId);
  return (
    <header className="bg-sheet border-b-2 border-ink">
      <div className="mx-auto max-w-[1200px] px-6 py-4 flex items-center gap-8">
        <Link href="/" className="text-2xl font-bold tracking-tight">BookStore</Link>
        <form action="/books" className="flex-1 max-w-xl">
          <label htmlFor="q" className="sr-only">Tìm sách</label>
          <input
            id="q"
            name="search"
            placeholder="Tìm theo tên sách, tác giả hoặc ISBN"
            className="w-full bg-transparent border-b-2 border-rule py-1.5 focus:border-ink outline-none"
          />
        </form>
        <nav className="flex gap-6 font-semibold" aria-label="Tài khoản">
          <Link href="/books">Tất cả sách</Link>
          <CartLink />
          <AccountNav />
        </nav>
      </div>
      {roots.length > 0 && (
        <nav className="border-t border-rule" aria-label="Danh mục">
          <ul className="mx-auto max-w-[1200px] px-6 py-2.5 flex gap-7 overflow-x-auto text-ink2">
            {roots.map((c) => (
              <li key={c.id} className="shrink-0">
                <Link href={`/books?category=${c.slug}`} className="hover:text-ink">{c.name}</Link>
              </li>
            ))}
          </ul>
        </nav>
      )}
    </header>
  );
}
