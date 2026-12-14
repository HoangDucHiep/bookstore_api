"use client";

import { useState } from "react";
import { ApiError } from "@/lib/client";
import { btn } from "./buttons";

export function Field({ label, name, type = "text", hint, autoComplete, required = true, defaultValue }: {
  label: string; name: string; type?: string; hint?: string; autoComplete?: string; required?: boolean; defaultValue?: string | number | null;
}) {
  return (
    <div>
      <label htmlFor={name} className="block font-bold mb-1">{label}</label>
      <input
        id={name} name={name} type={type} required={required} autoComplete={autoComplete} defaultValue={defaultValue ?? undefined} step={type === "number" ? "any" : undefined}
        className="w-full min-h-11 border-[1.5px] border-ink2 rounded-md px-3 bg-sheet"
      />
      {hint && <small className="text-ink2">{hint}</small>}
    </div>
  );
}

/** Form gọi API: gom giá trị các ô nhập thành object, hiện lỗi từ backend (ProblemDetails). */
export function ApiForm({ submitLabel, onSubmit, children }: {
  submitLabel: string;
  onSubmit: (values: Record<string, string>, form: FormData) => Promise<void>;
  children: React.ReactNode;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string[]>([]);

  async function handle(e: React.FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const form = new FormData(e.currentTarget);
    const values = Object.fromEntries(form) as Record<string, string>;
    setBusy(true);
    setError([]);
    try {
      await onSubmit(values, form);
    } catch (err) {
      if (err instanceof ApiError && err.errors) setError(Object.values(err.errors).flat());
      else setError([err instanceof Error ? err.message : "Có lỗi xảy ra"]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <form onSubmit={handle} className="space-y-5">
      {children}
      {error.length > 0 && (
        <ul role="alert" className="text-sale">{error.map((m) => <li key={m}>{m}</li>)}</ul>
      )}
      <button disabled={busy} className={`${btn} w-full`}>{busy ? "Đang xử lý..." : submitLabel}</button>
    </form>
  );
}
