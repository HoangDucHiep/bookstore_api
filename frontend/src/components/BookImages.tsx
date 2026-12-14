"use client";

import { useCallback, useEffect, useState } from "react";
import { api } from "@/lib/client";
import type { BookImage } from "@/lib/types";

/* eslint-disable @next/next/no-img-element */
export function BookImages({ bookId }: { bookId: string }) {
  const [images, setImages] = useState<BookImage[]>([]);
  const [error, setError] = useState("");
  const [version, setVersion] = useState(0);

  useEffect(() => { api<BookImage[]>(`admin/books/${bookId}/images`).then(setImages).catch((e) => setError(e.message)); }, [bookId, version]);

  const run = useCallback(async (fn: () => Promise<unknown>) => {
    try { await fn(); setError(""); setVersion((v) => v + 1); }
    catch (e) { setError(e instanceof Error ? e.message : "Có lỗi xảy ra"); }
  }, []);

  function upload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    const form = new FormData();
    form.append("file", file);
    run(() => api(`admin/books/${bookId}/images`, { form }));
    e.target.value = "";
  }

  return (
    <section>
      <h2 className="text-2xl mb-3">Ảnh bìa</h2>
      {error && <p role="alert" className="text-sale mb-2">{error}</p>}
      <ul className="flex flex-wrap gap-5">
        {images.map((i) => (
          <li key={i.id} className="w-32">
            <img src={i.thumbnailUrl} alt="" className="w-32 h-44 object-cover shadow-[3px_4px_0_rgba(15,46,45,0.18)]" />
            <div className="mt-2 text-sm flex flex-col items-start gap-1">
              {i.isPrimary ? <b>Ảnh chính</b> : <button onClick={() => run(() => api(`admin/books/${bookId}/images/${i.id}/primary`, { method: "PUT" }))} className="underline underline-offset-4">Đặt làm ảnh chính</button>}
              <button onClick={() => run(() => api(`admin/books/${bookId}/images/${i.id}`, { method: "DELETE" }))} className="underline underline-offset-4">Xóa</button>
            </div>
          </li>
        ))}
      </ul>
      <label className="block mt-4 font-semibold">
        Tải ảnh lên (JPG, PNG, WebP, tối đa 5 MB)
        <input type="file" accept="image/jpeg,image/png,image/webp" onChange={upload} className="block mt-1 font-normal" />
      </label>
    </section>
  );
}
