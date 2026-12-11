import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { http } from "./api";

type Payment = { status: string; amountPaise: number; currency: string; orderId?: string; keyId?: string };
type CheckoutResult = { razorpay_order_id: string; razorpay_payment_id: string; razorpay_signature: string };
type CheckoutOptions = { key: string; order_id: string; amount: number; currency: string; name: string; description: string; handler: (r: CheckoutResult) => void; modal: { ondismiss: () => void } };
type Checkout = new (options: CheckoutOptions) => { open(): void };
const razorpay = () => (window as Window & { Razorpay?: Checkout }).Razorpay;
let loading: Promise<void> | undefined;
function loadCheckout() {
  if (razorpay()) return Promise.resolve();
  if (!loading) loading = new Promise<void>((resolve, reject) => {
    const script = document.createElement("script");
    script.src = "https://checkout.razorpay.com/v1/checkout.js";
    script.onload = () => resolve();
    script.onerror = () => { script.remove(); reject(new Error("Could not load secure checkout.")); };
    document.head.appendChild(script);
  }).catch(e => { loading = undefined; throw e; });
  return loading;
}
export function LessonPayment({ requestId, userId }: { requestId: string; userId: string }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const path = "/api/payments/lessons/" + requestId;
  const enabled = useQuery({ queryKey: ["payments-enabled", userId], queryFn: () => http<{enabled: boolean}>("/api/payments/enabled"), retry: false });
  const payment = useQuery({ queryKey: ["lesson-payment", userId, requestId], queryFn: () => http<Payment>(path), enabled: enabled.data?.enabled === true, retry: false, refetchInterval: 10000 });
  if (!enabled.data?.enabled) return null;
  if (payment.isError) return <small>Payment status unavailable. Refresh to retry.</small>;
  const p = payment.data;
  if (!p) return <small>Loading payment…</small>;
  async function pay() {
    setBusy(true); setError("");
    try {
      await loadCheckout();
      const order = await http<Payment>(path + "/order", { method: "POST" });
      await payment.refetch();
      if (order.status === "Paid") { setBusy(false); return; }
      if (order.status !== "Ready" || !order.orderId || !order.keyId) throw new Error("Order is awaiting reconciliation. Contact support before trying again.");
      const C = razorpay();
      if (!C) throw new Error("Checkout is unavailable.");
      new C({ key: order.keyId, order_id: order.orderId, amount: order.amountPaise, currency: order.currency,
        name: "After5Tutors", description: "One-hour home tuition (test payment)",
        handler: r => {
          void (async () => {
            try {
              await http<Payment>(path + "/verify", { method: "POST", body: JSON.stringify({orderId: r.razorpay_order_id, paymentId: r.razorpay_payment_id, signature: r.razorpay_signature}) });
            } catch { setError("Confirmation pending. Check payment status before retrying."); }
            finally { setBusy(false); await payment.refetch(); }
          })();
        },
        modal: { ondismiss: () => { setBusy(false); void payment.refetch(); } }
      }).open();
    } catch (e) { setError((e as Error).message); setBusy(false); }
  }
  return <div>
    <small>Test payment · One-hour lesson · ₹{(p.amountPaise / 100).toFixed(2)}</small>
    {p.status === "Paid" ? <span className="status accepted">Payment captured (test)</span> :
      p.status === "Creating" ? <small>Order pending reconciliation. Contact support.</small> :
      <button className="text-button" disabled={busy} onClick={() => void pay()}>{busy ? "Processing…" : "Pay securely (test)"}</button>}
    {error && <small role="alert">{error}</small>}
  </div>;
}
