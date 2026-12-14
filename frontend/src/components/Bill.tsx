import { vnd } from "@/lib/format";

// Hóa đơn kiểu quầy sách: tên khoản và số tiền nối nhau bằng đường chấm.
export function Bill({ rows, total, totalLabel = "Tổng cộng", children }: {
  rows: { label: string; value: string; tone?: "sale" }[];
  total: number;
  totalLabel?: string;
  children?: React.ReactNode;
}) {
  return (
    <div className="bg-sheet border-t-2 border-ink p-6">
      <h2 className="text-xl mb-4">Tóm tắt đơn hàng</h2>
      <dl className="space-y-2">
        {rows.map((r) => (
          <div key={r.label} className="flex items-baseline gap-2">
            <dt>{r.label}</dt>
            <span className="flex-1 border-b border-dotted border-ink2" aria-hidden />
            <dd className={r.tone === "sale" ? "text-sale" : ""}>{r.value}</dd>
          </div>
        ))}
      </dl>
      <div className="flex items-baseline justify-between border-t-2 border-ink mt-4 pt-3 text-xl font-bold">
        <span>{totalLabel}</span><span>{vnd(total)}</span>
      </div>
      {children && <div className="mt-5 space-y-3">{children}</div>}
    </div>
  );
}
