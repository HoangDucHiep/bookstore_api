/* eslint-disable @next/next/no-img-element -- ảnh bìa lấy từ nhiều nguồn (R2, Open Library), không cần tối ưu qua next/image */
export function BookCover({ src, title, className = "" }: { src: string | null; title: string; className?: string }) {
  if (!src) {
    // Sách chưa có ảnh: khung trống ghi tên sách, vẫn đúng tỉ lệ bìa.
    return (
      <div className={`aspect-[2/3] bg-sheet border border-rule grid place-items-center p-3 text-center text-sm text-ink2 ${className}`}>
        {title}
      </div>
    );
  }
  return <img src={src} alt={`Bìa sách ${title}`} loading="lazy" className={`shadow-[6px_8px_0_rgba(15,46,45,0.18)] rounded-sm ${className}`} />;
}
