"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { api, ApiError } from "@/lib/client";
import { ApiForm } from "./Form";

// Backend chỉ nhận review từ người đã có đơn Completed chứa sách này; nếu không thì trả lỗi và ta hiển thị lại.
export function ReviewForm({ bookId }: { bookId: string }) {
  const router = useRouter();
  const [open, setOpen] = useState(false);

  if (!open) return <button onClick={() => setOpen(true)} className="font-semibold text-teal underline underline-offset-4">Viết đánh giá</button>;

  return (
    <div className="max-w-md border-t-2 border-ink pt-4">
      <ApiForm
        submitLabel="Gửi đánh giá"
        onSubmit={async (v) => {
          try {
            await api(`books/${bookId}/reviews`, { json: { rating: Number(v.rating), title: v.title || null, content: v.content || null } });
          } catch (e) {
            if (e instanceof ApiError && e.status === 401) { router.push(`/login?next=${encodeURIComponent(location.pathname)}`); return; }
            throw e;
          }
          setOpen(false);
          router.refresh();
        }}
      >
        <div>
          <label htmlFor="rating" className="block font-bold mb-1">Số sao</label>
          <select id="rating" name="rating" defaultValue="5" className="min-h-11 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet">
            {[5, 4, 3, 2, 1].map((n) => <option key={n} value={n}>{n} sao</option>)}
          </select>
        </div>
        <div>
          <label htmlFor="title" className="block font-bold mb-1">Tiêu đề (không bắt buộc)</label>
          <input id="title" name="title" maxLength={100} className="w-full min-h-11 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet" />
        </div>
        <div>
          <label htmlFor="content" className="block font-bold mb-1">Nội dung</label>
          <textarea id="content" name="content" rows={4} maxLength={2000} className="w-full border-[1.5px] border-ink2 rounded-md p-3 bg-sheet" />
        </div>
      </ApiForm>
    </div>
  );
}
