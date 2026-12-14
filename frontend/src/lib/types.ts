// Kiểu dữ liệu khớp DTO của backend (xem backend/src/BookStore.Application).
export type Author = { id: string; name: string };

export type BookListItem = {
  id: string;
  title: string;
  slug: string;
  isbn: string | null;
  price: number;
  discountPrice: number | null;
  sellingPrice: number;
  stock: number;
  isDiscontinued: boolean;
  averageRating: number;
  reviewCount: number;
  soldCount: number;
  categoryName: string;
  publisherName: string;
  authors: Author[];
  coverUrl: string | null;
  thumbnailUrl: string | null;
};

export type BookImage = { id: string; url: string; thumbnailUrl: string; isPrimary: boolean; sortOrder: number };

export type BookDetail = {
  id: string;
  title: string;
  slug: string;
  isbn: string | null;
  description: string | null;
  price: number;
  discountPrice: number | null;
  sellingPrice: number;
  stock: number;
  publishedYear: number | null;
  pages: number | null;
  isDiscontinued: boolean;
  averageRating: number;
  reviewCount: number;
  soldCount: number;
  category: { id: string; name: string; slug: string };
  publisher: { id: string; name: string };
  authors: Author[];
  images: BookImage[];
};

export type Review = {
  id: string;
  bookId: string;
  rating: number;
  title: string | null;
  content: string | null;
  reviewerName: string;
  createdAt: string;
};

export type CartItem = {
  id: string;
  bookId: string;
  title: string;
  slug: string;
  price: number;
  discountPrice: number | null;
  sellingPrice: number;
  quantity: number;
  stock: number;
  lineTotal: number;
  isValid: boolean;
  invalidReason: string | null;
  primaryThumbnailUrl: string | null;
  authors: Author[];
};

export type Cart = {
  id: string | null;
  items: CartItem[];
  subtotal: number;
  totalQuantity: number;
  hasInvalidItems: boolean;
};

export const authorNames = (authors: Author[]) => authors.map((a) => a.name).join(", ");

/** Phần trăm giảm giá làm tròn; 0 nếu không giảm. */
export const discountPercent = (price: number, selling: number) =>
  price > 0 && selling < price ? Math.round(((price - selling) / price) * 100) : 0;

export type CouponPreview = { couponCode: string; isValid: boolean; discount: number; totalAfterDiscount: number; reason: string | null; message: string | null };
export type CartWithCoupon = Cart & { couponPreview?: CouponPreview | null };

export type Address = {
  id: string; receiverName: string; phone: string; provinceCode: string; provinceName: string;
  wardCode: string; wardName: string; addressLine: string; isDefault: boolean;
};
export type Province = { code: string; name: string };
export type Ward = { code: string; name: string };

export type OrderStatus = "Pending" | "Processing" | "Shipping" | "Completed" | "Cancelled" | "Expired";
export type PaymentStatus = "Unpaid" | "Paid" | "Refunded";
export type PaymentMethod = "VNPay" | "COD";

export type OrderListItem = { id: string; orderNumber: string; status: OrderStatus; paymentStatus: PaymentStatus; total: number; itemCount: number; createdAt: string };
export type OrderItem = { bookId: string; title: string; unitPrice: number; quantity: number; lineTotal: number };
export type Order = {
  id: string; orderNumber: string; status: OrderStatus; paymentMethod: PaymentMethod; paymentStatus: PaymentStatus;
  subtotal: number; discountAmount: number; shippingFee: number; total: number; couponCode: string | null;
  shippingAddress: { receiverName: string; phone: string; province: string; ward: string; addressLine: string };
  note: string | null; items: OrderItem[]; expiresAt: string | null; createdAt: string;
};

export const STATUS_LABEL: Record<OrderStatus, string> = {
  Pending: "Chờ thanh toán", Processing: "Đang xử lý", Shipping: "Đang giao", Completed: "Hoàn tất", Cancelled: "Đã hủy", Expired: "Hết hạn",
};
