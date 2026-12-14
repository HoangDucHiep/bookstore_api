import Link from "next/link";
import { serverGet, type Paged } from "@/lib/api";
import type { BookListItem } from "@/lib/types";
import { SpineShelf } from "@/components/SpineShelf";
import { ShelfRow } from "@/components/ShelfRow";

async function load(path: string) {
  try {
    return (await serverGet<Paged<BookListItem>>(path)).items;
  } catch {
    return [];
  }
}

export default async function Home() {
  const [bestSellers, newest] = await Promise.all([
    load("/books/best-sellers?pageSize=12"),
    load("/books/newest?pageSize=8"),
  ]);

  return (
    <div className="mx-auto max-w-[1200px] px-6">
      <section className="mt-9">
        <div className="flex flex-wrap items-baseline justify-between gap-5 mb-6">
          <h1 className="text-5xl">Kệ sách tuần này</h1>
          <p className="max-w-[360px] text-ink2">Rê chuột vào gáy sách để rút ra xem bìa. Trên điện thoại, chạm vào gáy sách.</p>
        </div>
        {bestSellers.length > 0 ? <SpineShelf books={bestSellers} /> : <p className="text-ink2">Chưa tải được danh sách sách. Vui lòng thử lại sau.</p>}
        <div className="h-3.5 bg-teal border-b-4 border-ink/20" />
      </section>

      {newest.length > 0 && (
        <section className="mt-16">
          <div className="flex items-baseline justify-between mb-6">
            <h2 className="text-3xl">Sách mới về</h2>
            <Link href="/books?sortBy=newest" className="font-semibold text-teal underline underline-offset-4">Xem tất cả sách</Link>
          </div>
          <ShelfRow books={newest} />
        </section>
      )}
    </div>
  );
}
