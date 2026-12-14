// Lớp CSS dùng chung cho nút, tránh lặp chuỗi dài ở mọi nơi.
const base = "inline-flex items-center justify-center rounded-md border-2 font-semibold whitespace-nowrap leading-tight disabled:opacity-50";
export const btn = `${base} min-h-[46px] px-[22px] border-ink bg-ink text-sheet hover:bg-teal hover:border-teal`;
export const btnLine = `${base} min-h-[46px] px-[22px] border-ink bg-transparent text-ink hover:bg-ink hover:text-sheet`;
export const btnSm = `${base} min-h-[38px] px-3.5 text-[14.5px] border-ink bg-ink text-sheet hover:bg-teal hover:border-teal`;
export const btnSmLine = `${base} min-h-[38px] px-3.5 text-[14.5px] border-ink bg-transparent text-ink hover:bg-ink hover:text-sheet`;
