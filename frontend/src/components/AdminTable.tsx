// Bảng dày, không viền khung: chỉ kẻ ngang mảnh như sổ sách.
export function AdminTable({ head, children }: { head: string[]; children: React.ReactNode }) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-left">
        <thead>
          <tr className="border-b-2 border-ink">{head.map((h) => <th key={h} className="py-2 pr-4 font-bold whitespace-nowrap">{h}</th>)}</tr>
        </thead>
        <tbody className="[&_td]:py-2.5 [&_td]:pr-4 [&_tr]:border-b [&_tr]:border-rule">{children}</tbody>
      </table>
    </div>
  );
}

export function Pager({ page, totalPages, onPage }: { page: number; totalPages: number; onPage: (p: number) => void }) {
  if (totalPages <= 1) return null;
  return (
    <div className="flex items-center gap-6 mt-4">
      <button disabled={page <= 1} onClick={() => onPage(page - 1)} className="font-semibold text-teal underline disabled:opacity-40">Trang trước</button>
      <span>Trang {page} / {totalPages}</span>
      <button disabled={page >= totalPages} onClick={() => onPage(page + 1)} className="font-semibold text-teal underline disabled:opacity-40">Trang sau</button>
    </div>
  );
}
