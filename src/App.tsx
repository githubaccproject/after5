import { ContactPage, MerchantContact } from "./MerchantContact";
import { AdminWorkspace } from "./AdminWorkspace";
import { AccountSignIn } from "./AccountSignIn";
import { clearNativeGoogleSession } from "./nativeGoogle";
import { GoogleSignIn } from "./GoogleSignIn";
import {
  createContext,
  useContext,
  useEffect,
  useState,
  type FormEvent,
  type ReactNode,
} from "react";
import {
  Link,
  NavLink,
  Route,
  Routes,
  useNavigate,
  useSearchParams,
} from "react-router-dom";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import * as Dialog from "@radix-ui/react-dialog";
import {
  BookOpen,
  CalendarDays,
  Check,
  CheckCircle2,
  ChevronDown,
  Clock3,
  GraduationCap,
  Heart,
  Home,
  MapPin,
  Menu,
  MessageCircle,
  Plus,
  Search,
  ShieldCheck,
  SlidersHorizontal,
  Sparkles,
  Star,
  Upload,
  Users,
  X,
  LogOut,
  Send,
  LayoutDashboard,
  Leaf,
  LockKeyhole,
} from "lucide-react";
import { api, isDemo, setToken } from "./api";
import { localities, subjects } from "./data";
import type { Child, LessonRequest, Role, Tutor, User } from "./types";
const Session = createContext<{
  user: User | null;
  login: (role?: Role) => void;
  toast: (text: string) => void;
}>({ user: null, login: () => {}, toast: () => {} });
const useSession = () => useContext(Session);
function Logo() {
  return (
    <Link to="/" className="logo" aria-label="After5 home">
      after
      <span>
        5<i />
      </span>
    </Link>
  );
}
function Button({
  children,
  onClick,
  secondary = false,
  type = "button",
  disabled = false,
  className = "",
}: {
  children: ReactNode;
  onClick?: () => void;
  secondary?: boolean;
  type?: "button" | "submit";
  disabled?: boolean;
  className?: string;
}) {
  return (
    <button
      type={type}
      onClick={onClick}
      disabled={disabled}
      className={`${secondary ? "button secondary" : "button"} ${className}`}
    >
      {children}
    </button>
  );
}
function Modal({
  open,
  onClose,
  title,
  description,
  children,
}: {
  open: boolean;
  onClose: () => void;
  title: string;
  description?: string;
  children: ReactNode;
}) {
  return (
    <Dialog.Root open={open} onOpenChange={(v) => !v && onClose()}>
      <Dialog.Portal>
        <Dialog.Overlay className="overlay" />
        <Dialog.Content className="modal">
          <Dialog.Title>{title}</Dialog.Title>
          <Dialog.Description>
            {description || "Complete the details below to continue."}
          </Dialog.Description>
          <Dialog.Close className="close" aria-label="Close dialog">
            <X size={20} />
          </Dialog.Close>
          {children}
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className="field">
      <span>{label}</span>
      {children}
    </label>
  );
}
function Empty({
  title,
  text,
  children,
}: {
  title: string;
  text: string;
  children?: ReactNode;
}) {
  return (
    <div className="empty">
      <BookOpen size={30} />
      <h3>{title}</h3>
      <p>{text}</p>
      {children}
    </div>
  );
}
function ErrorBox({ error }: { error: unknown }) {
  return error ? (
    <div role="alert" className="error">
      {error instanceof Error ? error.message : String(error)}
    </div>
  ) : null;
}
function Avatar({ tutor, large = false }: { tutor: Tutor; large?: boolean }) {
  return (
    <div className={`avatar ${tutor.color} ${large ? "large" : ""}`}>
      <span>{tutor.initials}</span>
      <svg viewBox="0 0 100 100" aria-hidden="true">
        <path
          d="M12 100C13 54 87 54 88 100"
          fill="currentColor"
          opacity=".22"
        />
        <circle cx="50" cy="35" r="20" fill="currentColor" opacity=".2" />
      </svg>
    </div>
  );
}
function HeroArt() {
  return (
    <div
      className="hero-art"
      aria-label="Illustration of one-to-one learning at home"
      role="img"
    >
      <div className="art-grid" />
      <div className="art-ring" />
      <div className="art-blob" />
      <div className="math-float">a² + b² = c²</div>
      <svg className="learning-art" viewBox="0 0 550 430" aria-hidden="true">
        <rect x="75" y="36" width="348" height="233" rx="32" fill="#c4d9bf" />
        <path d="M75 190 Q210 125 423 156 V269 H75Z" fill="#b6ceaf" />
        <rect x="110" y="66" width="108" height="115" rx="54" fill="#f4f2da" />
        <path d="M164 69V179M113 125H215" stroke="#c4d9bf" strokeWidth="7" />
        <path d="M396 72 Q426 23 445 31 Q457 58 409 88" fill="#315942" />
        <path d="M405 87Q453 65 458 90Q439 113 404 104" fill="#6e8c5c" />
        <path d="M407 76L399 180" stroke="#315942" strokeWidth="6" />
        <path d="M375 155H424L416 196H383Z" fill="#df8d66" />
        <path
          d="M123 311L113 414M430 311L445 414"
          stroke="#704938"
          strokeWidth="15"
          strokeLinecap="round"
        />
        <path
          d="M183 250L160 211Q151 182 164 156Q178 132 212 137Q246 142 259 167L273 250"
          fill="#174f43"
        />
        <path
          d="M166 188 Q128 186 130 133 Q129 83 169 78 Q212 75 218 126 L210 181"
          fill="#313d32"
        />
        <ellipse cx="177" cy="125" rx="27" ry="37" fill="#c98761" />
        <path
          d="M145 121Q141 80 174 81Q211 78 212 120Q183 114 170 92Q165 112 145 121"
          fill="#313d32"
        />
        <circle cx="184" cy="128" r="2.5" fill="#25362c" />
        <path
          d="M183 145Q189 148 193 143"
          fill="none"
          stroke="#75462f"
          strokeWidth="2.5"
          strokeLinecap="round"
        />
        <path d="M173 165L188 189L200 164" fill="#c98761" />
        <path
          d="M190 188Q209 192 223 226L279 248"
          stroke="#c98761"
          strokeWidth="19"
          fill="none"
          strokeLinecap="round"
        />
        <path
          d="M164 189L151 230L208 255"
          stroke="#c98761"
          strokeWidth="18"
          fill="none"
          strokeLinecap="round"
        />
        <path
          d="M305 253Q299 201 322 185Q342 176 368 185Q400 196 401 257"
          fill="#ffb562"
        />
        <ellipse cx="346" cy="154" rx="29" ry="34" fill="#bd8058" />
        <path
          d="M315 153Q307 112 340 112Q369 102 376 134L372 158L362 139Q332 147 324 132Z"
          fill="#354233"
        />
        <circle cx="334" cy="154" r="2.5" fill="#25362c" />
        <path
          d="M326 169Q332 174 340 170"
          stroke="#75462f"
          strokeWidth="2.5"
          fill="none"
          strokeLinecap="round"
        />
        <path
          d="M323 202L301 243L270 251"
          fill="none"
          stroke="#bd8058"
          strokeWidth="18"
          strokeLinecap="round"
        />
        <path
          d="M377 206L388 239L342 259"
          fill="none"
          stroke="#bd8058"
          strokeWidth="18"
          strokeLinecap="round"
        />
        <rect x="93" y="269" width="365" height="23" rx="11" fill="#d59061" />
        <rect x="112" y="292" width="327" height="20" rx="3" fill="#c17c52" />
        <path d="M238 256L271 238L313 253L282 270Z" fill="#fffdf1" />
        <path
          d="M271 238L282 270M253 250L266 246M257 256L270 252M286 249L297 253"
          stroke="#98ac91"
          strokeWidth="2"
        />
        <path
          d="M278 237L287 220"
          stroke="#315942"
          strokeWidth="4"
          strokeLinecap="round"
        />
        <rect x="132" y="252" width="63" height="13" rx="3" fill="#ee714d" />
        <rect x="138" y="239" width="53" height="12" rx="3" fill="#e6f49a" />
        <path d="M69 353H112L105 412H76Z" fill="#e08f69" />
        <path
          d="M91 358L92 300M92 330Q56 323 56 300Q89 299 92 330M93 318Q120 299 121 279Q92 285 93 318"
          fill="#496e49"
          stroke="#496e49"
          strokeWidth="3"
        />
      </svg>
      <div className="art-note">
        <span className="iconbox">
          <ShieldCheck size={23} />
        </span>
        <div>
          <strong>A tutor. A connection.</strong>
          <small>Learning that feels personal.</small>
        </div>
      </div>
      <div className="art-pill">
        <Sparkles size={16} /> Little wins. Big confidence.
      </div>
      <span className="art-star">✳</span>
    </div>
  );
}
function TutorCard({
  tutor,
  onSelect,
}: {
  tutor: Tutor;
  onSelect: (t: Tutor) => void;
}) {
  const [saved, setSaved] = useState(false);
  return (
    <article className="tutor-card">
      <div className={`card-top ${tutor.color}`}>
        <Avatar tutor={tutor} />
        <span className="subject-label">
          {tutor.subject === "Mathematics"
            ? "Maths specialist"
            : `${tutor.subject} specialist`}
        </span>
        <button
          className={`save ${saved ? "saved" : ""}`}
          onClick={() => setSaved(!saved)}
          aria-label={saved ? "Remove from shortlist" : "Shortlist tutor"}
          aria-pressed={saved}
        >
          <Heart size={18} fill={saved ? "currentColor" : "none"} />
        </button>
      </div>
      <div className="card-body">
        <div className="name-row">
          <h3>{tutor.name}</h3>
          <ShieldCheck size={18} />
        </div>
        <p className="qualification">{tutor.qualification}</p>
        <div className="tutor-meta">
          <span>
            <GraduationCap size={16} /> Grades {tutor.grades}
          </span>
          <span>
            <Clock3 size={15} /> {tutor.experience} years exp.
          </span>
        </div>
        <p className="location">
          <MapPin size={15} />
          {tutor.locality}, Hyderabad
        </p>
        <div className="card-bottom">
          <div>
            <strong>₹{tutor.hourlyRate}</strong>
            <small> / hour</small>
          </div>
          <button onClick={() => onSelect(tutor)}>View profile</button>
        </div>
      </div>
    </article>
  );
}
function Landing({ onSelect }: { onSelect: (t: Tutor) => void }) {
  const { login } = useSession();
  const navigate = useNavigate();
  const [area, setArea] = useState("All areas");
  const [subject, setSubject] = useState("Mathematics");
  const { data: tutors = [] } = useQuery({
    queryKey: ["tutors"],
    queryFn: api.tutors,
  });
  return (
    <>
      <section className="hero container">
        <div className="hero-copy">
          <div className="eyebrow">
            <span className="mini-pin">
              <MapPin size={13} />
            </span>{" "}
            HELLO, HYDERABAD{" "}
            <span className="new-pill">Now in your neighbourhood</span>
          </div>
          <h1>
            School’s out.
            <br />
            Their potential
            <br />
            is <em>just beginning.</em>
            <svg viewBox="0 0 400 18">
              <path
                d="M3 13Q170 -4 394 10"
                stroke="currentColor"
                strokeWidth="5"
                fill="none"
                strokeLinecap="round"
              />
            </svg>
          </h1>
          <p>
            Great tutors. Little breakthroughs. All at home.
            <br />
            Personalised after-school learning for your child,
            <br className="desktop-only" /> starting with Maths and growing with
            them.
          </p>
          <div className="hero-actions">
            <Link to="/tutors" className="button">
              Find your child’s tutor <Search size={17} />
            </Link>
            <button className="text-button" onClick={() => login("Tutor")}>
              I’m a tutor
            </button>
          </div>
          <div className="hero-benefits">
            <span>
              <CheckCircle2 size={16} /> One-to-one attention
            </span>
            <span>
              <CheckCircle2 size={16} /> At your doorstep
            </span>
          </div>
        </div>
        <HeroArt />
      </section>
      <section className="container search-wrap">
        <form
          className="search-panel"
          onSubmit={(e) => {
            e.preventDefault();
            navigate(
              `/tutors?subject=${encodeURIComponent(subject)}&area=${encodeURIComponent(area)}`,
            );
          }}
        >
          <div className="search-intro">
            <span className="search-icon">
              <Search size={23} />
            </span>
            <div>
              <strong>A great match starts here.</strong>
              <small>Find the right tutor for your little learner.</small>
            </div>
          </div>
          <label>
            <span>YOUR NEIGHBOURHOOD</span>
            <div>
              <MapPin size={17} />
              <select
                aria-label="Your neighbourhood"
                value={area}
                onChange={(e) => setArea(e.target.value)}
              >
                {localities.map((a) => (
                  <option key={a}>{a}</option>
                ))}
              </select>
              <ChevronDown size={14} />
            </div>
          </label>
          <label>
            <span>SUBJECT</span>
            <div>
              <BookOpen size={17} />
              <select
                aria-label="Subject"
                value={subject}
                onChange={(e) => setSubject(e.target.value)}
              >
                {subjects.map((s) => (
                  <option key={s}>{s}</option>
                ))}
              </select>
              <ChevronDown size={14} />
            </div>
          </label>
          <Button type="submit">Find a tutor</Button>
        </form>
      </section>
      <section className="trust-strip container">
        <span>LESS WORRY. MORE LEARNING.</span>
        <div>
          <ShieldCheck />
          Profiles reviewed before listing
        </div>
        <div>
          <Users />
          Learning at your child’s pace
        </div>
        <div>
          <Home />
          Your home. Their comfort zone.
        </div>
      </section>
      <section className="section container">
        <div className="section-heading">
          <div>
            <div className="eyebrow">GOOD TEACHERS. GREAT CONNECTIONS.</div>
            <h2>Their next favourite teacher.</h2>
            <p>
              Subject specialists who make “I don’t get it” become “I’ve got
              this.”
            </p>
          </div>
          <Link className="outline-link" to="/tutors">
            Explore all tutors
          </Link>
        </div>
        <div className="sample-note">
          {isDemo
            ? "Meet our sample tutors — illustrative profiles and fees."
            : "Find an approved tutor in your area."}
        </div>
        <div className="tutor-grid">
          {tutors.slice(0, 3).map((t) => (
            <TutorCard key={t.id} tutor={t} onSelect={onSelect} />
          ))}
        </div>
      </section>
      <section className="how-section" id="how-it-works">
        <div className="container">
          <div className="section-heading centered">
            <div>
              <div className="eyebrow">SMALL STEPS. A BRIGHTER START.</div>
              <h2>From hello to “aha!”</h2>
              <p>A little less searching. A lot more learning.</p>
            </div>
          </div>
          <div className="steps">
            <div>
              <span className="step-icon peach">
                <Search />
              </span>
              <h3>Find their person</h3>
              <p>
                Explore tutors by subject, grade and neighbourhood. Choose who
                feels right.
              </p>
            </div>
            <div>
              <span className="step-icon mint">
                <MessageCircle />
              </span>
              <h3>Say hello</h3>
              <p>
                Share what your child needs and request a time. Your tutor
                confirms the details.
              </p>
            </div>
            <div>
              <span className="step-icon yellow">
                <Leaf />
              </span>
              <h3>Watch confidence grow</h3>
              <p>
                One-to-one lessons, at home. A comfortable space to ask, try and
                discover.
              </p>
            </div>
          </div>
        </div>
      </section>
      <section className="container teacher-cta">
        <div>
          <span className="eyebrow">
            FOR THE TEACHERS WHO MAKE A DIFFERENCE
          </span>
          <h2>
            Your next “aha!” moment
            <br />
            is just around the corner.
          </h2>
          <p>Teach what you love. Connect with families near you.</p>
          <Button onClick={() => login("Tutor")}>
            Join as a tutor <GraduationCap size={18} />
          </Button>
        </div>
        <div className="cta-doodle">
          <BookOpen size={100} strokeWidth={1} />
          <span>
            teach.
            <br />
            <em>inspire.</em>
            <br />
            repeat.
          </span>
          <Sparkles size={36} />
        </div>
      </section>
      <section className="container faq">
        <h2>A few things you might wonder.</h2>
        {[
          [
            "Where is After5 available?",
            "We’re starting with Hyderabad, including Kondapur, Gachibowli, Nallagandla, Chandanagar and nearby neighbourhoods. Other cities can be added as the service grows.",
          ],
          [
            "Does tuition start only after 5 PM?",
            "No. After5 is our name, not a time restriction. You and your tutor can agree on any available slot.",
          ],
          [
            "How are tutors reviewed?",
            "The live service requires tutors to submit their teaching details, government identification and address proof for admin review before their profiles appear. This preview uses sample profiles only.",
          ],
          [
            "Is my lesson confirmed when I send a request?",
            "Your request stays pending until your tutor accepts it. You can message the tutor to discuss your child’s needs and schedule.",
          ],
        ].map(([q, a]) => (
          <details key={q}>
            <summary>
              {q}
              <Plus size={18} />
            </summary>
            <p>{a}</p>
          </details>
        ))}
      </section>
    </>
  );
}
function Tutors({ onSelect }: { onSelect: (t: Tutor) => void }) {
  const [params] = useSearchParams();
  const [subject, setSubject] = useState(
    params.get("subject") || "All subjects",
  );
  const [area, setArea] = useState(params.get("area") || "All areas");
  const [grade, setGrade] = useState("All grades");
  const [sort, setSort] = useState("recommended");
  const [query, setQuery] = useState("");
  const {
    data = [],
    isPending,
    error,
  } = useQuery({ queryKey: ["tutors"], queryFn: api.tutors });
  let filtered = data.filter(
    (t) =>
      (subject === "All subjects" || t.subjects.includes(subject)) &&
      (area === "All areas" || t.locality === area) &&
      (!query ||
        `${t.name} ${t.locality}`
          .toLowerCase()
          .includes(query.toLowerCase())) &&
      (grade === "All grades" ||
        (() => {
          const [min, max] = t.grades.split(/[–-]/).map(Number);
          return Number(grade) >= min && Number(grade) <= max;
        })()),
  );
  filtered = [...filtered].sort((a, b) =>
    sort === "price"
      ? a.hourlyRate - b.hourlyRate
      : sort === "experience"
        ? b.experience - a.experience
        : 0,
  );
  return (
    <main className="container page">
      <div className="eyebrow">
        <MapPin size={14} /> HYDERABAD · HOME TUITION
      </div>
      <h1>A great teacher changes everything.</h1>
      <p className="lead">
        Find someone who understands the way your child learns.
      </p>
      <div className="discovery-layout">
        <aside className="filters">
          <div className="filter-title">
            <h3>Find your fit</h3>
            <SlidersHorizontal size={18} />
          </div>
          <Field label="Search tutors">
            <div className="input-icon">
              <Search size={17} />
              <input
                value={query}
                onChange={(e) => setQuery(e.target.value)}
                placeholder="Name or neighbourhood"
              />
            </div>
          </Field>
          <Field label="Subject">
            <select
              value={subject}
              onChange={(e) => setSubject(e.target.value)}
            >
              {["All subjects", ...subjects].map((s) => (
                <option key={s}>{s}</option>
              ))}
            </select>
          </Field>
          <Field label="Neighbourhood">
            <select value={area} onChange={(e) => setArea(e.target.value)}>
              {localities.map((a) => (
                <option key={a}>{a}</option>
              ))}
            </select>
          </Field>
          <Field label="Child’s grade">
            <select value={grade} onChange={(e) => setGrade(e.target.value)}>
              <option>All grades</option>
              {Array.from({ length: 10 }, (_, i) => (
                <option key={i} value={i + 1}>
                  Grade {i + 1}
                </option>
              ))}
            </select>
          </Field>
          <button
            className="text-button"
            onClick={() => {
              setSubject("All subjects");
              setArea("All areas");
              setGrade("All grades");
              setQuery("");
            }}
          >
            Reset filters
          </button>
          <div className="filter-help">
            <ShieldCheck size={25} />
            <strong>Good learning starts with trust.</strong>
            <p>
              Tutor profiles appear after an admin review of their submitted
              details.
            </p>
          </div>
        </aside>
        <section>
          <div className="results-bar">
            <span>
              <strong>{filtered.length}</strong> tutors to discover{" "}
              {isDemo && <small> · sample profiles</small>}
            </span>
            <select
              aria-label="Sort tutors"
              value={sort}
              onChange={(e) => setSort(e.target.value)}
            >
              <option value="recommended">Recommended</option>
              <option value="price">Price: low to high</option>
              <option value="experience">Most experienced</option>
            </select>
          </div>
          <ErrorBox error={error} />
          {isPending ? (
            <p>Finding tutors…</p>
          ) : filtered.length ? (
            <div className="tutor-grid discovery-grid">
              {filtered.map((t) => (
                <TutorCard key={t.id} tutor={t} onSelect={onSelect} />
              ))}
            </div>
          ) : (
            <Empty
              title="No tutors match just yet"
              text="Try another subject, grade or nearby neighbourhood."
            />
          )}
        </section>
      </div>
    </main>
  );
}
function Login({
  role,
  open,
  onClose,
  onSuccess,
}: {
  role: Role;
  open: boolean;
  onClose: () => void;
  onSuccess: (u: User) => void;
}) {
  const [selected, setSelected] = useState<Role>(role);
  const [challenge, setChallenge] = useState("");
  const [devCode, setDevCode] = useState("");
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  useEffect(() => {
    setSelected(role);
    setChallenge("");
    setError(null);
  }, [role, open]);
  async function submit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const data = new FormData(e.currentTarget);
    setBusy(true);
    setError(null);
    try {
      if (!challenge) {
        const result = await api.requestOtp(
          `+91${String(data.get("phone")).replace(/\D/g, "")}`,
          selected,
          String(data.get("name")),
        );
        setChallenge(result.challengeId);
        setDevCode(result.developmentCode || "");
      } else {
        onSuccess(await api.verifyOtp(challenge, String(data.get("code"))));
        onClose();
      }
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  }
  return (
    <Modal
      open={open}
      onClose={onClose}
      title={
        selected === "Admin" ? "Administrator sign-in" : challenge
          ? "A quick hello. A secure start."
          : "Let’s start something bright."
      }
      description={
        selected === "Admin" ? "Use the Google account authorised by the After5 owner." : challenge
          ? "Enter the six-digit code to verify your mobile number."
          : "Find a tutor for yourself or someone you care about."
      }
    >
      {!isDemo ? <>
        {selected !== "Admin" && <div className="role-switch">
          {(["Parent", "Tutor"] as Role[]).map(r => <button type="button" key={r} className={selected === r ? "active" : ""} onClick={() => setSelected(r)}>{r === "Parent" ? "Learner" : "Tutor"}</button>)}
        </div>}
        {open && <><GoogleSignIn role={selected} onSuccess={u => { onSuccess(u); onClose(); }} />
          <AccountSignIn role={selected} onSuccess={u => { onSuccess(u); onClose(); }} /></>}
      </> : <form onSubmit={submit}>
        {!challenge ? (
          <>
            <div className="role-switch">
              {(
                ["Parent", "Tutor", ...(isDemo ? ["Admin"] : [])] as Role[]
              ).map((r) => (
                <button
                  type="button"
                  className={selected === r ? "active" : ""}
                  onClick={() => setSelected(r)}
                  key={r}
                >
                  {r === "Parent"
                    ? "I’m a learner"
                    : r === "Tutor"
                      ? "I’m a tutor"
                      : "Demo admin"}
                </button>
              ))}
            </div>
            <Field label="Your name">
              <input
                name="name"
                required
                maxLength={100}
                placeholder="What should we call you?"
              />
            </Field>
            <Field label="Mobile number">
              <div className="phone-input">
                <span>+91</span>
                <input
                  type="tel"
                  name="phone"
                  inputMode="numeric"
                  pattern="[6-9][0-9]{9}"
                  required
                  maxLength={10}
                  placeholder="10-digit mobile number"
                />
              </div>
            </Field>
          </>
        ) : (
          <>
            <Field label="Verification code">
              <input
                className="otp-input"
                name="code"
                inputMode="numeric"
                pattern="[0-9]{6}"
                maxLength={6}
                required
                autoComplete="one-time-code"
                autoFocus
                placeholder="000000"
              />
            </Field>
            {devCode && (
              <div className="notice">
                {isDemo
                  ? "Preview only. No SMS is sent."
                  : "Local development only."}{" "}
                Use code <strong>{devCode}</strong>. Use made-up details.
              </div>
            )}
          </>
        )}
        <ErrorBox error={error} />
        <Button type="submit" disabled={busy} className="full">
          {busy
            ? "Please wait…"
            : challenge
              ? "Verify & continue"
              : "Get verification code"}
        </Button>
        <p className="form-foot">
          <LockKeyhole size={13} />{" "}
          {isDemo
            ? "Preview accounts reset when the page reloads."
            : "Your number is used for secure account access."}
        </p>
        {challenge && (
          <button
            className="text-button"
            type="button"
            onClick={() => setChallenge("")}
          >
            Use a different number
          </button>
        )}
      </form>}
    </Modal>
  );
}
function ChildForm({ onSaved }: { onSaved: () => void }) {
  const [error, setError] = useState<unknown>();
  const [busy, setBusy] = useState(false);
  const queryClient = useQueryClient();
  return (
    <form
      onSubmit={async (e) => {
        e.preventDefault();
        setBusy(true);
        setError(null);
        const f = new FormData(e.currentTarget);
        try {
          await api.addChild(
            Object.fromEntries(f) as unknown as Omit<Child, "id">,
          );
          await queryClient.invalidateQueries({ queryKey: ["children"] });
          onSaved();
        } catch (e) {
          setError(e);
        } finally {
          setBusy(false);
        }
      }}
    >
      <Field label="Child’s first name">
        <input name="name" required maxLength={80} placeholder="e.g. Aarav" />
      </Field>
      <div className="form-row">
        <Field label="Grade">
          <select name="grade">
            {Array.from({ length: 10 }, (_, i) => (
              <option key={i} value={String(i + 1)}>
                Grade {i + 1}
              </option>
            ))}
          </select>
        </Field>
        <Field label="Board">
          <select name="board">
            <option>CBSE</option>
            <option>ICSE</option>
            <option>State Board</option>
            <option>IB</option>
            <option>IGCSE</option>
          </select>
        </Field>
      </div>
      <Field label="Subject">
        <select name="subject">
          {subjects.map((s) => (
            <option key={s}>{s}</option>
          ))}
        </select>
      </Field>
      <Field label="Hyderabad neighbourhood">
        <select name="locality">
          {localities.slice(1).map((a) => (
            <option key={a}>{a}</option>
          ))}
        </select>
      </Field>
      <Field label="Home address">
        <textarea
          name="address"
          required
          minLength={10}
          maxLength={500}
          placeholder="Flat / house, street, landmark and PIN code"
        />
      </Field>
      <p className="form-foot">
        Shared with your tutor only after they accept your lesson request.
      </p>
      <ErrorBox error={error} />
      <Button type="submit" className="full" disabled={busy}>
        {busy ? "Saving…" : "Save child’s details"}
      </Button>
    </form>
  );
}
function TutorProfile({
  tutor,
  onClose,
}: {
  tutor: Tutor | null;
  onClose: () => void;
}) {
  const { user, login, toast } = useSession();
  const [stage, setStage] = useState<"profile" | "child" | "request">(
    "profile",
  );
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>();
  const qc = useQueryClient();
  const { data: children = [] } = useQuery({
    queryKey: ["children"],
    queryFn: api.children,
    enabled: !!user && user.role === "Parent",
  });
  useEffect(() => {
    setStage("profile");
    setError(null);
  }, [tutor]);
  if (!tutor) return null;
  function request() {
    if (!user) {
      login("Parent");
      return;
    }
    if (user.role !== "Parent") {
      toast("Switch to a parent account to request a lesson.");
      return;
    }
    setStage(children.length ? "request" : "child");
  }
  return (
    <Modal
      open={!!tutor}
      onClose={onClose}
      title={
        stage === "child"
          ? "Tell us about your learner"
          : stage === "request"
            ? "Make the first connection"
            : tutor.name
      }
      description={
        stage === "profile"
          ? `${tutor.subject} specialist · ${tutor.locality}, Hyderabad`
          : "A few details help your tutor prepare."
      }
    >
      {stage === "profile" ? (
        <>
          <div className="profile-intro">
            <Avatar tutor={tutor} large />
            <div>
              <span className="badge">
                <ShieldCheck size={14} />
                {isDemo ? "Sample profile" : "Profile reviewed"}
              </span>
              <h3>{tutor.qualification}</h3>
              <p>{tutor.experience} years of teaching experience</p>
            </div>
          </div>
          <p className="profile-bio">{tutor.bio}</p>
          <div className="profile-facts">
            <div>
              <BookOpen />
              Subjects<strong>{tutor.subjects.join(", ")}</strong>
            </div>
            <div>
              <GraduationCap />
              Grades<strong>{tutor.grades}</strong>
            </div>
            <div>
              <Clock3 />
              Availability<strong>{tutor.availability}</strong>
            </div>
            <div>
              <MessageCircle />
              Languages<strong>{tutor.languages.join(", ")}</strong>
            </div>
          </div>
          <div className="price-row">
            <span>
              <strong>₹{tutor.hourlyRate}</strong> / hour
            </span>
            <small>Discuss frequency with your tutor</small>
          </div>
          <Button onClick={request} className="full">
            Request a lesson <CalendarDays size={17} />
          </Button>
        </>
      ) : stage === "child" ? (
        <ChildForm onSaved={() => setStage("request")} />
      ) : (
        <form
          onSubmit={async (e) => {
            e.preventDefault();
            const f = new FormData(e.currentTarget);
            setBusy(true);
            setError(null);
            try {
              await api.requestLesson({
                tutorId: tutor.id,
                childId: String(f.get("childId")),
                slot: new Date(String(f.get("slot"))).toISOString(),
                message: String(f.get("message")),
              });
              await qc.invalidateQueries({ queryKey: ["requests"] });
              toast("Request sent. Your tutor will need to confirm.");
              onClose();
            } catch (e) {
              setError(e);
            } finally {
              setBusy(false);
            }
          }}
        >
          <Field label="Choose your child">
            <select name="childId" required>
              {children.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name} · Grade {c.grade}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Preferred first lesson">
            <input
              type="datetime-local"
              name="slot"
              required
              min={new Date(Date.now() + 3600000).toISOString().slice(0, 16)}
            />
          </Field>
          <Field label="A message for your tutor">
            <textarea
              name="message"
              required
              maxLength={2000}
              placeholder="Tell them what your child needs help with…"
            />
          </Field>
          <div className="notice">
            <Clock3 size={18} /> Your lesson stays pending until the tutor
            accepts. Sending a request does not make a payment.
          </div>
          <ErrorBox error={error} />
          <Button type="submit" className="full" disabled={busy}>
            {busy ? "Sending…" : "Send lesson request"}
          </Button>
        </form>
      )}
    </Modal>
  );
}
function Dashboard() {
  const { user, login, toast } = useSession();
  const [addChild, setAddChild] = useState(false);
  const qc = useQueryClient();
  const { data: children = [], error: childError } = useQuery({
    queryKey: ["children"],
    queryFn: api.children,
    enabled: user?.role === "Parent",
  });
  const { data: requests = [], error } = useQuery({
    queryKey: ["requests"],
    queryFn: api.requests,
    enabled: !!user,
  });
  if (!user)
    return (
      <main className="container page">
        <Empty
          title="Your learning journey lives here"
          text="Sign in to enroll your child and manage lesson requests."
        >
          <Button onClick={() => login()}>Sign in</Button>
        </Empty>
      </main>
    );
  const pending = requests.filter((r) => r.status === "Pending");
  return (
    <main className="container page">
      <div className="eyebrow">YOUR AFTER5 SPACE</div>
      <div className="section-heading">
        <div>
          <h1>
            Hello, {user.name.split(" ")[0]}{" "}
            <span className="greeting-sun">✳</span>
          </h1>
          <p className="lead">
            {user.role === "Tutor"
              ? "Make room for someone’s next breakthrough."
              : "Little steps today. A more confident tomorrow."}
          </p>
        </div>
        {user.role === "Parent" ? (
          <Button onClick={() => setAddChild(true)}>
            <Plus size={17} /> Enroll a child
          </Button>
        ) : (
          <Link to="/teach" className="button secondary">
            My tutor profile
          </Link>
        )}
      </div>
      <div className="stats-row">
        <div>
          <span className="stat-icon mint">
            <Users />
          </span>
          <small>
            {user.role === "Parent" ? "Your learners" : "Lesson requests"}
          </small>
          <strong>
            {user.role === "Parent" ? children.length : requests.length}
          </strong>
        </div>
        <div>
          <span className="stat-icon peach">
            <Clock3 />
          </span>
          <small>Awaiting confirmation</small>
          <strong>{pending.length}</strong>
        </div>
        <div>
          <span className="stat-icon yellow">
            <CalendarDays />
          </span>
          <small>Confirmed lessons</small>
          <strong>
            {requests.filter((r) => r.status === "Accepted").length}
          </strong>
        </div>
      </div>
      {user.role === "Parent" && (
        <section className="dashboard-section">
          <h2>Your little learners</h2>
          <ErrorBox error={childError} />
          {children.length ? (
            <div className="children-grid">
              {children.map((c) => (
                <div className="child-card" key={c.id}>
                  <span>{c.name[0]}</span>
                  <div>
                    <h3>{c.name}</h3>
                    <p>
                      Grade {c.grade} · {c.board}
                    </p>
                    <small>
                      {c.subject} · {c.locality}
                    </small>
                  </div>
                </div>
              ))}
            </div>
          ) : (
            <Empty
              title="Let’s meet your learner"
              text="Add your child’s grade, subject and neighbourhood to get started."
            >
              <Button secondary onClick={() => setAddChild(true)}>
                Enroll a child
              </Button>
            </Empty>
          )}
        </section>
      )}
      <section className="dashboard-section">
        <div className="section-heading">
          <h2>Lesson requests</h2>
          <Link className="text-button" to="/tutors">
            Find a tutor
          </Link>
        </div>
        <ErrorBox error={error} />
        {requests.length ? (
          <div className="request-list">
            {requests.map((r) => (
              <RequestCard
                key={r.id}
                request={r}
                onChange={async (status) => {
                  try {
                    await api.updateRequest(r.id, status);
                    await qc.invalidateQueries({ queryKey: ["requests"] });
                    toast(`Request ${status.toLowerCase()}.`);
                  } catch (e) {
                    toast((e as Error).message);
                  }
                }}
              />
            ))}
          </div>
        ) : (
          <Empty
            title="Your next chapter is waiting"
            text="Find a tutor and send a lesson request. You’ll see updates here."
          />
        )}
      </section>
      <Modal
        open={addChild}
        onClose={() => setAddChild(false)}
        title="Enroll your child"
        description="Help us understand their learning needs."
      >
        <ChildForm
          onSaved={() => {
            setAddChild(false);
            toast("Your child’s details are saved.");
          }}
        />
      </Modal>
    </main>
  );
}
function RequestCard({
  request: r,
  onChange,
}: {
  request: LessonRequest;
  onChange: (status: LessonRequest["status"]) => Promise<void>;
}) {
  const { user, toast } = useSession();
  const [busy, setBusy] = useState(false);
  const [address, setAddress] = useState("");
  async function update(status: LessonRequest["status"]) {
    setBusy(true);
    try {
      await onChange(status);
    } finally {
      setBusy(false);
    }
  }
  return (
    <article className="request-card">
      <div className="request-symbol">
        <CalendarDays />
      </div>
      <div className="request-info">
        <h3>
          {r.childName} <span>with {r.tutorName}</span>
        </h3>
        <p>
          {new Date(r.slot).toLocaleString("en-IN", {
            dateStyle: "medium",
            timeStyle: "short",
          })}
        </p>
        <small>{r.message}</small>
        {address && (
          <p className="lesson-address">
            <MapPin size={16} /> {address}
          </p>
        )}
      </div>
      <div className="request-actions">
        <span className={`status ${r.status.toLowerCase()}`}>{r.status}</span>
        {r.status === "Accepted" && user?.role === "Tutor" && (
          <button
            className="text-button"
            onClick={async () => {
              try {
                const value = await api.requestAddress(r.id);
                setAddress(
                  `${value.address}, ${value.locality}, ${value.city}`,
                );
              } catch (e) {
                toast((e as Error).message);
              }
            }}
          >
            <MapPin size={16} />
            View home address
          </button>
        )}
        <Link to={`/messages?request=${r.id}`} className="text-button">
          <MessageCircle size={16} />
          Message
        </Link>
        {r.status === "Pending" && user?.role === "Tutor" ? (
          <div className="inline-actions">
            <Button disabled={busy} onClick={() => update("Accepted")}>
              Accept
            </Button>
            <Button
              secondary
              disabled={busy}
              onClick={() => update("Declined")}
            >
              Decline
            </Button>
          </div>
        ) : r.status === "Pending" && user?.role === "Parent" ? (
          <button
            className="text-button"
            disabled={busy}
            onClick={() => update("Cancelled")}
          >
            Cancel request
          </button>
        ) : null}
      </div>
    </article>
  );
}
function Messages() {
  const { user, login, toast } = useSession();
  const [params] = useSearchParams();
  const [selected, setSelected] = useState(params.get("request") || "");
  const [busy, setBusy] = useState(false);
  const qc = useQueryClient();
  const { data: requests = [], error } = useQuery({
    queryKey: ["requests"],
    queryFn: api.requests,
    enabled: !!user,
  });
  const active = selected || requests[0]?.id;
  const { data: messages = [], error: messageError } = useQuery({
    queryKey: ["messages", active],
    queryFn: () => api.messages(active),
    enabled: !!active && !!user,
    refetchInterval: isDemo ? false : 8000,
  });
  if (!user)
    return (
      <main className="container page">
        <Empty
          title="A conversation starts with hello"
          text="Sign in to message your tutor."
        >
          <Button onClick={() => login()}>Sign in</Button>
        </Empty>
      </main>
    );
  return (
    <main className="container page">
      <div className="eyebrow">GOOD COMMUNICATION. BETTER LEARNING.</div>
      <h1>Your conversations</h1>
      <p className="lead">
        Keep lesson details and learning goals in one place.
      </p>
      <ErrorBox error={error} />
      {!requests.length ? (
        <Empty
          title="No conversations yet"
          text="Send a lesson request to start a conversation with a tutor."
        >
          <Link to="/tutors" className="button">
            Explore tutors
          </Link>
        </Empty>
      ) : (
        <div className="messenger">
          <aside>
            {requests.map((r) => (
              <button
                className={active === r.id ? "selected" : ""}
                key={r.id}
                onClick={() => setSelected(r.id)}
              >
                <span className="message-avatar">{r.tutorName[0]}</span>
                <div>
                  <strong>
                    {user.role === "Tutor" ? r.childName : r.tutorName}
                  </strong>
                  <small>
                    {r.childName} · {r.status}
                  </small>
                </div>
              </button>
            ))}
          </aside>
          <section>
            <header>
              <MessageCircle size={20} />
              <strong>
                {requests.find((r) => r.id === active)?.tutorName}
              </strong>
              <small>Lesson conversation</small>
            </header>
            <div className="message-scroll">
              <div className="chat-safety">
                <ShieldCheck size={14} /> Keep conversations about your child’s
                learning. ID documents stay private.
              </div>
              <ErrorBox error={messageError} />
              {messages.length ? (
                messages.map((m) => (
                  <div
                    key={m.id}
                    className={`bubble ${m.senderId === user.id ? "own" : ""}`}
                  >
                    <small>{m.senderName}</small>
                    <p>{m.body}</p>
                    <time>
                      {new Date(m.createdAt).toLocaleTimeString("en-IN", {
                        hour: "2-digit",
                        minute: "2-digit",
                      })}
                    </time>
                  </div>
                ))
              ) : (
                <p className="muted">Say hello and discuss the first lesson.</p>
              )}
            </div>
            <form
              className="composer"
              onSubmit={async (e) => {
                e.preventDefault();
                const form = e.currentTarget;
                const body = String(new FormData(form).get("body")).trim();
                if (!body) return;
                setBusy(true);
                try {
                  await api.sendMessage(active, body);
                  await qc.invalidateQueries({
                    queryKey: ["messages", active],
                  });
                  form.reset();
                } catch (e) {
                  toast((e as Error).message);
                } finally {
                  setBusy(false);
                }
              }}
            >
              <input
                name="body"
                required
                maxLength={2000}
                placeholder="Write a message…"
                aria-label="Message"
              />
              <button aria-label="Send message" disabled={busy}>
                <Send size={19} />
              </button>
            </form>
          </section>
        </div>
      )}
    </main>
  );
}
function Teach() {
  const { user, login, toast } = useSession();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>();
  const [files, setFiles] = useState<{ id?: File; address?: File }>({});
  const qc = useQueryClient();
  const { data: application } = useQuery({
    queryKey: ["application"],
    queryFn: api.application,
    enabled: user?.role === "Tutor",
  });
  if (user?.role !== "Tutor")
    return (
      <main className="container page">
        <div className="teacher-welcome">
          <div className="eyebrow">TEACH WHAT YOU LOVE</div>
          <h1>
            A great teacher.
            <br />A lasting difference.
          </h1>
          <p className="lead">
            Connect with families in Hyderabad. Build your profile, choose your
            subjects and teach in your neighbourhood.
          </p>
          <div className="welcome-points">
            <p>
              <CheckCircle2 /> A profile that puts your expertise first
            </p>
            <p>
              <CheckCircle2 /> Lesson requests from local parents
            </p>
            <p>
              <CheckCircle2 /> Private identity and address review
            </p>
          </div>
          <Button onClick={() => login("Tutor")}>
            Create your tutor profile
          </Button>
        </div>
      </main>
    );
  return (
    <main className="container page narrow">
      <div className="eyebrow">WELCOME TO YOUR NEXT CHAPTER</div>
      <h1>Let your teaching shine.</h1>
      <p className="lead">
        Families see your profile after an admin reviews your details.
      </p>
      {application && (
        <div className="notice">
          <ShieldCheck size={21} />
          <span>
            Application status: <strong>{application.status}</strong>.{" "}
            {application.status === "Approved"
              ? "Editing your profile submits it for a fresh review."
              : "You can update your details below."}
          </span>
        </div>
      )}
      <div className="onboarding-steps">
        <span className="done">
          <Check size={15} /> Mobile verified
        </span>
        <span className="current">Teaching profile</span>
        <span>Admin review</span>
      </div>
      <form
        className="form-panel"
        key={application?.id || "new"}
        onSubmit={async (e) => {
          e.preventDefault();
          const f = new FormData(e.currentTarget);
          setBusy(true);
          setError(null);
          try {
            const value = {
              name: String(f.get("name")),
              subjects: String(f.get("subjects")),
              grades: String(f.get("grades")),
              locality: String(f.get("locality")),
              address: String(f.get("address")),
              qualification: String(f.get("qualification")),
              experience: Number(f.get("experience")),
              hourlyRate: Number(f.get("hourlyRate")),
              languages: String(f.get("languages")),
              availability: String(f.get("availability")),
            };
            await api.submitApplication(value);
            if (!isDemo) {
              if (files.id)
                await api.uploadDocument(
                  files.id,
                  "GovernmentId",
                  String(f.get("idNumber")),
                );
              if (files.address)
                await api.uploadDocument(files.address, "AddressProof", "");
            }
            await qc.invalidateQueries({ queryKey: ["application"] });
            await qc.invalidateQueries({ queryKey: ["applications"] });
            toast(
              isDemo
                ? "Sample application saved. Document uploads are disabled in preview."
                : "Profile submitted. Admin review begins after document scanning.",
            );
          } catch (e) {
            setError(e);
          } finally {
            setBusy(false);
          }
        }}
      >
        <h2>Your teaching story</h2>
        <div className="form-row">
          <Field label="Full name">
            <input
              name="name"
              required
              maxLength={100}
              defaultValue={application?.name || user.name}
            />
          </Field>
          <Field label="Qualification">
            <input
              name="qualification"
              required
              maxLength={150}
              defaultValue={application?.qualification}
              placeholder="e.g. M.Sc. Mathematics, B.Ed."
            />
          </Field>
        </div>
        <div className="form-row">
          <Field label="Specialist subjects">
            <select name="subjects" defaultValue={application?.subjects}>
              {subjects.map((s) => (
                <option key={s}>{s}</option>
              ))}
            </select>
          </Field>
          <Field label="Grades you teach">
            <select name="grades" defaultValue={application?.grades}>
              <option>1–5</option>
              <option>1–8</option>
              <option>6–10</option>
            </select>
          </Field>
        </div>
        <div className="form-row">
          <Field label="Experience (years)">
            <input
              name="experience"
              type="number"
              min="0"
              max="60"
              required
              defaultValue={application?.experience || 0}
            />
          </Field>
          <Field label="Fee per hour (₹)">
            <input
              name="hourlyRate"
              type="number"
              min="100"
              max="10000"
              required
              defaultValue={application?.hourlyRate || 400}
            />
          </Field>
        </div>
        <Field label="Teaching languages">
          <input
            name="languages"
            required
            maxLength={100}
            defaultValue={application?.languages}
            placeholder="English, Telugu, Hindi"
          />
        </Field>
        <Field label="Availability">
          <input
            name="availability"
            required
            maxLength={200}
            defaultValue={application?.availability}
            placeholder="e.g. Mon–Fri, 4–8 PM"
          />
        </Field>
        <h2>Your neighbourhood</h2>
        <Field label="Service area · Hyderabad">
          <select name="locality" defaultValue={application?.locality}>
            {localities.slice(1).map((a) => (
              <option key={a}>{a}</option>
            ))}
          </select>
        </Field>
        <Field label="Current residential address">
          <textarea
            name="address"
            required
            minLength={10}
            maxLength={500}
            defaultValue={application?.address}
            placeholder="Flat / house, street, locality and PIN code"
          />
        </Field>
        <h2>A little trust goes a long way.</h2>
        <p className="muted">
          Identity and address documents are private. They never appear on your
          public profile.
        </p>
        {isDemo ? (
          <div className="notice">
            <LockKeyhole size={20} />
            Preview mode: use fictional details. Personal ID numbers and
            document uploads are disabled.
          </div>
        ) : (
          <>
            <Field label="Government ID type and number">
              <input
                name="idNumber"
                required
                maxLength={100}
                placeholder="e.g. Driving licence / Passport / Voter ID"
              />
            </Field>
            <div className="form-row">
              <Field label="Government ID document">
                <label className="upload">
                  <Upload />
                  <span>{files.id?.name || "Choose ID document"}</span>
                  <small>PDF, JPEG or PNG · up to 5 MB</small>
                  <input
                    type="file"
                    required={
                      !application?.documents.some(
                        (d) => d.kind === "GovernmentId",
                      )
                    }
                    accept=".pdf,.jpg,.jpeg,.png"
                    onChange={(e) =>
                      setFiles({ ...files, id: e.target.files?.[0] })
                    }
                  />
                </label>
              </Field>
              <Field label="Address proof / utility bill">
                <label className="upload">
                  <Upload />
                  <span>{files.address?.name || "Choose address proof"}</span>
                  <small>PDF, JPEG or PNG · up to 5 MB</small>
                  <input
                    type="file"
                    required={
                      !application?.documents.some(
                        (d) => d.kind === "AddressProof",
                      )
                    }
                    accept=".pdf,.jpg,.jpeg,.png"
                    onChange={(e) =>
                      setFiles({ ...files, address: e.target.files?.[0] })
                    }
                  />
                </label>
              </Field>
            </div>
          </>
        )}
        <label className="consent">
          <input required type="checkbox" /> I confirm that my details are
          accurate and consent to a private review of my submitted documents.
        </label>
        <ErrorBox error={error} />
        <Button type="submit" disabled={busy}>
          {busy ? "Submitting…" : "Submit for review"} <ShieldCheck size={18} />
        </Button>
      </form>
    </main>
  );
}
function Admin() {
  const { user } = useSession();
  return user?.role === "Admin" && !isDemo ? <AdminWorkspace reviews={<TutorReview />} /> : <TutorReview />;
}
function TutorReview() {
  const { user, login, toast } = useSession();
  const qc = useQueryClient();
  const [busy, setBusy] = useState("");
  const [reasons, setReasons] = useState<Record<string,string>>({});
  const { data: applications = [], error } = useQuery({
    queryKey: ["applications"],
    queryFn: api.applications,
    enabled: user?.role === "Admin",
  });
  if (user?.role !== "Admin")
    return (
      <main className="container page">
        <Empty
          title="Admin workspace"
          text={
            isDemo
              ? "Use the Demo admin role to explore the review workflow."
              : "Sign in with your administrator account."
          }
        >
          <Button onClick={() => login("Admin")}>Sign in</Button>
        </Empty>
      </main>
    );
  return (
    <main className="container page">
      <div className="eyebrow">AFTER5 OPERATIONS</div>
      <h1>Tutor verification</h1>
      <p className="lead">
        Review teaching details and documents before publishing a profile.
      </p>
      <ErrorBox error={error} />
      {!applications.length ? (
        <Empty
          title="All clear for now"
          text="Submitted tutor applications will appear here. In preview, register as a tutor first and submit a sample application."
        />
      ) : (
        <div className="application-list">
          {applications.map((a) => (
            <article key={a.id} className="form-panel">
              <div className="section-heading">
                <div>
                  <h2>{a.name}</h2>
                  <p>
                    {a.subjects} · Grades {a.grades} · {a.locality}
                  </p>
                </div>
                <span className="status pending">{a.status}</span>
              </div>
              <p>
                {a.qualification} · {a.experience} years · ₹{a.hourlyRate}/hour
              </p>
              <p>{a.address}</p>
              <div className="document-list">
                {a.documents.length ? (
                  a.documents.map((d) => (
                    <button
                      key={d.id}
                      className="button secondary"
                      onClick={async () => {
                        try {
                          const result = await api.documentUrl(d.id);
                          window.open(
                            result.url,
                            "_blank",
                            "noopener,noreferrer",
                          );
                        } catch (e) {
                          toast((e as Error).message);
                        }
                      }}
                    >
                      {d.kind} · {d.status}
                    </button>
                  ))
                ) : (
                  <p className="muted">
                    {isDemo
                      ? "Sample application · no real documents uploaded."
                      : "Documents required before approval."}
                  </p>
                )}
              </div>
              <label>Review reason<input maxLength={500} value={reasons[a.id] || ""} onChange={e => setReasons(r => ({...r,[a.id]:e.target.value}))} placeholder="Explain your review decision" /></label>
              <div className="inline-actions">
                {["Approved", "Rejected"].map((status) => (
                  <Button
                    key={status}
                    disabled={!!busy}
                    secondary={status === "Rejected"}
                    onClick={async () => {
                      setBusy(a.id);
                      try {
                        if (!reasons[a.id]?.trim()) throw new Error("Enter a review reason.");
                        await api.reviewApplication(a.id, status, reasons[a.id]);
                        await qc.invalidateQueries({
                          queryKey: ["applications"],
                        });
                        await qc.invalidateQueries({ queryKey: ["tutors"] });
                        toast(`Application ${status.toLowerCase()}.`);
                      } catch (e) {
                        toast((e as Error).message);
                      } finally {
                        setBusy("");
                      }
                    }}
                  >
                    {status === "Approved"
                      ? "Approve profile"
                      : "Reject application"}
                  </Button>
                ))}
              </div>
            </article>
          ))}
        </div>
      )}
    </main>
  );
}
export default function App() {
  const [user, setUser] = useState<User | null>(null);
  const [loginOpen, setLoginOpen] = useState(false);
  const [loginRole, setLoginRole] = useState<Role>("Parent");
  const [selectedTutor, setSelectedTutor] = useState<Tutor | null>(null);
  const [toastText, setToastText] = useState("");
  const [mobileMenu, setMobileMenu] = useState(false);
  const navigate = useNavigate();
  const qc = useQueryClient();
  useEffect(() => { const expire = () => { setUser(null); setToken(); qc.clear(); setToastText("Your session ended. Please sign in again."); }; window.addEventListener("after5-session-expired", expire); return () => window.removeEventListener("after5-session-expired", expire); }, [qc]);
  function login(role: Role = "Parent") {
    setLoginRole(role);
    setLoginOpen(true);
  }
  useEffect(() => {
    if (toastText) {
      const t = setTimeout(() => setToastText(""), 5000);
      return () => clearTimeout(t);
    }
  }, [toastText]);
  return (
    <Session.Provider value={{ user, login, toast: setToastText }}>
      {isDemo && (
        <div className="preview-bar">
          <span>INTERACTIVE PREVIEW</span> Sample profiles & demo accounts. No
          real SMS, bookings or document uploads.
        </div>
      )}
      <header className="site-header">
        <div className="container nav">
          <Logo />
          <nav
            className={mobileMenu ? "mobile-open" : ""}
            onClick={() => setMobileMenu(false)}
          >
            <NavLink to="/tutors">Find a tutor</NavLink>
            <a href="/#how-it-works">How it works</a>
            <NavLink to="/teach">Become a tutor</NavLink>
            {user && <NavLink to="/dashboard">My space</NavLink>}
            {user && <NavLink to="/messages">Messages</NavLink>}
            {user?.role === "Admin" && <NavLink to="/admin">Admin</NavLink>}
          </nav>
          <div className="nav-actions">
            <span className="city-pill">
              <MapPin size={14} /> Hyderabad
            </span>
            {user ? (
              <button
                className="account-button"
                onClick={() => {
                  setUser(null);
                  setToken();
                  void clearNativeGoogleSession();
                  qc.clear();
                  navigate("/");
                  setToastText("You’ve signed out.");
                }}
                aria-label="Sign out"
              >
                <span>{user.name[0]}</span>
                <LogOut size={17} />
              </button>
            ) : (
              <Button secondary onClick={() => login()}>
                Log in / Sign up
              </Button>
            )}
            <button
              className="mobile-toggle"
              aria-label="Open menu"
              onClick={() => setMobileMenu(!mobileMenu)}
            >
              {mobileMenu ? <X /> : <Menu />}
            </button>
          </div>
        </div>
      </header>
      <Routes>
        <Route path="/" element={<Landing onSelect={setSelectedTutor} />} />
        <Route
          path="/tutors"
          element={<Tutors onSelect={setSelectedTutor} />}
        />
        <Route path="/dashboard" element={<Dashboard />} />
        <Route path="/messages" element={<Messages />} />
        <Route path="/teach" element={<Teach />} />
        <Route path="/contact" element={<ContactPage />} />
        <Route path="/admin" element={<Admin />} />
        <Route
          path="*"
          element={
            <main className="container page">
              <Empty
                title="This page has wandered off"
                text="Let’s take you back to the start."
              >
                <Link to="/" className="button">
                  Go home
                </Link>
              </Empty>
            </main>
          }
        />
      </Routes>
      <footer>
        <div className="container footer-top">
          <div>
            <Logo />
            <p>
              A little help today.
              <br />A brighter tomorrow.
            </p>
            <div className="footer-merchant">
              <strong>Contact After5Tutors</strong>
              <MerchantContact />
            </div>
          </div>
          <div>
            <strong>Made for little breakthroughs.</strong>
            <p>
              Home tuition in Hyderabad.
              <br />
              More neighbourhoods. More cities. Soon.
            </p>
          </div>
          <div>
            <Link to="/tutors">Find a tutor</Link>
            <Link to="/teach">Become a tutor</Link>
            <Link to="/dashboard">My learning space</Link>
            <Link to="/contact">Contact us</Link>
          </div>
        </div>
        <div className="container footer-bottom">
          <span>
            © {new Date().getFullYear()} After5. Learning comes home.
          </span>
          <span>
            Maths & more <span className="footer-spark">✳</span> Made for
            growing minds
          </span>
        </div>
      </footer>
      {user && (
        <div className="mobile-bottom">
          <NavLink to="/">
            <Home size={19} />
            Home
          </NavLink>
          <NavLink to="/tutors">
            <Search size={19} />
            Tutors
          </NavLink>
          <NavLink to="/messages">
            <MessageCircle size={19} />
            Messages
          </NavLink>
          <NavLink to="/dashboard">
            <LayoutDashboard size={19} />
            My space
          </NavLink>
        </div>
      )}
      <Login
        role={loginRole}
        open={loginOpen}
        onClose={() => setLoginOpen(false)}
        onSuccess={(u) => {
          setUser(u);
          qc.clear();
          setToastText(`Welcome to After5, ${u.name.split(" ")[0]}.`);
          if (!selectedTutor)
            navigate(
              u.role === "Admin"
                ? "/admin"
                : u.role === "Tutor"
                  ? "/teach"
                  : "/dashboard",
            );
        }}
      />
      <TutorProfile
        tutor={selectedTutor}
        onClose={() => setSelectedTutor(null)}
      />
      {toastText && (
        <div role="status" className="toast">
          <CheckCircle2 size={20} />
          {toastText}
          <button
            onClick={() => setToastText("")}
            aria-label="Dismiss notification"
          >
            <X size={16} />
          </button>
        </div>
      )}
    </Session.Provider>
  );
}
