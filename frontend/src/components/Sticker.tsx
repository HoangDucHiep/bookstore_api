// Tem giá vàng tròn, như tem dán trên bìa sách ở hiệu sách.
export function Sticker({ percent, className = "" }: { percent: number; className?: string }) {
  if (percent <= 0) return null;
  return (
    <span
      className={`grid place-items-center size-[60px] rounded-full bg-sticker text-ink font-extrabold text-[15px] rotate-[-8deg] ${className}`}
      aria-label={`Giảm ${percent} phần trăm`}
    >
      -{percent}%
    </span>
  );
}
