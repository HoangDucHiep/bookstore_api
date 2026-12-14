import type { Metadata } from "next";
import Link from "next/link";
import { getCategories, serverGet, type Paged } from "@/lib/api";
import type { BookListItem } from "@/lib/types";
import { ShelfRow } from "@/components/ShelfRow";
import { btn } from "@/components/buttons";

export const metadata: Metadata = { title: "Tất cả sách" };

type SearchParams = Record<string, string | undefined>;

export default async function BooksPage({ searchParams }: { searchParams: Promise<SearchParams> }) {
  const sp = await searchParams;
  const categories = await getCategories();
  const roots = categories.filter((c) => !c.parentId);
  const current = categories.find((c) => c.slug === sp.category);

  // Chỉ chuyển các tham số backend hiểu được; categorySlug được đổi thành categoryId.
  const qs = new URLSearchParams({ page: sp.page ?? "1", pageSize: "20" });
  if (sp.search) qs.set("search", sp.search);
  if (current) qs.set("categoryId", current.id);
  if (sp.sortBy) qs.set("sortBy", sp.sortBy);
  if (sp.minPrice) qs.set("minPrice", sp.minPrice);
  if (sp.maxPrice) qs.set("maxPrice", sp.maxPrice);
  if (sp.minRating) qs.set("minRating", sp.minRating);
  if (sp.inStock) qs.set("inStock", "true");

  let result: Paged<BookListItem> | null = null;
  try {
    result = await serverGet<Paged<BookListItem>>(`/books?${qs}`, 30);
  } catch {
    result = null;
  }

  const link = (patch: SearchParams) => {
    const next = new URLSearchParams();
    for (const [k, v] of Object.entries({ ...sp, ...patch })) if (v) next.set(k, v);
    return `/books?${next}`;
  };

  return (
    <div className="mx-auto max-w-[1200px] px-6 py-8 grid gap-10 lg:grid-cols-[240px_1fr]">
      <aside className="space-y-6">
        <form action="/books" className="space-y-6">
          {sp.search && <input type="hidden" name="search" value={sp.search} />}
          {sp.category && <input type="hidden" name="category" value={sp.category} />}
          <fieldset>
            <legend className="font-bold mb-2">Danh mục</legend>
            <ul className="space-y-1.5">
              <li><Link href={link({ category: undefined, page: undefined })} className={!current ? "font-bold" : "text-ink2"}>Tất cả</Link></li>
              {roots.map((c) => (
                <li key={c.id}>
                  <Link href={link({ category: c.slug, page: undefined })} className={current?.id === c.id ? "font-bold" : "text-ink2 hover:text-ink"}>{c.name}</Link>
                </li>
              ))}
            </ul>
          </fieldset>
          <fieldset>
            <legend className="font-bold mb-2">Khoảng giá</legend>
            <div className="flex items-center gap-2">
              <input name="minPrice" defaultValue={sp.minPrice} inputMode="numeric" placeholder="0" aria-label="Giá thấp nhất" className="w-full min-h-10 border-[1.5px] border-ink2 rounded-md px-2 bg-sheet" />
              <span>đến</span>
              <input name="maxPrice" defaultValue={sp.maxPrice} inputMode="numeric" placeholder="500000" aria-label="Giá cao nhất" className="w-full min-h-10 border-[1.5px] border-ink2 rounded-md px-2 bg-sheet" />
            </div>
          </fieldset>
          <fieldset>
            <legend className="font-bold mb-2">Đánh giá</legend>
            {["4", "3"].map((r) => (
              <label key={r} className="flex items-center gap-2 py-0.5">
                <input type="radio" name="minRating" value={r} defaultChecked={sp.minRating === r} /> Từ {r} sao
              </label>
            ))}
          </fieldset>
          <label className="flex items-center gap-2">
            <input type="checkbox" name="inStock" value="true" defaultChecked={!!sp.inStock} /> Còn hàng
          </label>
          <button className={`${btn} w-full`}>Áp dụng bộ lọc</button>
        </form>
      </aside>

      <section>
        <div className="flex flex-wrap items-end justify-between gap-4 mb-6">
          <div>
            <h1 className="text-4xl">{current?.name ?? (sp.search ? `Kết quả cho "${sp.search}"` : "Tất cả sách")}</h1>
            {result && <p className="text-ink2">{result.items.length} trên {result.totalCount} cuốn</p>}
          </div>
          <form action="/books" className="flex items-center gap-2">
            {Object.entries(sp).filter(([k, v]) => v && k !== "sortBy" && k !== "page").map(([k, v]) => <input key={k} type="hidden" name={k} value={v} />)}
            <label htmlFor="sort">Sắp xếp</label>
            <select id="sort" name="sortBy" defaultValue={sp.sortBy ?? "newest"} className="min-h-10 border-[1.5px] border-ink2 rounded-md px-2 bg-sheet">
              <option value="newest">Mới nhất</option>
              <option value="bestselling">Bán chạy</option>
              <option value="rating">Đánh giá cao</option>
              <option value="price_asc">Giá tăng dần</option>
              <option value="price_desc">Giá giảm dần</option>
            </select>
            <button className="font-semibold text-teal underline underline-offset-4">Áp dụng</button>
          </form>
        </div>

        {!result && <p className="text-ink2">Không tải được danh sách sách. Vui lòng thử lại sau.</p>}
        {result && result.items.length === 0 && <p className="text-ink2">Không có cuốn nào khớp với bộ lọc.</p>}
        {result && result.items.length > 0 && <ShelfRow books={result.items} />}

        {result && result.totalPages > 1 && (
          <nav aria-label="Phân trang" className="flex items-center gap-6 mt-4">
            {result.page > 1 && <Link href={link({ page: String(result.page - 1) })} className="font-semibold text-teal underline underline-offset-4">Trang trước</Link>}
            <span>Trang {result.page} / {result.totalPages}</span>
            {result.page < result.totalPages && <Link href={link({ page: String(result.page + 1) })} className="font-semibold text-teal underline underline-offset-4">Trang sau</Link>}
          </nav>
        )}
      </section>
    </div>
  );
}
