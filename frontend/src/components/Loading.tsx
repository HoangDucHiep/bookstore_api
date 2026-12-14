export function Loading({ text = "Đang tải..." }: { text?: string }) {
  return <p className="text-ink2" role="status">{text}</p>;
}

export function ErrorNote({ message }: { message: string }) {
  return <p className="text-sale" role="alert">{message}</p>;
}
