"use client";

import Link from "next/link";
import { useState } from "react";
import type { BookListItem } from "@/lib/types";
import { authorNames, discountPercent } from "@/lib/types";
import { BookCover } from "./BookCover";
import { Price } from "./Price";
import { Sticker } from "./Sticker";
import { AddToCartButton } from "./AddToCartButton";
import { btnSm, btnSmLine } from "./buttons";

// Màu gáy theo danh mục: cùng danh mục thì cùng màu, như sách xếp theo ngăn.
const PALETTE: [string, string][] = [
  ["#0E6B6B", "#fff"], ["#3B5B8A", "#fff"], ["#6B2D5C", "#fff"], ["#DFA62F", "#0F2E2D"],
  ["#5B6B1E", "#fff"], ["#97382A", "#fff"], ["#2F3A3A", "#fff"],
];

function colorFor(name: string) {
  let h = 0;
  for (const ch of name) h = (h * 31 + ch.charCodeAt(0)) >>> 0;
  return PALETTE[h % PALETTE.length];
}

export function SpineShelf({ books }: { books: BookListItem[] }) {
  const [active, setActive] = useState(0);
  const picked = books[active];
  if (!picked) return null;

  return (
    <div className="grid gap-10 lg:grid-cols-[1fr_580px] items-end">
      <div role="group" aria-label="Gáy sách trên kệ" className="flex items-end gap-[3px] overflow-x-auto pt-7 px-1.5 -mt-7 [scrollbar-width:none]">
        {books.map((b, i) => {
          const [bg, fg] = colorFor(b.categoryName);
          // Độ dày gáy theo mức độ phổ biến, chiều cao lệch nhẹ cho giống kệ thật.
          const width = 40 + ((b.title.length * 7) % 24);
          const height = 300 + ((i * 37) % 80);
          return (
            <button
              key={b.id}
              onMouseEnter={() => setActive(i)}
              onFocus={() => setActive(i)}
              onClick={() => setActive(i)}
              aria-pressed={i === active}
              aria-label={`${b.title}, ${authorNames(b.authors)}`}
              style={{ width, height, background: bg, color: fg }}
              className={`relative flex-none flex items-center gap-3.5 rounded-t-sm px-0 pt-11 pb-[54px] font-semibold text-[15px] leading-[1.3] [writing-mode:vertical-rl] transition-transform duration-200 before:absolute before:inset-x-0 before:top-[30px] before:h-[3px] before:bg-white/35 after:absolute after:inset-x-0 after:bottom-11 after:h-[3px] after:bg-white/35 ${i === active ? "-translate-y-[26px]" : "hover:-translate-y-3"}`}
            >
              <span className="flex-1 min-h-0 overflow-hidden text-ellipsis whitespace-nowrap">{b.title}</span>
              <span className="flex-none max-h-[84px] overflow-hidden text-ellipsis whitespace-nowrap text-[12.5px] font-normal opacity-90">
                {authorNames(b.authors).split(",")[0]}
              </span>
            </button>
          );
        })}
      </div>

      <div aria-live="polite" className="grid grid-cols-[auto_minmax(260px,1fr)] gap-x-8 items-end max-sm:grid-cols-1">
        <div className="relative self-end">
          <BookCover src={picked.coverUrl ?? picked.thumbnailUrl} title={picked.title} className="h-[300px] w-auto" />
          <Sticker percent={discountPercent(picked.price, picked.sellingPrice)} className="absolute -right-5 bottom-[18px]" />
        </div>
        <div>
          <h2 className="text-[27px] mb-1.5">{picked.title}</h2>
          <div className="text-ink2 mb-3">{authorNames(picked.authors)}</div>
          <div className="mb-4"><Price price={picked.price} selling={picked.sellingPrice} big /></div>
          <div className="flex gap-2.5 flex-wrap">
            <AddToCartButton bookId={picked.id} title={picked.title} className={btnSm}>Thêm vào giỏ</AddToCartButton>
            <Link href={`/books/${picked.slug}`} className={btnSmLine}>Xem chi tiết</Link>
          </div>
        </div>
      </div>
    </div>
  );
}
