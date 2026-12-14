import { Link } from "react-router-dom";

// Public merchant details supplied for Cashfree website verification.
const merchant = {
  legalName: "PATIL PRIYA",
  email: "psanny11@gmail.com",
  phone: "+91 9703363630",
  telephone: "+919703363630",
};

export function MerchantContact() {
  return (
    <address className="merchant-contact">
      <span>Legal merchant: <b>{merchant.legalName}</b></span>
      <a href={`mailto:${merchant.email}`}>{merchant.email}</a>
      <a href={`tel:${merchant.telephone}`}>{merchant.phone}</a>
      <span>Hyderabad, Telangana, India</span>
    </address>
  );
}

export function ContactPage() {
  return (
    <main className="container page merchant-page">
      <div className="eyebrow">AFTER5TUTORS</div>
      <h1>Contact us</h1>
      <p className="lead">For questions about finding a home tutor, lesson requests, tutor registration or payment-related support, contact After5Tutors.</p>
      <section className="form-panel" aria-label="Registered merchant contact details">
        <h2>Registered merchant details</h2>
        <MerchantContact />
      </section>
      <p className="merchant-page-links"><Link to="/tutors">Explore tutors and hourly rates</Link> · <Link to="/">Back to home</Link></p>
    </main>
  );
}
