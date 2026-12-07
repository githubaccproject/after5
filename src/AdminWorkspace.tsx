import { useState, type ReactNode } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { http } from "./api";

type Person = {id:string;name:string;email?:string;phone?:string;role:string;isSuspended:boolean;version:number};
type RequestRow = {id:string;learner:string;tutor:string;slot:string;status:string};
type Activity = {id:string;actor:string;action:string;entityId:string;details:string;createdAt:string};
type Page<T> = {items:T[];total:number;page:number};
type Catalog = {subjects:string[];localities:string[];version:number};
type Settings = {catalog:Catalog;availableSubjects:string[];availableLocalities:string[];city:string};
const label=(role:string)=>role==="Parent"?"Learner":role;
function ErrorText({error}:{error:unknown}) {return error ? <p role="alert" className="notice">{error instanceof Error?error.message:"Unable to load data."}</p> : null;}
function Pager({page,total,onChange}:{page:number;total:number;onChange:(p:number)=>void}) {return <div className="inline-actions"><button className="button secondary" disabled={page===1} onClick={()=>onChange(page-1)}>Previous</button><span>Page {page} · {total} records</span><button className="button secondary" disabled={page*25>=total} onClick={()=>onChange(page+1)}>Next</button></div>;}
export function AdminWorkspace({reviews}:{reviews:ReactNode}) {
 const [tab,setTab]=useState("Dashboard");
 return <main className="container page admin-workspace"><div className="eyebrow">AFTER5 · OWNER WORKSPACE</div><h1>Manage your learning community.</h1><p className="lead">Review tutors, manage accounts and keep track of tuition requests.</p><nav className="admin-tabs" aria-label="Admin sections">{["Dashboard","Tutor verification","Users","Tuition requests","Settings","Activity log"].map(t=><button key={t} className={tab===t?"active":""} onClick={()=>setTab(t)}>{t}</button>)}</nav>{tab==="Dashboard"?<Overview/>:tab==="Tutor verification"?reviews:tab==="Users"?<Users/>:tab==="Tuition requests"?<Requests/>:tab==="Settings"?<SettingsPanel/>:<ActivityLog/>}</main>;
}
function Overview() {
 const {data,error,isPending}=useQuery({queryKey:["admin-overview"],queryFn:()=>http<Record<string,number>>("/api/admin/overview")});
 const titles:Record<string,string>={learners:"Learners",tutors:"Tutor accounts",pendingApplications:"Awaiting review",approvedTutors:"Approved profiles",suspendedAccounts:"Suspended accounts",tuitionRequests:"Tuition requests"};
 return <><ErrorText error={error}/>{isPending?<p role="status">Loading dashboard…</p>:<div className="admin-stats">{data&&Object.entries(data).map(([k,v])=><article className="form-panel" key={k}><p>{titles[k]??k}</p><strong>{v}</strong></article>)}</div>}<p className="notice">Approved profiles are reviewed by After5. Document malware checks do not establish identity authenticity or teaching quality.</p></>;
}
function Users() {
 const [search,setSearch]=useState("");const [role,setRole]=useState("");const [page,setPage]=useState(1);const qc=useQueryClient();
 const {data,error,isPending}=useQuery({queryKey:["admin-users",search,role,page],queryFn:()=>http<Page<Person>>(`/api/admin/users?${new URLSearchParams({search,role,page:String(page)})}`)});
 return <section><h2>Users</h2><div className="admin-filters"><label>Search name, email or phone<input value={search} maxLength={100} onChange={e=>{setSearch(e.target.value);setPage(1);}}/></label><label>Role<select value={role} onChange={e=>{setRole(e.target.value);setPage(1);}}><option value="">All roles</option>{["Parent","Tutor","Admin"].map(r=><option key={r} value={r}>{label(r)}</option>)}</select></label></div><ErrorText error={error}/>{isPending?<p role="status">Loading users…</p>:<div className="application-list">{data?.items.map(u=><Account key={u.id} user={u} onSaved={()=>{void qc.invalidateQueries({queryKey:["admin-users"]});void qc.invalidateQueries({queryKey:["admin-overview"]});}}/>)}{data?.total===0&&<p>No matching accounts.</p>}</div>}{data&&<Pager page={page} total={data.total} onChange={setPage}/>}</section>;
}
function Account({user:u,onSaved}:{user:Person;onSaved:()=>void}) {
 const [reason,setReason]=useState("");const [error,setError]=useState<unknown>();const [busy,setBusy]=useState(false);
 return <article className="form-panel"><div className="section-heading"><h3>{u.name}</h3><span className="status">{label(u.role)} · {u.isSuspended?"Suspended":"Active"}</span></div><p>{u.email||"No email"} · {u.phone||"No verified phone recorded"}</p>{u.role!=="Admin"&&<form onSubmit={async e=>{e.preventDefault();setBusy(true);setError(undefined);try{await http(`/api/admin/users/${u.id}/status`,{method:"PATCH",body:JSON.stringify({suspended:!u.isSuspended,reason,version:u.version})});setReason("");onSaved();}catch(e){setError(e);}finally{setBusy(false);}}}><label>Reason for {u.isSuspended?"reactivation":"suspension"}<input required minLength={3} maxLength={500} value={reason} onChange={e=>setReason(e.target.value)}/></label><button disabled={busy} className="button secondary">{busy?"Saving…":u.isSuspended?"Reactivate account":"Suspend account"}</button><ErrorText error={error}/></form>}</article>;
}
function Requests() {
 const [status,setStatus]=useState("");const [page,setPage]=useState(1);
 const {data,error,isPending}=useQuery({queryKey:["admin-requests",status,page],queryFn:()=>http<Page<RequestRow>>(`/api/admin/requests?${new URLSearchParams({status,page:String(page)})}`)});
 return <section><h2>Tuition requests</h2><label>Status<select value={status} onChange={e=>{setStatus(e.target.value);setPage(1);}}><option value="">All statuses</option>{["Pending","Accepted","Declined","Cancelled"].map(s=><option key={s}>{s}</option>)}</select></label><ErrorText error={error}/>{isPending?<p>Loading requests…</p>:<div className="application-list">{data?.items.map(r=><article className="form-panel" key={r.id}><h3>{r.learner} → {r.tutor}</h3><p>{r.status} · {new Date(r.slot).toLocaleString()}</p><small>Request {r.id}</small></article>)}{data?.total===0&&<p>No requests found.</p>}</div>}{data&&<Pager page={page} total={data.total} onChange={setPage}/>}</section>;
}
function ActivityLog() {
 const [page,setPage]=useState(1);const {data,error,isPending}=useQuery({queryKey:["admin-activity",page],queryFn:()=>http<Page<Activity>>(`/api/admin/activity?page=${page}`)});
 return <section><h2>Activity log</h2><ErrorText error={error}/>{isPending?<p>Loading activity…</p>:<div className="application-list">{data?.items.map(a=><article className="form-panel" key={a.id}><h3>{a.action}</h3><p>{a.actor} · {new Date(a.createdAt).toLocaleString()}</p>{a.details&&<p>{a.details}</p>}<small>Record {a.entityId}</small></article>)}{data?.total===0&&<p>No activity recorded.</p>}</div>}{data&&<Pager page={page} total={data.total} onChange={setPage}/>}</section>;
}
function SettingsPanel() {
 const {data,error,isPending,refetch}=useQuery({queryKey:["admin-settings"],queryFn:()=>http<Settings>("/api/admin/settings")});
 return <section><h2>Service availability</h2><p>Enable subjects and neighbourhoods for the Hyderabad pilot. Existing enrolments are retained.</p><ErrorText error={error}/>{isPending?<p>Loading settings…</p>:data&&<CatalogForm key={data.catalog.version} data={data} onSaved={()=>{void refetch();}}/>}</section>;
}
function CatalogForm({data,onSaved}:{data:Settings;onSaved:()=>void}) {
 const [value,setValue]=useState(data.catalog);const [error,setError]=useState<unknown>();const [busy,setBusy]=useState(false);const [saved,setSaved]=useState(false);
 function toggle(key:"subjects"|"localities",item:string){setValue(v=>({...v,[key]:v[key].includes(item)?v[key].filter(x=>x!==item):[...v[key],item]}));}
 return <form className="form-panel" onSubmit={async e=>{e.preventDefault();setBusy(true);setError(undefined);try{await http("/api/admin/settings",{method:"PUT",body:JSON.stringify(value)});setSaved(true);onSaved();}catch(e){setError(e);}finally{setBusy(false);}}}>{([['subjects',data.availableSubjects],['localities',data.availableLocalities]] as const).map(([key,items])=><fieldset key={key}><legend>{key==="subjects"?"Subjects":"Hyderabad neighbourhoods"}</legend><div className="admin-checks">{items.map(item=><label key={item}><input type="checkbox" checked={value[key].includes(item)} onChange={()=>toggle(key,item)}/>{item}</label>)}</div></fieldset>)}<ErrorText error={error}/>{saved&&<p role="status">Settings saved.</p>}<button disabled={busy||!value.subjects.length||!value.localities.length} className="button">{busy?"Saving…":"Save availability"}</button></form>;
}
