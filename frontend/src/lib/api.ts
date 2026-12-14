import { API_PREFIX } from "@/lib/config";

export type Paged<T> = { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number };

export type Category = { id: string; name: string; slug: string; parentId: string | null };

/** Lỗi theo ProblemDetails của backend. */
export class ApiError extends Error {
  constructor(
    public status: number,
    message: string,
    public errors?: Record<string, string[]>,
  ) {
    super(message);
  }
}

export async function toApiError(res: Response): Promise<ApiError> {
  try {
    const p = await res.json();
    return new ApiError(res.status, p.detail ?? p.title ?? "Có lỗi xảy ra", p.errors);
  } catch {
    return new ApiError(res.status, "Có lỗi xảy ra, vui lòng thử lại");
  }
}

/** Dùng trong Server Component cho dữ liệu công khai (không cần đăng nhập). Có cache ngắn. */
export async function serverGet<T>(path: string, revalidate = 60): Promise<T> {
  const res = await fetch(`${API_PREFIX}${path}`, { next: { revalidate } });
  if (!res.ok) throw await toApiError(res);
  return res.json() as Promise<T>;
}

export async function getCategories(): Promise<Category[]> {
  try {
    const page = await serverGet<Paged<Category>>("/categories?pageSize=100", 300);
    return page.items;
  } catch {
    // Header vẫn hiển thị được khi backend tạm thời không trả lời.
    return [];
  }
}
