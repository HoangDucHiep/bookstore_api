import { STATUS_LABEL, type OrderStatus } from "@/lib/types";

const SQUARE: Record<OrderStatus, string> = {
  Pending: "bg-sticker", Processing: "bg-[#3B5B8A]", Shipping: "bg-[#3B5B8A]", Completed: "bg-ok", Cancelled: "bg-sale", Expired: "bg-ink2",
};

// Ô vuông màu + chữ (không chỉ dựa vào màu) để người mù màu vẫn đọc được trạng thái.
export function OrderStatusBadge({ status }: { status: OrderStatus }) {
  return (
    <span className="inline-flex items-center gap-2 font-semibold">
      <span className={`size-3 ${SQUARE[status]}`} aria-hidden />
      {STATUS_LABEL[status]}
    </span>
  );
}
