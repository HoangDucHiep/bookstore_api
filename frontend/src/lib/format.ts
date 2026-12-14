const vndFormat = new Intl.NumberFormat("vi-VN");

export const vnd = (n: number) => `${vndFormat.format(n)}đ`;

export const dateVi = (iso: string) => new Date(iso).toLocaleDateString("vi-VN");
