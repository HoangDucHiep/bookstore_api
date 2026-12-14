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
