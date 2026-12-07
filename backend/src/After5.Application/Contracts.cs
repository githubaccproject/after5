using System.ComponentModel.DataAnnotations;
using After5.Domain;
namespace After5.Application;

public record OtpRequest([property: Required, RegularExpression(@"^\+91[6-9][0-9]{9}$")] string Phone, [property: Required, StringLength(100, MinimumLength = 2)] string Name, Role Role);
public record OtpVerify(Guid ChallengeId, [property: Required, RegularExpression(@"^[0-9]{6}$")] string Code);
public record ChildInput([property: Required, StringLength(80, MinimumLength = 1)] string Name, [property: Required, RegularExpression(@"^(10|[1-9])$")] string Grade, [property: Required, StringLength(30)] string Board, [property: Required, StringLength(80)] string Subject, [property: Required, StringLength(80)] string Locality, [property: Required, StringLength(500, MinimumLength = 10)] string Address);
public record TutorInput([property: Required, StringLength(100, MinimumLength = 2)] string Name, [property: Required, StringLength(150)] string Subjects, [property: Required, StringLength(30)] string Grades, [property: Required, StringLength(80)] string Locality, [property: Required, StringLength(500, MinimumLength = 10)] string Address, [property: Required, StringLength(150)] string Qualification, [property: Range(0, 60)] int Experience, [property: Range(100, 10000)] int HourlyRate, [property: Required, StringLength(100)] string Languages, [property: Required, StringLength(200)] string Availability);
public record LessonInput(Guid TutorId, Guid ChildId, DateTimeOffset Slot, [property: Required, StringLength(2000, MinimumLength = 1)] string Message);
public record StatusInput(RequestStatus Status);
public record ReviewInput(ReviewStatus Status, [property: StringLength(500)] string? Reason = null);
public record MessageInput([property: Required, StringLength(2000, MinimumLength = 1)] string Body);
public record UserView(Guid Id, string Name, string Phone, string Role);
public record DocumentView(Guid Id, string FileName, string Kind, string Status);
public interface ISmsSender { Task SendOtpAsync(string phone, string code, CancellationToken ct); }
public interface IDocumentStore
{
    Task SaveAsync(string blobName, Stream stream, string contentType, CancellationToken ct);
    Task DeleteAsync(string blobName, CancellationToken ct);
    Task<string> ReadUrlAsync(string blobName, CancellationToken ct);
}
public interface IEventPublisher { Task PublishAsync(Guid id, string kind, string payload, CancellationToken ct); }
public interface ISecretProtector { string Protect(string value); }
public static class InputValidation
{
    public static void Validate(object value) { var results = new List<ValidationResult>(); if (!Validator.TryValidateObject(value, new ValidationContext(value), results, true)) throw new DomainException(string.Join(" ", results.Select(r => r.ErrorMessage))); }
    public static void Tutor(TutorInput input) { Validate(input); Hyderabad.ValidateLocality(input.Locality); if (!Hyderabad.Subjects.Contains(input.Subjects)) throw new DomainException("Choose a supported subject."); if (!new[] { "1–5", "1–8", "6–10" }.Contains(input.Grades)) throw new DomainException("Choose a supported grade range."); }
    public static void Child(ChildInput input) { Validate(input); Hyderabad.ValidateLocality(input.Locality); if (!Hyderabad.Subjects.Contains(input.Subject)) throw new DomainException("Choose a supported subject."); if (!new[] { "CBSE", "ICSE", "State Board", "IB", "IGCSE" }.Contains(input.Board)) throw new DomainException("Choose a supported board."); }
}
public static class FileValidation
{
    public const long MaxLength = 5 * 1024 * 1024;
    public static string Validate(string fileName, long length, ReadOnlySpan<byte> header)
    {
        if (length <= 0 || length > MaxLength) throw new DomainException("Upload a non-empty file up to 5 MB.");
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext == ".pdf" && header.Length >= 5 && header[..5].SequenceEqual("%PDF-"u8)) return "application/pdf";
        if (ext is ".jpg" or ".jpeg" && header.Length >= 3 && header[0] == 255 && header[1] == 216 && header[2] == 255) return "image/jpeg";
        if (ext == ".png" && header.Length >= 8 && header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return "image/png";
        throw new DomainException("Only PDF, JPEG and PNG files with matching file content are accepted.");
    }
}
