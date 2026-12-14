"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { api } from "@/lib/client";
import { vnd } from "@/lib/format";
import { Loading } from "@/components/Loading";

type Item = { bookId: string; title: string; slug: string; sellingPrice: number; isAvailable: boolean; primaryThumbnailUrl: string | null; authors: { name: string }[] };

export default function WishlistPage() {
  const [items, setItems] = useState<Item[] | null>(null);
  const [version, setVersion] = useState(0);

  useEffect(() => { api<{ items: Item[] }>("wishlist?pageSize=100").then((r) => setItems(r.items)); }, [version]);

  async function act(path: string, method: string) {
    await api(path, { method });
    setVersion((v) => v + 1);
  }

  if (!items) return <Loading />;
  return (
    <div>
      <h1 className="text-4xl mb-6">Yêu thích</h1>
      {items.length === 0 && <p>Chưa có cuốn nào. Bấm Lưu lại ở trang chi tiết sách để thêm vào đây.</p>}
      <ul className="border-t-2 border-ink">
        {items.map((i) => (
          <li key={i.bookId} className="flex gap-4 py-4 border-b border-rule">
            {/* eslint-disable-next-line @next/next/no-img-element */}
            {i.primaryThumbnailUrl && <img src={i.primaryThumbnailUrl} alt="" className="w-16 h-24 object-cover" />}
            <div className="flex-1">
              <Link href={`/books/${i.slug}`} className="font-bold hover:underline">{i.title}</Link>
              <div className="text-ink2">{i.authors.map((a) => a.name).join(", ")}</div>
              <b>{vnd(i.sellingPrice)}</b>
              {!i.isAvailable && <span className="ml-3 text-sale">Hiện không bán</span>}
            </div>
            <div className="flex flex-col gap-1 items-end">
              {i.isAvailable && <button onClick={() => act(`wishlist/${i.bookId}/move-to-cart`, "POST")} className="font-semibold text-teal underline underline-offset-4">Chuyển vào giỏ</button>}
              <button onClick={() => act(`wishlist/${i.bookId}`, "DELETE")} className="underline underline-offset-4">Bỏ lưu</button>
            </div>
          </li>
        ))}
      </ul>
    </div>
  );
}
