import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Capacitor } from "@capacitor/core";
import { http } from "./api";

type Payment = { status: string; amountPaise: number; currency: string; orderId?: string; paymentSessionId?: string };
type CashfreeSdk = { checkout(options: {paymentSessionId: string; redirectTarget: "_modal"}): Promise<{error?: {message?: string}; paymentDetails?: unknown}> };
type CashfreeFactory = (options: {mode: "sandbox"}) => CashfreeSdk;
const factory = () => (window as Window & {Cashfree?: CashfreeFactory}).Cashfree;
let loading: Promise<void> | undefined;
function loadCheckout() {
  if (factory()) return Promise.resolve();
  if (!loading) loading = new Promise<void>((resolve, reject) => {
    const script = document.createElement("script");
    script.src = "https://sdk.cashfree.com/js/v3/cashfree.js";
    script.onload = () => resolve();
    script.onerror = () => { script.remove(); reject(new Error("Could not load Cashfree checkout.")); };
    document.head.appendChild(script);
  }).catch(e => { loading = undefined; throw e; });
  return loading;
}
export function LessonPayment({ requestId, userId, profilePhone }: { requestId: string; userId: string; profilePhone?: string }) {
  const [busy, setBusy] = useState(false);
  const [phone, setPhone] = useState("");
  const [error, setError] = useState("");
  const path = "/api/payments/lessons/" + requestId;
  const native = Capacitor.isNativePlatform();
  const enabled = useQuery({ queryKey: ["payments-enabled", userId], queryFn: () => http<{enabled: boolean}>("/api/payments/enabled"), enabled: !native, retry: false });
  const payment = useQuery({ queryKey: ["lesson-payment", userId, requestId], queryFn: () => http<Payment>(path), enabled: !native && enabled.data?.enabled === true, retry: false, refetchInterval: 10000 });
  if (native || !enabled.data?.enabled) return null;
  if (payment.isError) return <small>Payment status unavailable. Refresh to retry.</small>;
  const p = payment.data;
  if (!p) return <small>Loading payment…</small>;
  async function verify() {
    const status = await http<Payment>(path + "/verify", {method: "POST"});
    await payment.refetch();
    if (status.status === "ReconciliationRequired") setError("Order requires support reconciliation. Do not make another payment.");
    else if (status.status !== "Paid") setError("Payment not confirmed. Check status again before paying.");
  }
  async function pay() {
    setBusy(true); setError("");
    try {
      await loadCheckout();
      const order = await http<Payment>(path + "/order", {method: "POST", body: JSON.stringify({phone: profilePhone || phone})});
      await payment.refetch();
      if (order.status === "Paid") return;
      if (order.status !== "Ready" || !order.paymentSessionId) throw new Error("Order requires reconciliation. Contact support before trying again.");
      const Cashfree = factory();
      if (!Cashfree) throw new Error("Cashfree checkout is unavailable.");
      const result = await Cashfree({mode: "sandbox"}).checkout({paymentSessionId: order.paymentSessionId, redirectTarget: "_modal"});
      // The browser result is not authoritative. Always ask the backend.
      if (result.error?.message) setError("Checkout did not complete. Checking payment status.");
      await verify();
    } catch (e) { setError((e as Error).message); }
    finally { setBusy(false); }
  }
  return <div>
    <small>Cashfree sandbox · One-hour lesson · ₹{(p.amountPaise / 100).toFixed(2)}</small>
    {p.status === "Paid" ? <span className="status accepted">Payment confirmed (test)</span> : <>
      {p.status === "Unpaid" && !profilePhone && <label>Checkout mobile number
        <input type="tel" inputMode="numeric" maxLength={10} value={phone} onChange={e => setPhone(e.target.value)} placeholder="10-digit mobile number" />
      </label>}
      <button className="text-button" disabled={busy || (p.status === "Unpaid" && !profilePhone && !/^[6-9][0-9]{9}$/.test(phone))} onClick={() => void pay()}>{busy ? "Processing…" : p.status === "Creating" ? "Recover order" : "Pay with Cashfree (test)"}</button>
      {p.status !== "Unpaid" && <button className="text-button" disabled={busy} onClick={async () => {
        setBusy(true); setError("");
        try { await verify(); } catch (e) { setError((e as Error).message); } finally { setBusy(false); }
      }}>Check payment status</button>}
      {error && <small role="alert">{error}</small>}
    </>}
  </div>;
}
