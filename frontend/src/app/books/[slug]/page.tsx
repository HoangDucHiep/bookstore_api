import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { ApiError, serverGet, type Paged } from "@/lib/api";
import { authorNames, discountPercent, type BookDetail, type BookListItem, type Review } from "@/lib/types";
import { dateVi, vnd } from "@/lib/format";
import { BookCover } from "@/components/BookCover";
import { Price } from "@/components/Price";
import { Sticker } from "@/components/Sticker";
import { ShelfRow } from "@/components/ShelfRow";
import { BuyBox } from "@/components/BuyBox";
import { ReviewForm } from "@/components/ReviewForm";

type Props = { params: Promise<{ slug: string }> };

async function loadBook(slug: string) {
  try {
    return await serverGet<BookDetail>(`/books/${encodeURIComponent(slug)}`, 30);
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return null;
    throw e;
  }
}

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const book = await loadBook((await params).slug).catch(() => null);
  return { title: book?.title ?? "Không tìm thấy sách" };
}

export default async function BookPage({ params }: Props) {
  const book = await loadBook((await params).slug);
  if (!book) notFound();

  const [reviews, related] = await Promise.all([
    serverGet<{ reviews: Paged<Review> }>(`/books/${book.id}/reviews?pageSize=10`, 30).then((r) => r.reviews).catch(() => null),
    serverGet<BookListItem[]>(`/books/${book.id}/related?limit=5`, 60).catch(() => []),
  ]);

  const primary = book.images.find((i) => i.isPrimary) ?? book.images[0];
  const percent = discountPercent(book.price, book.sellingPrice);
  const rows: [string, string | null][] = [
    ["Nhà xuất bản", book.publisher.name],
    ["Năm xuất bản", book.publishedYear?.toString() ?? null],
    ["Số trang", book.pages?.toString() ?? null],
    ["ISBN", book.isbn],
    ["Danh mục", book.category.name],
  ];

  return (
    <div className="mx-auto max-w-[1200px] px-6 py-8">
      <nav aria-label="Đường dẫn" className="text-ink2 mb-6">
        <Link href="/" className="hover:text-ink">Trang chủ</Link> / <Link href={`/books?category=${book.category.slug}`} className="hover:text-ink">{book.category.name}</Link> / {book.title}
      </nav>

      <div className="grid gap-10 lg:grid-cols-[380px_1fr_330px]">
        <div className="relative bg-sheet p-10 border-b-[10px] border-teal self-start">
          <BookCover src={primary?.url ?? null} title={book.title} className="mx-auto max-h-[380px] w-auto" />
          <Sticker percent={percent} className="absolute right-3 top-3" />
        </div>

        <div>
          <h1 className="text-4xl">{book.title}</h1>
          <p className="text-xl text-ink2 mt-2">{authorNames(book.authors)}</p>
          {book.reviewCount > 0 && (
            <p className="mt-3"><b>{book.averageRating.toFixed(1)} trên 5 sao</b> từ {book.reviewCount} đánh giá</p>
          )}
          {book.description && <p className="mt-5 text-lg leading-relaxed whitespace-pre-line">{book.description}</p>}
          <dl className="mt-6 border-t-2 border-ink">
            {rows.filter(([, v]) => v).map(([k, v]) => (
              <div key={k} className="grid grid-cols-[160px_1fr] py-2.5 border-b border-rule">
                <dt className="text-ink2">{k}</dt>
                <dd>{v}</dd>
              </div>
            ))}
          </dl>
        </div>

        <aside className="lg:border-l-2 lg:border-ink lg:pl-6 self-start">
          <Price price={book.price} selling={book.sellingPrice} big />
          {percent > 0 && <p className="text-sale font-semibold mt-2">Tiết kiệm {vnd(book.price - book.sellingPrice)}</p>}
          <BuyBox bookId={book.id} title={book.title} stock={book.stock} discontinued={book.isDiscontinued} />
        </aside>
      </div>

      <section id="danh-gia" className="mt-16 max-w-2xl">
        <h2 className="text-3xl mb-4">Đánh giá của người đã mua</h2>
        {reviews && reviews.items.length > 0 ? (
          <ul className="border-t border-rule">
            {reviews.items.map((r) => (
              <li key={r.id} className="py-4 border-b border-rule">
                <div className="flex gap-3 items-baseline"><b>{r.reviewerName}</b><span className="text-ink2 text-sm">{dateVi(r.createdAt)}</span><span className="font-semibold">{r.rating} sao</span></div>
                {r.title && <div className="font-semibold mt-1">{r.title}</div>}
                {r.content && <p className="mt-1">{r.content}</p>}
              </li>
            ))}
          </ul>
        ) : (
          <p className="text-ink2">Chưa có đánh giá nào.</p>
        )}
        <div className="mt-4"><ReviewForm bookId={book.id} /></div>
        <p className="text-ink2 mt-4">Chỉ người đã nhận sách mới viết được đánh giá, mỗi người một đánh giá cho mỗi cuốn.</p>
      </section>

      {related.length > 0 && (
        <section className="mt-16">
          <h2 className="text-3xl mb-6">Bạn có thể thích</h2>
          <ShelfRow books={related} columns={5} />
        </section>
      )}
    </div>
  );
}
