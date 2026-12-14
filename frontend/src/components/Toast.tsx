"use client";

import Link from "next/link";
import { createContext, useCallback, useContext, useState } from "react";

type Toast = { id: number; message: string; tone: "ok" | "error"; href?: string; hrefLabel?: string };
type ShowToast = (t: Omit<Toast, "id">) => void;

const ToastContext = createContext<ShowToast>(() => {});
export const useToast = () => useContext(ToastContext);

// Thông báo nổi ở góc dưới; vùng aria-live giúp trình đọc màn hình đọc nội dung mới.
export function ToastProvider({ children }: { children: React.ReactNode }) {
  const [toasts, setToasts] = useState<Toast[]>([]);

  const show = useCallback<ShowToast>((t) => {
    const id = Date.now() + Math.random();
    setToasts((list) => [...list.slice(-2), { ...t, id }]);
    setTimeout(() => setToasts((list) => list.filter((x) => x.id !== id)), t.tone === "error" ? 5000 : 3500);
  }, []);

  return (
    <ToastContext value={show}>
      {children}
      <div aria-live="polite" className="fixed bottom-5 right-5 z-50 flex flex-col gap-2 max-w-sm">
        {toasts.map((t) => (
          <div key={t.id} className={`bg-sheet border-l-4 ${t.tone === "error" ? "border-sale" : "border-teal"} px-4 py-3 shadow-[4px_4px_0_rgba(15,46,45,0.18)]`}>
            <span className={t.tone === "error" ? "text-sale" : ""}>{t.message}</span>
            {t.href && <Link href={t.href} className="ml-3 font-semibold text-teal underline underline-offset-4">{t.hrefLabel}</Link>}
          </div>
        ))}
      </div>
    </ToastContext>
  );
}
