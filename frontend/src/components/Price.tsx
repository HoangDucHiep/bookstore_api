import { vnd } from "@/lib/format";

export function Price({ price, selling, big = false }: { price: number; selling: number; big?: boolean }) {
  const discounted = selling < price;
  return (
    <span className="flex items-baseline gap-3">
      <b className={`${discounted ? "text-sale" : ""} ${big ? "text-4xl" : "text-lg"}`}>{vnd(selling)}</b>
      {discounted && <s className="text-ink2">{vnd(price)}</s>}
    </span>
  );
}
