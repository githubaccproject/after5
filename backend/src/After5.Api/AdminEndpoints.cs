using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using After5.Application;
using After5.Domain;
using After5.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace After5.Api;
public record AccountStatusInput(bool Suspended, [property: Required, StringLength(500, MinimumLength=3)] string Reason, int Version);
public record CatalogInput(string[] Subjects, string[] Localities, int Version);
public static class AdminEndpoints
{
    public static async Task ValidateSession(TokenValidatedContext ctx)
    {
        var id = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(id, out var key)) { ctx.Fail("Invalid session."); return; }
        var db = ctx.HttpContext.RequestServices.GetRequiredService<After5DbContext>();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == key, ctx.HttpContext.RequestAborted);
        var version = ctx.Principal?.FindFirstValue("auth_version") ?? "0";
        if (user == null || user.IsSuspended || version != user.AuthVersion.ToString() || ctx.Principal?.FindFirstValue(ClaimTypes.Role) != user.Role.ToString())
        { ctx.Fail("Session expired or account unavailable."); return; }
        var review = await db.ReviewCredentials.AsNoTracking().SingleOrDefaultAsync(c => c.UserId == key, ctx.HttpContext.RequestAborted);
        if (review != null && !ReviewAccess.IsCurrent(review, ctx.HttpContext.RequestServices.GetRequiredService<IConfiguration>(), user.Role))
        { ctx.Fail("Review access removed."); return; }
        if (user.Role == Role.Admin && user.GoogleSubject != null)
        {
            var email = ctx.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["Admin:GoogleEmail"];
            if (string.IsNullOrWhiteSpace(email) || !string.Equals(user.Email, email.Trim(), StringComparison.OrdinalIgnoreCase)) ctx.Fail("Administrator access removed.");
        }
    }
    public static async Task<CatalogInput> Catalog(After5DbContext db, CancellationToken ct)
    {
        var setting = await db.Settings.AsNoTracking().SingleOrDefaultAsync(s => s.Key == "catalog", ct);
        return setting == null ? new(Hyderabad.Subjects, Hyderabad.Localities, 0) : JsonSerializer.Deserialize<CatalogInput>(setting.Value)! with { Version = setting.Version };
    }
    public static async Task CheckCatalog(After5DbContext db, string subject, string locality, CancellationToken ct)
    {
        var c = await Catalog(db, ct);
        if (!c.Subjects.Contains(subject) || !c.Localities.Contains(locality)) throw new DomainException("This subject or locality is currently unavailable.");
    }
    public static void MapAdminOperations(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin").RequireAuthorization(p => p.RequireRole("Admin"));
        group.MapGet("/overview", async (After5DbContext db, CancellationToken ct) => new {
            learners = await db.Users.CountAsync(u => u.Role == Role.Parent, ct), tutors = await db.Users.CountAsync(u => u.Role == Role.Tutor, ct),
            pendingApplications = await db.Tutors.CountAsync(t => t.Status == ReviewStatus.Pending, ct),
            approvedTutors = await db.Tutors.CountAsync(t => t.Status == ReviewStatus.Approved, ct),
            suspendedAccounts = await db.Users.CountAsync(u => u.IsSuspended, ct), tuitionRequests = await db.Requests.CountAsync(ct) });
        group.MapGet("/users", async (string? search, string? role, int? page, After5DbContext db, CancellationToken ct) => {
            var q = db.Users.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(search)) { var term = search.Trim()[..Math.Min(search.Trim().Length, 100)].ToLower(); q = q.Where(u => u.Name.ToLower().Contains(term) || (u.Email != null && u.Email.ToLower().Contains(term)) || (u.Phone != null && u.Phone.Contains(term))); }
            if (Enum.TryParse<Role>(role, out var filter)) q = q.Where(u => u.Role == filter);
            var p = Math.Clamp(page ?? 1, 1, 10000); var total = await q.CountAsync(ct);
            var items = await q.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id).Skip((p-1)*25).Take(25).Select(u => new {u.Id,u.Name,u.Email,u.Phone,role=u.Role.ToString(),u.IsSuspended,version=u.AuthVersion,u.CreatedAt}).ToListAsync(ct);
            return new {items,total,page=p}; });
        group.MapPatch("/users/{id:guid}/status", async (Guid id, AccountStatusInput input, ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) => {
            InputValidation.Validate(input); if (string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Trim().Length < 3) throw new DomainException("Enter a reason.");
            var u = await db.Users.SingleOrDefaultAsync(u => u.Id == id, ct) ?? throw new DomainException("User not found.",404);
            if (u.Role == Role.Admin || u.Id == Actor.Id(actor)) throw new DomainException("Administrator accounts cannot be suspended here.",403);
            if (u.AuthVersion != input.Version) throw new DomainException("Account changed. Refresh and try again.",409);
            u.IsSuspended=input.Suspended; u.AuthVersion++;
            db.AuditEvents.Add(new() {ActorId=Actor.Id(actor),EntityId=id,Action=input.Suspended ? "AccountSuspended" : "AccountReactivated",Details=input.Reason.Trim()});
            await db.SaveChangesAsync(ct); return Results.NoContent(); });
        group.MapGet("/requests", async (string? status, int? page, After5DbContext db, CancellationToken ct) => {
            var q = db.Requests.AsNoTracking().AsQueryable(); if (Enum.TryParse<RequestStatus>(status,out var filter)) q=q.Where(r=>r.Status==filter);
            var p=Math.Clamp(page??1,1,10000); var total=await q.CountAsync(ct);
            var items=await (from r in q join u in db.Users on r.ParentId equals u.Id join t in db.Tutors on r.TutorId equals t.Id orderby r.CreatedAt descending, r.Id select new {r.Id,learner=u.Name,tutor=t.Name,r.Slot,status=r.Status.ToString()}).Skip((p-1)*25).Take(25).ToListAsync(ct);
            return new {items,total,page=p}; });
        group.MapGet("/activity", async (int? page, After5DbContext db, CancellationToken ct) => {
            var p=Math.Clamp(page??1,1,10000); var total=await db.AuditEvents.CountAsync(ct);
            var items=await (from a in db.AuditEvents.AsNoTracking() join u in db.Users on a.ActorId equals u.Id into users from u in users.DefaultIfEmpty() orderby a.CreatedAt descending,a.Id select new {a.Id,a.Action,a.EntityId,a.Details,a.CreatedAt,actor=u==null?"System":u.Name}).Skip((p-1)*25).Take(25).ToListAsync(ct);
            return new {items,total,page=p}; });
        group.MapGet("/settings", async (After5DbContext db,CancellationToken ct) => new { catalog=await Catalog(db,ct),availableSubjects=Hyderabad.Subjects,availableLocalities=Hyderabad.Localities,city="Hyderabad" });
        group.MapPut("/settings", async (CatalogInput input,ClaimsPrincipal actor,After5DbContext db,CancellationToken ct) => {
            if (input.Subjects == null || input.Localities == null || input.Subjects.Length==0 || input.Localities.Length==0 || input.Subjects.Except(Hyderabad.Subjects).Any() || input.Localities.Except(Hyderabad.Localities).Any()) throw new DomainException("Select supported subjects and Hyderabad localities.");
            var row=await db.Settings.SingleOrDefaultAsync(s=>s.Key=="catalog",ct);
            if ((row?.Version??0)!=input.Version) throw new DomainException("Settings changed. Refresh first.",409);
            if(row==null) {row=new(){Key="catalog"};db.Settings.Add(row);} row.Version++;
            row.Value=JsonSerializer.Serialize(input with {Subjects=input.Subjects.Distinct().ToArray(),Localities=input.Localities.Distinct().ToArray(),Version=row.Version});
            db.AuditEvents.Add(new(){ActorId=Actor.Id(actor),Action="CatalogUpdated",Details="Updated supported subjects and localities."});
            await db.SaveChangesAsync(ct); return Results.NoContent(); });
    }
}
