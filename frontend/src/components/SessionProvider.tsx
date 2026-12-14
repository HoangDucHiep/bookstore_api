"use client";

import { createContext, useCallback, useContext, useEffect, useState } from "react";
import { api } from "@/lib/client";

export type Me = { fullName: string; role: string };
type SessionValue = { me: Me | null | undefined; reload: () => Promise<void>; clear: () => void };

const SessionContext = createContext<SessionValue | null>(null);

export function useSession() {
  const ctx = useContext(SessionContext);
  if (!ctx) throw new Error("useSession phải nằm trong SessionProvider");
  return ctx;
}

// Biết ai đang đăng nhập (undefined = chưa kiểm tra xong, null = khách). Hỏi server một lần, rồi chỉ hỏi lại sau khi đăng nhập.
export function SessionProvider({ children }: { children: React.ReactNode }) {
  const [me, setMe] = useState<Me | null | undefined>(undefined);

  const reload = useCallback(async () => {
    try { setMe(await api<Me>("me")); } catch { setMe(null); }
  }, []);
  const clear = useCallback(() => setMe(null), []);

  useEffect(() => { api<Me>("me").then(setMe).catch(() => setMe(null)); }, []);

  return <SessionContext value={{ me, reload, clear }}>{children}</SessionContext>;
}
