using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using After5.Api;
using After5.Application;
using After5.Domain;
using After5.Infrastructure;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var dev = builder.Environment.IsDevelopment();
if (dev) { config["Jwt:Key"] ??= Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)); config["Security:OtpKey"] ??= Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)); config["Security:DocumentKey"] ??= Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)); }
foreach (var key in new[] { "Jwt:Key", "Security:OtpKey", "Security:DocumentKey" }) if (string.IsNullOrWhiteSpace(config[key]) || Encoding.UTF8.GetByteCount(config[key]!) < 32) throw new InvalidOperationException($"Missing or short secret: {key}");
if (!dev && config["Database:Provider"] != "Postgres") throw new InvalidOperationException("Production requires PostgreSQL.");
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddDbContext<After5DbContext>(o => { if (config["Database:Provider"] == "Postgres") o.UseNpgsql(args.Contains("--migrate") ? config.GetConnectionString("MigrationDatabase") ?? config.GetConnectionString("Database") : config.GetConnectionString("Database"), n => n.EnableRetryOnFailure()); else o.UseSqlite(config.GetConnectionString("Database")); });
builder.Services.AddSingleton<ISecretProtector, SecretProtector>();
if (dev) { builder.Services.AddSingleton<ISmsSender, LocalSmsSender>(); builder.Services.AddSingleton<IDocumentStore, LocalDocumentStore>(); builder.Services.AddSingleton<IEventPublisher, LocalEventPublisher>(); }
else { builder.Services.AddHttpClient<ISmsSender, Msg91SmsSender>(c => c.Timeout = TimeSpan.FromSeconds(15)); builder.Services.AddSingleton<IDocumentStore, AzureDocumentStore>(); builder.Services.AddSingleton<IEventPublisher, ServiceBusPublisher>(); }
builder.Services.AddHostedService<OutboxWorker>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o => { o.TokenValidationParameters = new() { ValidateIssuer = true, ValidIssuer = config["Jwt:Issuer"], ValidateAudience = true, ValidAudience = config["Jwt:Audience"], ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!)), ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30), NameClaimType = ClaimTypes.NameIdentifier, RoleClaimType = ClaimTypes.Role }; o.Events = new JwtBearerEvents { OnTokenValidated = AdminEndpoints.ValidateSession }; });
builder.Services.AddSingleton<IGoogleTokenValidator, GoogleTokenValidator>();
builder.Services.AddAuthorization();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(config.GetSection("AllowedOrigins").Get<string[]>() ?? []).AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddRateLimiter(o => { o.RejectionStatusCode = 429; o.AddPolicy("otp", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new() { PermitLimit = 12, Window = TimeSpan.FromMinutes(5), QueueLimit = 0 })); o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new() { PermitLimit = 180, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })); });
builder.Services.AddProblemDetails(); builder.Services.AddOpenApi(); builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 6 * 1024 * 1024);
if (!string.IsNullOrEmpty(config["APPLICATIONINSIGHTS_CONNECTION_STRING"])) builder.Services.AddOpenTelemetry().UseAzureMonitor();
builder.Services.AddHttpClient<IPaymentGateway, CashfreeGateway>(c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddScoped<LessonPaymentService>();
var app = builder.Build();
app.UseExceptionHandler(handler => handler.Run(async ctx => { var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error; var status = ex is DomainException d ? d.Status : ex is DbUpdateConcurrencyException ? 409 : ex is DbUpdateException ? 409 : 500; ctx.Response.StatusCode = status; await Results.Problem(statusCode: status, title: status == 500 ? "Service unavailable" : "Request could not be completed", detail: ex is DomainException ? ex.Message : status == 409 ? "This record changed or already exists. Refresh and try again." : "Please try again later.").ExecuteAsync(ctx); }));
app.Use(async (ctx, next) => { ctx.Response.Headers.XContentTypeOptions = "nosniff"; ctx.Response.Headers.XFrameOptions = "DENY"; ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin"; ctx.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()"; if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.Headers.CacheControl = "no-store"; await next(); });
if (!dev) { app.UseHsts(); app.UseHttpsRedirection(); }
app.UseCors(); app.UseAuthentication(); app.UseRateLimiter(); app.UseAuthorization();
app.MapHealthChecks("/health/ready"); app.MapGet("/health/live", () => Results.Ok(new { status = "ok" })); if (dev) app.MapOpenApi();
app.MapGet("/api/config", async (After5DbContext db, CancellationToken ct) => { var catalog = await AdminEndpoints.Catalog(db, ct); return new { city = "Hyderabad", localities = catalog.Localities, subjects = catalog.Subjects, development = dev, googleClientId = config["Google:ClientId"] }; });

app.MapGoogleAuth(config, dev);
app.MapAdminOperations();
app.MapPayments();

app.MapPost("/api/auth/otp/request", async (OtpRequest input, After5DbContext db, ISmsSender sms, CancellationToken ct) =>
{
    InputValidation.Validate(input); if (!Enum.IsDefined(input.Role)) throw new DomainException("Invalid role.");
    var existing = await db.Users.SingleOrDefaultAsync(u => u.Phone == input.Phone, ct);
    if (!dev && existing?.Role == Role.Admin) throw new DomainException("Use administrator Google sign-in.", 403);
    if (existing?.IsSuspended == true) throw new DomainException("This account is suspended. Contact support.", 403);
    if (existing == null && input.Role == Role.Admin) throw new DomainException("Administrator access is provisioned separately.", 403);
    if (existing != null && existing.Role != input.Role) throw new DomainException("Use the role associated with your account.", 403);
    var now = DateTimeOffset.UtcNow;
    if (await db.OtpChallenges.CountAsync(c => c.Phone == input.Phone && c.CreatedAt > now.AddMinutes(-15), ct) >= 5) throw new DomainException("Too many code requests. Try again in 15 minutes.", 429);
    if (await db.OtpChallenges.AnyAsync(c => c.Phone == input.Phone && c.CreatedAt > now.AddSeconds(-45), ct)) throw new DomainException("Please wait 45 seconds before requesting another code.", 429);
    var code = dev ? "123456" : RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
    var challenge = new OtpChallenge { Phone = input.Phone, Name = input.Name.Trim(), Role = existing?.Role ?? input.Role, ExpiresAt = now.AddMinutes(5) };
    challenge.Hash = OtpHash(challenge.Id, code, config); db.OtpChallenges.Add(challenge); await db.SaveChangesAsync(ct);
    try { await sms.SendOtpAsync(input.Phone, code, ct); } catch { challenge.Consumed = true; await db.SaveChangesAsync(ct); throw new DomainException("The verification code could not be sent. Please try later.", 503); }
    return Results.Ok(new { challengeId = challenge.Id, developmentCode = dev ? code : null });
}).RequireRateLimiting("otp");
app.MapPost("/api/auth/otp/verify", async (OtpVerify input, After5DbContext db, CancellationToken ct) =>
{
    InputValidation.Validate(input); var now = DateTimeOffset.UtcNow;
    var challenge = await db.OtpChallenges.AsNoTracking().SingleOrDefaultAsync(c => c.Id == input.ChallengeId, ct);
    if (challenge == null || challenge.Consumed || challenge.ExpiresAt <= now || challenge.Attempts >= 5) throw new DomainException("The code is invalid or expired.", 401);
    var attempt = await db.OtpChallenges.Where(c => c.Id == challenge.Id && !c.Consumed && c.Attempts < 5 && c.ExpiresAt > now).ExecuteUpdateAsync(s => s.SetProperty(c => c.Attempts, c => c.Attempts + 1), ct);
    if (attempt != 1 || !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(challenge.Hash), Convert.FromHexString(OtpHash(challenge.Id, input.Code, config)))) throw new DomainException("The code is invalid or expired.", 401);
    var consumed = await db.OtpChallenges.Where(c => c.Id == challenge.Id && !c.Consumed && c.ExpiresAt > now).ExecuteUpdateAsync(s => s.SetProperty(c => c.Consumed, true), ct);
    if (consumed != 1) throw new DomainException("The code has already been used.", 401);
    var user = await db.Users.SingleOrDefaultAsync(u => u.Phone == challenge.Phone, ct);
    if (user == null) { if (challenge.Role == Role.Admin) throw new DomainException("Administrator access is provisioned separately.", 403); user = new() { Phone = challenge.Phone, Name = challenge.Name, Role = challenge.Role }; db.Users.Add(user); await db.SaveChangesAsync(ct); }
    if (user.IsSuspended || (!dev && user.Role == Role.Admin)) throw new DomainException("Account access is unavailable.", 403);
    var token = new JwtSecurityToken(config["Jwt:Issuer"], config["Jwt:Audience"], [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Role, user.Role.ToString()), new Claim("auth_version", user.AuthVersion.ToString()), new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())], expires: DateTime.UtcNow.AddMinutes(15), signingCredentials: new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!)), SecurityAlgorithms.HmacSha256));
    return Results.Ok(new { user = new UserView(user.Id, user.Name, user.Phone ?? "", user.Role.ToString()), accessToken = new JwtSecurityTokenHandler().WriteToken(token), expiresIn = 900 });
}).RequireRateLimiting("otp");
app.MapGet("/api/me", async (ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) => { var user = await db.Users.SingleAsync(u => u.Id == Actor.Id(actor), ct); return new UserView(user.Id, user.Name, user.Phone ?? "", user.Role.ToString()); }).RequireAuthorization();
app.MapGet("/api/tutors", async (After5DbContext db, CancellationToken ct) =>
{
    var tutors = await db.Tutors.AsNoTracking().Where(t => t.Status == ReviewStatus.Approved && db.Users.Any(u => u.Id == t.UserId && !u.IsSuspended)).OrderBy(t => t.Name).Take(200).ToListAsync(ct);
    return tutors.Select(t => new { t.Id, t.UserId, t.Name, subject = t.Subjects.Split(',')[0], subjects = t.Subjects.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), t.Grades, t.Locality, t.City, t.Experience, t.HourlyRate, t.Bio, t.Qualification, languages = t.Languages.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), color = "mint", initials = string.Concat(t.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => p[0])), verificationStatus = t.Status.ToString(), t.Availability });
});
var parent = app.MapGroup("/api/children").RequireAuthorization(p => p.RequireRole("Parent"));
parent.MapGet("", async (ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) => await db.Children.AsNoTracking().Where(c => c.ParentId == Actor.Id(actor)).ToListAsync(ct));
parent.MapPost("", async (ChildInput input, ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) => { InputValidation.Child(input); await AdminEndpoints.CheckCatalog(db, input.Subject, input.Locality, ct); var child = new Child { ParentId = Actor.Id(actor), Name = input.Name.Trim(), Grade = input.Grade, Board = input.Board, Subject = input.Subject, Locality = input.Locality, Address = input.Address.Trim() }; db.Children.Add(child); db.AuditEvents.Add(Audit(Actor.Id(actor), "ChildEnrolled", child.Id)); await db.SaveChangesAsync(ct); return Results.Created($"/api/children/{child.Id}", child); });

var tutor = app.MapGroup("/api/tutor").RequireAuthorization(p => p.RequireRole("Tutor"));
tutor.MapGet("/application", async (ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) => { var profile = await db.Tutors.AsNoTracking().SingleOrDefaultAsync(t => t.UserId == Actor.Id(actor), ct); return profile == null ? Results.Json((object?)null) : Results.Ok(await ApplicationView(profile, db, ct)); });
tutor.MapPut("/application", async (TutorInput input, ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) => { InputValidation.Tutor(input); await AdminEndpoints.CheckCatalog(db, input.Subjects, input.Locality, ct); var profile = await db.Tutors.SingleOrDefaultAsync(t => t.UserId == Actor.Id(actor), ct); if (profile == null) { profile = new() { UserId = Actor.Id(actor) }; db.Tutors.Add(profile); } profile.Name = input.Name.Trim(); profile.Subjects = input.Subjects; profile.Grades = input.Grades; profile.Locality = input.Locality; profile.Address = input.Address.Trim(); profile.Qualification = input.Qualification.Trim(); profile.Experience = input.Experience; profile.HourlyRate = input.HourlyRate; profile.Languages = input.Languages; profile.Availability = input.Availability; profile.Status = ReviewStatus.Pending; profile.UpdatedAt = DateTimeOffset.UtcNow; db.AuditEvents.Add(Audit(Actor.Id(actor), "TutorApplicationSubmitted", profile.Id)); await db.SaveChangesAsync(ct); return Results.Ok(await ApplicationView(profile, db, ct)); });
tutor.MapPost("/documents", async (HttpRequest request, ClaimsPrincipal actor, After5DbContext db, IDocumentStore store, ISecretProtector protector, CancellationToken ct) =>
{
    var profile = await db.Tutors.SingleOrDefaultAsync(t => t.UserId == Actor.Id(actor), ct) ?? throw new DomainException("Save your tutor profile before uploading documents.");
    var form = await request.ReadFormAsync(ct); var file = form.Files.GetFile("file") ?? throw new DomainException("Choose a document."); var kind = form["kind"].ToString(); var idNumber = form["idNumber"].ToString();
    if (kind is not ("GovernmentId" or "AddressProof")) throw new DomainException("Invalid document type.");
    if (kind == "GovernmentId" && (idNumber.Length < 4 || idNumber.Length > 100)) throw new DomainException("Provide an ID type and number, up to 100 characters.");
    if (await db.Documents.CountAsync(d => d.TutorId == profile.Id, ct) >= 20) throw new DomainException("Document limit reached. Contact an administrator.", 409);
    if (file.Length > FileValidation.MaxLength) throw new DomainException("Files must be 5 MB or smaller.");
    await using var data = new MemoryStream(); await file.CopyToAsync(data, ct); var type = FileValidation.Validate(file.FileName, file.Length, data.GetBuffer().AsSpan(0, (int)Math.Min(8, data.Length))); data.Position = 0;
    var document = new TutorDocument { TutorId = profile.Id, FileName = Path.GetFileName(file.FileName), Kind = kind, ContentType = type, ProtectedIdNumber = protector.Protect(idNumber) };
    document.BlobName = $"{profile.Id}/{document.Id}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
    await store.SaveAsync(document.BlobName, data, type, ct);
    try { db.Documents.Add(document); profile.Status = ReviewStatus.Pending; profile.UpdatedAt = DateTimeOffset.UtcNow; db.AuditEvents.Add(Audit(Actor.Id(actor), "DocumentUploaded", document.Id)); await db.SaveChangesAsync(ct); } catch { await store.DeleteAsync(document.BlobName, ct); throw; }
    return Results.Created($"/api/tutor/documents/{document.Id}", new DocumentView(document.Id, document.FileName, document.Kind, document.Status.ToString()));
}).DisableAntiforgery();

var lessons = app.MapGroup("/api/requests").RequireAuthorization();
lessons.MapGet("", async (ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) =>
{
    var id = Actor.Id(actor); var role = Actor.Role(actor); var query = db.Requests.AsNoTracking();
    if (role == Role.Parent) query = query.Where(r => r.ParentId == id); else if (role == Role.Tutor) query = query.Where(r => db.Tutors.Any(t => t.Id == r.TutorId && t.UserId == id)); else if (role != Role.Admin) throw new DomainException("Access denied.", 403);
    return await (from r in query join t in db.Tutors on r.TutorId equals t.Id join c in db.Children on r.ChildId equals c.Id orderby r.CreatedAt descending select new { r.Id, r.TutorId, tutorName = t.Name, r.ParentId, r.ChildId, childName = c.Name, r.Slot, r.Message, status = r.Status.ToString(), r.CreatedAt }).Take(200).ToListAsync(ct);
});
lessons.MapPost("", async (LessonInput input, ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) =>
{
    InputValidation.Validate(input); var id = Actor.Id(actor); var now = DateTimeOffset.UtcNow; if (input.Slot < now.AddMinutes(30) || input.Slot > now.AddDays(90)) throw new DomainException("Choose a lesson between 30 minutes and 90 days from now.");
    var child = await db.Children.SingleOrDefaultAsync(c => c.Id == input.ChildId && c.ParentId == id, ct) ?? throw new DomainException("Child not found.", 404);
    var teacher = await db.Tutors.SingleOrDefaultAsync(t => t.Id == input.TutorId && t.Status == ReviewStatus.Approved, ct) ?? throw new DomainException("Tutor not available.", 404);
    var gradeRange = teacher.Grades.Split('–').Select(int.Parse).ToArray(); var grade = int.Parse(child.Grade);
    if (grade < gradeRange[0] || grade > gradeRange[1] || !teacher.Subjects.Split(',').Contains(child.Subject)) throw new DomainException("This tutor does not teach your child’s selected grade or subject.");
    var request = new LessonRequest { ParentId = id, TutorId = teacher.Id, ChildId = child.Id, Slot = input.Slot.ToUniversalTime(), Message = input.Message.Trim() }; db.Requests.Add(request); db.Messages.Add(new() { RequestId = request.Id, SenderId = id, Body = request.Message }); db.Outbox.Add(new() { Kind = "LessonRequested", Payload = JsonSerializer.Serialize(new { request.Id, request.TutorId }) }); db.AuditEvents.Add(Audit(id, "LessonRequested", request.Id)); await db.SaveChangesAsync(ct);
    return Results.Created($"/api/requests/{request.Id}", new { request.Id, request.TutorId, tutorName = teacher.Name, request.ParentId, request.ChildId, childName = child.Name, request.Slot, request.Message, status = request.Status.ToString(), request.CreatedAt });
}).RequireAuthorization(p => p.RequireRole("Parent"));
lessons.MapPatch("/{id:guid}/status", async (Guid id, StatusInput input, ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) => { var request = await GetOwnRequest(id, actor, db, ct); request.Transition(input.Status, Actor.Role(actor)); db.Outbox.Add(new() { Kind = "LessonStatusChanged", Payload = JsonSerializer.Serialize(new { request.Id, status = request.Status.ToString() }) }); db.AuditEvents.Add(Audit(Actor.Id(actor), $"Lesson{request.Status}", request.Id)); await db.SaveChangesAsync(ct); return Results.Ok(new { request.Id, status = request.Status.ToString() }); });
lessons.MapGet("/{id:guid}/address", async (Guid id, ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) => { var request = await GetOwnRequest(id, actor, db, ct); if (request.Status != RequestStatus.Accepted) throw new DomainException("The address is available only after acceptance.", 403); var child = await db.Children.SingleAsync(c => c.Id == request.ChildId, ct); db.AuditEvents.Add(Audit(Actor.Id(actor), "LessonAddressViewed", request.Id)); await db.SaveChangesAsync(ct); return new { child.Address, child.Locality, city = "Hyderabad" }; }).RequireAuthorization(p => p.RequireRole("Tutor"));
lessons.MapGet("/{id:guid}/messages", async (Guid id, ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) => { await GetOwnRequest(id, actor, db, ct); return await (from m in db.Messages.AsNoTracking() join u in db.Users on m.SenderId equals u.Id where m.RequestId == id orderby m.CreatedAt select new { m.Id, m.RequestId, m.SenderId, senderName = u.Name, m.Body, m.CreatedAt }).Take(500).ToListAsync(ct); });
lessons.MapPost("/{id:guid}/messages", async (Guid id, MessageInput input, ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) => { InputValidation.Validate(input); if (string.IsNullOrWhiteSpace(input.Body)) throw new DomainException("Enter a message."); await GetOwnRequest(id, actor, db, ct); var user = await db.Users.SingleAsync(u => u.Id == Actor.Id(actor), ct); var message = new Message { RequestId = id, SenderId = user.Id, Body = input.Body.Trim() }; db.Messages.Add(message); await db.SaveChangesAsync(ct); return Results.Ok(new { message.Id, message.RequestId, message.SenderId, senderName = user.Name, message.Body, message.CreatedAt }); });

var admin = app.MapGroup("/api/admin").RequireAuthorization(p => p.RequireRole("Admin"));
admin.MapGet("/applications", async (After5DbContext db, CancellationToken ct) => { var profiles = await db.Tutors.AsNoTracking().OrderByDescending(t => t.UpdatedAt).Take(200).ToListAsync(ct); var views = new List<object>(); foreach (var profile in profiles) views.Add(await ApplicationView(profile, db, ct)); return views; });
admin.MapPost("/applications/{id:guid}/review", async (Guid id, ReviewInput input, ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) =>
{
    if (input.Status is not (ReviewStatus.Approved or ReviewStatus.Rejected)) throw new DomainException("Choose Approved or Rejected.");
    var profile = await db.Tutors.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw new DomainException("Application not found.", 404);
    if (input.Status == ReviewStatus.Approved) { var documents = await db.Documents.Where(d => d.TutorId == id).OrderByDescending(d => d.UploadedAt).ToListAsync(ct); foreach (var kind in new[] { "GovernmentId", "AddressProof" }) if (documents.FirstOrDefault(d => d.Kind == kind)?.Status != ScanStatus.Clean) throw new DomainException("Both the latest government ID and address proof must pass malware scanning before approval.", 409); }
    InputValidation.Validate(input); if (string.IsNullOrWhiteSpace(input.Reason)) throw new DomainException("Enter a review reason.");
    profile.Status = input.Status; profile.UpdatedAt = DateTimeOffset.UtcNow; db.AuditEvents.Add(new AuditEvent { ActorId = Actor.Id(actor), Action = $"Tutor{input.Status}", EntityId = id, Details = input.Reason.Trim() }); await db.SaveChangesAsync(ct); return Results.Ok(new { profile.Id, status = profile.Status.ToString() });
});
admin.MapGet("/documents/{id:guid}/url", async (Guid id, ClaimsPrincipal actor, After5DbContext db, IDocumentStore store, CancellationToken ct) => { var document = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, ct) ?? throw new DomainException("Document not found.", 404); if (document.Status != ScanStatus.Clean) throw new DomainException("Document has not passed scanning.", 409); db.AuditEvents.Add(Audit(Actor.Id(actor), "DocumentViewed", id)); await db.SaveChangesAsync(ct); return new { url = await store.ReadUrlAsync(document.BlobName, ct) }; });

app.MapPost("/api/events/malware-scan", async (HttpRequest request, After5DbContext db, CancellationToken ct) =>
{
    var secret = config["Security:ScanWebhookSecret"]; var supplied = request.Headers["X-After5-Scan-Key"].ToString(); if (string.IsNullOrEmpty(secret) || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(supplied))) return Results.Unauthorized();
    using var body = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct); if (body.RootElement.ValueKind != JsonValueKind.Array) throw new DomainException("Expected Event Grid events.");
    foreach (var ev in body.RootElement.EnumerateArray())
    {
        var eventType = ev.GetProperty("eventType").GetString(); var data = ev.GetProperty("data");
        if (eventType == "Microsoft.EventGrid.SubscriptionValidationEvent") return Results.Ok(new { validationResponse = data.GetProperty("validationCode").GetString() });
        if (eventType != "Microsoft.Security.MalwareScanningResult") continue;
        var uri = new Uri(data.GetProperty("blobUri").GetString()!); var expected = config["Storage:Endpoint"]?.TrimEnd('/'); if (expected == null || !uri.GetLeftPart(UriPartial.Authority).Equals(expected, StringComparison.OrdinalIgnoreCase)) continue;
        var path = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')); var prefix = (config["Storage:Container"] ?? "tutor-documents") + "/"; if (!path.StartsWith(prefix, StringComparison.Ordinal)) continue;
        var blobName = path[prefix.Length..]; var document = await db.Documents.SingleOrDefaultAsync(d => d.BlobName == blobName, ct); if (document == null || document.Status != ScanStatus.Pending) continue;
        document.Status = data.GetProperty("scanResultType").GetString() == "No threats found" ? ScanStatus.Clean : ScanStatus.Rejected; db.AuditEvents.Add(Audit(Guid.Empty, $"DocumentScan{document.Status}", document.Id)); await db.SaveChangesAsync(ct);
    }
    return Results.Ok();
});

if (args.Contains("--migrate")) { using var migrationScope = app.Services.CreateScope(); var migrationDb = migrationScope.ServiceProvider.GetRequiredService<After5DbContext>(); await migrationDb.Database.MigrateAsync(); var adminPhone = config["Bootstrap:AdminPhone"]; if (!string.IsNullOrEmpty(adminPhone) && !await migrationDb.Users.AnyAsync(u => u.Role == Role.Admin)) { if (!System.Text.RegularExpressions.Regex.IsMatch(adminPhone, @"^\+91[6-9][0-9]{9}$")) throw new InvalidOperationException("Invalid bootstrap administrator number."); if (await migrationDb.Users.AnyAsync(u => u.Phone == adminPhone)) throw new InvalidOperationException("Bootstrap phone already belongs to an account."); migrationDb.Users.Add(new() { Phone = adminPhone, Name = config["Bootstrap:AdminName"] ?? "Administrator", Role = Role.Admin }); await migrationDb.SaveChangesAsync(); } return; }
if (dev) { using var scope = app.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<After5DbContext>(); await db.Database.EnsureCreatedAsync(); await DevelopmentSeed.Run(db); }
app.Use(async (ctx, next) => { ctx.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self' https://accounts.google.com/gsi/ https://sdk.cashfree.com https://*.cashfree.com; style-src 'self' 'unsafe-inline' https://*.cashfree.com https://fonts.googleapis.com https://accounts.google.com/gsi/style; font-src 'self' https://fonts.gstatic.com; img-src 'self' data: https://*.cashfree.com; connect-src 'self' https://accounts.google.com/gsi/ https://sdk.cashfree.com https://*.cashfree.com; frame-src https://accounts.google.com/gsi/ https://sdk.cashfree.com https://*.cashfree.com; base-uri 'self'; frame-ancestors 'none'"; await next(); });
app.UseDefaultFiles(); app.UseStaticFiles();
app.MapFallback(async context => { if (context.Request.Path.StartsWithSegments("/api") || Path.HasExtension(context.Request.Path)) { context.Response.StatusCode = 404; return; } var index = Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html"); if (File.Exists(index)) { context.Response.ContentType = "text/html; charset=utf-8"; await context.Response.SendFileAsync(index); } else { context.Response.StatusCode = 404; await context.Response.WriteAsync("After5 API. Build the SPA into wwwroot or run Vite for local development."); } });
await app.RunAsync();

static string OtpHash(Guid id, string code, IConfiguration config) => Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(config["Security:OtpKey"]!), Encoding.UTF8.GetBytes($"{id}:{code}")));
static AuditEvent Audit(Guid actor, string action, Guid entity) => new() { ActorId = actor, Action = action, EntityId = entity };
static async Task<LessonRequest> GetOwnRequest(Guid id, ClaimsPrincipal actor, After5DbContext db, CancellationToken ct) { var request = await db.Requests.SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw new DomainException("Request not found.", 404); var user = Actor.Id(actor); var ownParent = Actor.Role(actor) == Role.Parent && request.ParentId == user; var ownTutor = Actor.Role(actor) == Role.Tutor && await db.Tutors.AnyAsync(t => t.Id == request.TutorId && t.UserId == user, ct); if (!ownParent && !ownTutor) throw new DomainException("Request not found.", 404); return request; }
static async Task<object> ApplicationView(TutorProfile p, After5DbContext db, CancellationToken ct) => new { p.Id, p.Name, p.Subjects, p.Grades, p.Locality, p.Address, p.Qualification, p.Experience, p.HourlyRate, p.Languages, p.Availability, status = p.Status.ToString(), documents = await db.Documents.AsNoTracking().Where(d => d.TutorId == p.Id).OrderByDescending(d => d.UploadedAt).Select(d => new DocumentView(d.Id, d.FileName, d.Kind, d.Status.ToString())).ToListAsync(ct) };
public partial class Program;
public static class Actor { public static Guid Id(ClaimsPrincipal actor) => Guid.Parse(actor.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new DomainException("Sign in to continue.", 401)); public static Role Role(ClaimsPrincipal actor) => Enum.Parse<Role>(actor.FindFirstValue(ClaimTypes.Role) ?? throw new DomainException("Sign in to continue.", 401)); }
