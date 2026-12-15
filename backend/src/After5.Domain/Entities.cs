namespace After5.Domain;

public enum Role { Parent, Tutor, Admin }
public enum RequestStatus { Pending, Accepted, Declined, Cancelled }
public enum ReviewStatus { Draft, Pending, Approved, Rejected }
public enum ScanStatus { Pending, Clean, Rejected }
public class User
{
    public Guid Id { get; set; } = Guid.NewGuid(); public string Name { get; set; } = ""; public string? Phone { get; set; } public string? GoogleSubject { get; set; } public string? Email { get; set; } public bool IsSuspended { get; set; } public int AuthVersion { get; set; } public Role Role { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public class NativeGoogleChallenge
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Nonce { get; set; } = "";
    public string CodeChallenge { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
}
public class ReviewCredential
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
}
public class OtpChallenge
{
    public Guid Id { get; set; } = Guid.NewGuid(); public string Phone { get; set; } = ""; public string Name { get; set; } = ""; public Role Role { get; set; }
    public string Hash { get; set; } = ""; public int Attempts { get; set; }
    public bool Consumed { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow; public DateTimeOffset ExpiresAt { get; set; }
}
public class Child
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid ParentId { get; set; }
    public string Name { get; set; } = ""; public string Grade { get; set; } = "";
    public string Board { get; set; } = ""; public string Subject { get; set; } = ""; public string Locality { get; set; } = ""; public string Address { get; set; } = "";
}
public class TutorProfile
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid UserId { get; set; }
    public string Name { get; set; } = ""; public string Subjects { get; set; } = "";
    public string Grades { get; set; } = ""; public string Locality { get; set; } = ""; public string City { get; set; } = "Hyderabad";
    public string Address { get; set; } = ""; public string Qualification { get; set; } = ""; public int Experience { get; set; }
    public int HourlyRate { get; set; }
    public string Languages { get; set; } = ""; public string Availability { get; set; } = "";
    public string Bio { get; set; } = "One-to-one lessons, with a focus on confidence and clear concepts.";
    public ReviewStatus Status { get; set; } = ReviewStatus.Pending; public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public class TutorDocument
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid TutorId { get; set; }
    public string FileName { get; set; } = ""; public string BlobName { get; set; } = "";
    public string Kind { get; set; } = ""; public string ContentType { get; set; } = ""; public string ProtectedIdNumber { get; set; } = "";
    public ScanStatus Status { get; set; } = ScanStatus.Pending; public DateTimeOffset UploadedAt { get; set; } = DateTimeOffset.UtcNow;
}
public class LessonRequest
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid ParentId { get; set; }
    public Guid TutorId { get; set; }
    public Guid ChildId { get; set; }
    public DateTimeOffset Slot { get; set; }
    public string Message { get; set; } = ""; public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public void Transition(RequestStatus target, Role actor)
    {
        if (Status != RequestStatus.Pending) throw new DomainException("Only pending requests can change status.", 409);
        if (actor == Role.Tutor && target is RequestStatus.Accepted or RequestStatus.Declined) Status = target;
        else if (actor == Role.Parent && target == RequestStatus.Cancelled) Status = target;
        else throw new DomainException("This status change is not permitted.", 403);
    }
}
public class Message
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid RequestId { get; set; }
    public Guid SenderId { get; set; }
    public string Body { get; set; } = ""; public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public class AuditEvent
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid ActorId { get; set; }
    public string Details { get; set; } = ""; public string Action { get; set; } = ""; public Guid EntityId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public class OutboxEvent
{
    public Guid Id { get; set; } = Guid.NewGuid(); public string Kind { get; set; } = ""; public string Payload { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow; public DateTimeOffset? PublishedAt { get; set; }
    public int Attempts { get; set; }
}
public sealed class DomainException(string message, int status = 400) : Exception(message) { public int Status { get; } = status; }
public static class Hyderabad
{
    public static readonly string[] Localities = ["Gachibowli", "Kondapur", "Nallagandla", "Chandanagar", "Miyapur", "Madinaguda", "Tellapur", "Lingampally", "Ameenpur"];
    public static readonly string[] Subjects = ["Mathematics", "Science", "English", "Hindi"];
    public static void ValidateLocality(string locality) { if (!Localities.Contains(locality)) throw new DomainException("Choose a supported Hyderabad locality."); }
}

public class PlatformSetting { public string Key { get; set; } = ""; public string Value { get; set; } = ""; public int Version { get; set; } }
