import type { Metadata } from "next";
import { Literata } from "next/font/google";
import "./globals.css";
import { Header } from "@/components/Header";
import { Footer } from "@/components/Footer";
import { getCategories } from "@/lib/api";
import { ToastProvider } from "@/components/Toast";
import { CartProvider } from "@/components/CartProvider";
import { SessionProvider } from "@/components/SessionProvider";

const literata = Literata({ subsets: ["latin", "latin-ext", "vietnamese"], variable: "--font-literata" });

export const metadata: Metadata = {
  title: { default: "BookStore", template: "%s | BookStore" },
  description: "Nhà sách trực tuyến: đặt sách, trả tiền khi nhận hàng hoặc qua VNPay.",
};

export default async function RootLayout({ children }: { children: React.ReactNode }) {
  const categories = await getCategories();
  return (
    <html lang="vi" className={literata.variable}>
      <body className="min-h-screen flex flex-col">
        <ToastProvider>
          <SessionProvider>
            <CartProvider>
              <Header categories={categories} />
              <main className="flex-1">{children}</main>
              <Footer />
            </CartProvider>
          </SessionProvider>
        </ToastProvider>
      </body>
    </html>
  );
}
