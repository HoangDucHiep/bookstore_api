import Link from "next/link";
import type { BookListItem } from "@/lib/types";
import { authorNames, discountPercent } from "@/lib/types";
import { BookCover } from "./BookCover";
import { Price } from "./Price";
import { Sticker } from "./Sticker";
import { AddToCartButton } from "./AddToCartButton";

// Một hàng sách đứng trên "tấm ván" xanh ngọc, nhãn giá nằm ngay dưới như ở kệ hiệu sách.
export function ShelfRow({ books, columns = 4 }: { books: BookListItem[]; columns?: 4 | 5 }) {
  return (
    <ul className={`grid gap-x-6 ${columns === 5 ? "grid-cols-2 md:grid-cols-5" : "grid-cols-2 md:grid-cols-4"}`}>
      {books.map((b) => (
        <li key={b.id} className="flex flex-col">
          <Link href={`/books/${b.slug}`} className="relative flex items-end justify-center h-[300px] border-b-[10px] border-teal px-3 pt-4">
            <BookCover src={b.coverUrl ?? b.thumbnailUrl} title={b.title} className="max-h-[280px] w-auto" />
            <Sticker percent={discountPercent(b.price, b.sellingPrice)} className="absolute right-2 bottom-3" />
          </Link>
          <div className="pt-3 pb-8 flex flex-col gap-1">
            <Link href={`/books/${b.slug}`} className="font-bold leading-snug hover:underline">{b.title}</Link>
            <span className="text-ink2 text-[15px]">{authorNames(b.authors)}</span>
            <Price price={b.price} selling={b.sellingPrice} />
            {b.stock > 0 && !b.isDiscontinued ? (
              <AddToCartButton bookId={b.id} title={b.title} className="mt-1 self-start font-semibold text-teal underline underline-offset-4 decoration-[1.5px] hover:text-ink">
                Thêm vào giỏ
              </AddToCartButton>
            ) : (
              <span className="mt-1 text-ink2">Hết hàng</span>
            )}
          </div>
        </li>
      ))}
    </ul>
  );
}
