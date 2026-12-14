"use client";

import { createContext, useCallback, useContext, useEffect, useRef, useState } from "react";
import { api, ApiError } from "@/lib/client";
import type { Cart, CartItem } from "@/lib/types";
import { useToast } from "./Toast";

type CartContextValue = {
  cart: Cart | null;
  count: number;
  add: (bookId: string, quantity: number, title: string) => Promise<void>;
  setQty: (bookId: string, quantity: number) => void;
  remove: (bookId: string) => void;
  refresh: () => Promise<void>;
  reset: () => void;
};

const CartContext = createContext<CartContextValue | null>(null);

export function useCart() {
  const ctx = useContext(CartContext);
  if (!ctx) throw new Error("useCart phải nằm trong CartProvider");
  return ctx;
}

// Tính lại tổng từ danh sách dòng để giao diện đổi ngay, không chờ server.
function withItems(cart: Cart, items: CartItem[]): Cart {
  const valid = items.filter((i) => i.isValid);
  return {
    ...cart,
    items,
    subtotal: valid.reduce((n, i) => n + i.lineTotal, 0),
    totalQuantity: valid.reduce((n, i) => n + i.quantity, 0),
    hasInvalidItems: items.some((i) => !i.isValid),
  };
}

export function CartProvider({ children }: { children: React.ReactNode }) {
  const toast = useToast();
  const [cart, setCart] = useState<Cart | null>(null);
  // Mỗi sách có một bộ đếm giờ: người dùng bấm + liên tục thì chỉ gửi giá trị cuối lên server.
  const timers = useRef(new Map<string, ReturnType<typeof setTimeout>>());

  const refresh = useCallback(async () => {
    try {
      setCart(await api<Cart>("cart"));
    } catch {
      setCart(null); // 401: khách chưa đăng nhập, hoặc lỗi mạng
    }
  }, []);

  useEffect(() => {
    api<Cart>("cart").then(setCart).catch(() => setCart(null));
  }, []);

  const add = useCallback(async (bookId: string, quantity: number, title: string) => {
    const next = await api<Cart>("cart/items", { json: { bookId, quantity } });
    setCart(next);
    toast({ message: `Đã thêm "${title}" vào giỏ hàng.`, tone: "ok", href: "/cart", hrefLabel: "Xem giỏ hàng" });
  }, [toast]);

  const setQty = useCallback((bookId: string, quantity: number) => {
    setCart((c) => c && withItems(c, c.items.map((i) => (i.bookId === bookId ? { ...i, quantity, lineTotal: i.sellingPrice * quantity } : i))));
    clearTimeout(timers.current.get(bookId));
    timers.current.set(bookId, setTimeout(async () => {
      timers.current.delete(bookId);
      try {
        const next = await api<Cart>(`cart/items/${bookId}`, { method: "PUT", json: { quantity } });
        // Nếu người dùng đã bấm tiếp trong lúc chờ thì bỏ kết quả cũ, tránh số nhảy lùi.
        if (!timers.current.has(bookId)) setCart(next);
      } catch (e) {
        toast({ message: e instanceof ApiError ? e.message : "Không cập nhật được số lượng", tone: "error" });
        await refresh();
      }
    }, 400));
  }, [refresh, toast]);

  const remove = useCallback((bookId: string) => {
    clearTimeout(timers.current.get(bookId));
    timers.current.delete(bookId);
    setCart((c) => c && withItems(c, c.items.filter((i) => i.bookId !== bookId)));
    api(`cart/items/${bookId}`, { method: "DELETE" }).catch(async () => {
      toast({ message: "Không xóa được sách khỏi giỏ", tone: "error" });
      await refresh();
    });
  }, [refresh, toast]);

  const reset = useCallback(() => setCart(null), []);

  return (
    <CartContext value={{ cart, count: cart?.totalQuantity ?? 0, add, setQty, remove, refresh, reset }}>
      {children}
    </CartContext>
  );
}
