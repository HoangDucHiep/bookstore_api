"use client";

import { use, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { api } from "@/lib/client";
import type { BookDetail } from "@/lib/types";
import { ApiForm, Field } from "@/components/Form";
import { Loading } from "@/components/Loading";
import { BookImages } from "@/components/BookImages";

type Option = { id: string; name: string };
const selectClass = "w-full min-h-11 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet";

export default function BookEditor({ params }: { params: Promise<{ id: string }> }) {
  const { id } = use(params);
  const isNew = id === "new";
  const router = useRouter();
  const [book, setBook] = useState<BookDetail | null>(null);
  const [categories, setCategories] = useState<Option[]>([]);
  const [publishers, setPublishers] = useState<Option[]>([]);
  const [authors, setAuthors] = useState<Option[]>([]);
  const [ready, setReady] = useState(isNew);

  useEffect(() => {
    Promise.all([
      api<{ items: Option[] }>("admin/categories?pageSize=100").then((r) => setCategories(r.items)),
      api<{ items: Option[] }>("admin/publishers?pageSize=100").then((r) => setPublishers(r.items)),
      api<{ items: Option[] }>("admin/authors?pageSize=100").then((r) => setAuthors(r.items)),
      isNew ? Promise.resolve() : api<BookDetail>(`admin/books/${id}`).then(setBook),
    ]).then(() => setReady(true));
  }, [id, isNew]);

  if (!ready) return <Loading />;

  return (
    <div className="max-w-2xl space-y-12">
      <section>
        <h1 className="text-4xl mb-6">{isNew ? "Thêm sách" : "Sửa sách"}</h1>
        <ApiForm
          submitLabel="Lưu sách"
          onSubmit={async (v, form) => {
            const body = {
              title: v.title, slug: v.slug || null, isbn: v.isbn || null, description: v.description || null,
              price: Number(v.price), discountPrice: v.discountPrice ? Number(v.discountPrice) : null, stock: Number(v.stock),
              publishedYear: v.publishedYear ? Number(v.publishedYear) : null, pages: v.pages ? Number(v.pages) : null,
              categoryId: v.categoryId, publisherId: v.publisherId, authorIds: form.getAll("authorIds"), isDiscontinued: v.isDiscontinued === "on",
            };
            if (isNew) {
              const created = await api<BookDetail>("admin/books", { json: body });
              router.push(`/admin/books/${created.id}`);
            } else {
              setBook(await api<BookDetail>(`admin/books/${id}`, { method: "PUT", json: body }));
            }
          }}
        >
          <Field label="Tên sách" name="title" defaultValue={book?.title} />
          <Field label="Slug (để trống sẽ tự sinh hoặc giữ nguyên)" name="slug" required={false} defaultValue={book?.slug} />
          <Field label="ISBN" name="isbn" required={false} defaultValue={book?.isbn} />
          <div className="grid grid-cols-3 gap-4">
            <Field label="Giá niêm yết" name="price" type="number" defaultValue={book?.price} />
            <Field label="Giá giảm" name="discountPrice" type="number" required={false} defaultValue={book?.discountPrice} />
            <Field label="Tồn kho" name="stock" type="number" defaultValue={book?.stock} />
          </div>
          <div className="grid grid-cols-2 gap-4">
            <Field label="Năm xuất bản" name="publishedYear" type="number" required={false} defaultValue={book?.publishedYear} />
            <Field label="Số trang" name="pages" type="number" required={false} defaultValue={book?.pages} />
          </div>
          {[["categoryId", "Danh mục", categories, book?.category.id], ["publisherId", "Nhà xuất bản", publishers, book?.publisher.id]].map(([name, label, list, current]) => (
            <div key={name as string}>
              <label htmlFor={name as string} className="block font-bold mb-1">{label as string}</label>
              <select id={name as string} name={name as string} required defaultValue={(current as string) ?? ""} className={selectClass}>
                <option value="">Chọn</option>
                {(list as Option[]).map((o) => <option key={o.id} value={o.id}>{o.name}</option>)}
              </select>
            </div>
          ))}
          <div>
            <label htmlFor="authorIds" className="block font-bold mb-1">Tác giả (giữ Ctrl để chọn nhiều)</label>
            <select id="authorIds" name="authorIds" multiple required defaultValue={book?.authors.map((a) => a.id) ?? []} className={`${selectClass} h-32`}>
              {authors.map((o) => <option key={o.id} value={o.id}>{o.name}</option>)}
            </select>
          </div>
          <div>
            <label htmlFor="description" className="block font-bold mb-1">Mô tả</label>
            <textarea id="description" name="description" rows={5} defaultValue={book?.description ?? ""} className="w-full border-[1.5px] border-ink2 rounded-md p-3 bg-sheet" />
          </div>
          <label className="flex items-center gap-2"><input type="checkbox" name="isDiscontinued" defaultChecked={book?.isDiscontinued} /> Ngừng kinh doanh</label>
        </ApiForm>
      </section>
      {!isNew && book && <BookImages bookId={id} />}
    </div>
  );
}
