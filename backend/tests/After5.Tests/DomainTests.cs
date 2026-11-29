using After5.Application;
using After5.Domain;
using Xunit;
namespace After5.Tests;

public class DomainTests
{
    [Theory]
    [InlineData(Role.Parent, RequestStatus.Accepted)]
    [InlineData(Role.Tutor, RequestStatus.Cancelled)]
    [InlineData(Role.Admin, RequestStatus.Accepted)]
    public void InvalidActorCannotChangeStatus(Role actor, RequestStatus status) { var r = new LessonRequest(); Assert.Equal(403, Assert.Throws<DomainException>(() => r.Transition(status, actor)).Status); }
    [Fact] public void AcceptedLessonCannotBeOverwritten() { var r = new LessonRequest(); r.Transition(RequestStatus.Accepted, Role.Tutor); Assert.Equal(409, Assert.Throws<DomainException>(() => r.Transition(RequestStatus.Declined, Role.Tutor)).Status); }
    [Theory]
    [InlineData(Role.Tutor, RequestStatus.Accepted)]
    [InlineData(Role.Tutor, RequestStatus.Declined)]
    [InlineData(Role.Parent, RequestStatus.Cancelled)]
    public void ValidTransitionsWork(Role actor, RequestStatus target) { var r = new LessonRequest(); r.Transition(target, actor); Assert.Equal(target, r.Status); }
    [Fact] public void RenamedExecutableCannotBeUploaded() { Assert.Throws<DomainException>(() => FileValidation.Validate("proof.pdf", 200, "MZ executable"u8)); }
    [Fact] public void OversizedFilesRejected() { Assert.Throws<DomainException>(() => FileValidation.Validate("proof.pdf", FileValidation.MaxLength + 1, "%PDF-1.7"u8)); }
    [Fact] public void CorrectPdfSignatureAccepted() { Assert.Equal("application/pdf", FileValidation.Validate("proof.pdf", 50, "%PDF-1.7"u8)); }
    [Theory]
    [InlineData("Bengaluru")]
    [InlineData("Mumbai")]
    public void UnsupportedLocationsRejected(string locality) { Assert.Throws<DomainException>(() => Hyderabad.ValidateLocality(locality)); }
    [Fact] public void InvalidChildGradeRejected() { Assert.Throws<DomainException>(() => InputValidation.Child(new("Test", "15", "CBSE", "Mathematics", "Kondapur", "Fictional test address"))); }
}
