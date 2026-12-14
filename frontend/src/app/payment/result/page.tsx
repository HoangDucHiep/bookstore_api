"use client";

import Link from "next/link";
import { Suspense, useEffect, useState } from "react";
import { useSearchParams } from "next/navigation";
import { api } from "@/lib/client";
import { Loading } from "@/components/Loading";
import { btn } from "@/components/buttons";

type Result = { signatureValid: boolean; success: boolean; txnRef: string | null; amount: number | null; message: string };

// ReturnUrl chỉ để hiển thị. Trạng thái đơn do IPN (server VNPay gọi backend) cập nhật, nên ở đây không đổi gì.
function PaymentResult() {
  const qs = useSearchParams().toString();
  const [result, setResult] = useState<Result | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    api<Result>(`payments/vnpay/return?${qs}`).then(setResult).catch(() => setFailed(true));
  }, [qs]);

  if (failed) return <p role="alert" className="text-sale">Không đọc được kết quả thanh toán. Hãy kiểm tra trong mục đơn hàng của bạn.</p>;
  if (!result) return <Loading text="Đang kiểm tra kết quả thanh toán..." />;

  return (
    <>
      <h1 className="text-4xl mb-4">{result.success ? "Thanh toán thành công" : "Thanh toán chưa hoàn tất"}</h1>
      <p>{result.signatureValid ? result.message : "Kết quả không hợp lệ."}</p>
      <p className="text-ink2 mt-2">Trạng thái đơn được cập nhật sau khi VNPay xác nhận; có thể mất vài giây.</p>
      <Link href="/orders" className={`${btn} mt-6`}>Xem đơn hàng của tôi</Link>
    </>
  );
}

export default function PaymentResultPage() {
  return (
    <div className="mx-auto max-w-xl px-6 py-12">
      <Suspense><PaymentResult /></Suspense>
    </div>
  );
}
