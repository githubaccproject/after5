using After5.Domain;
using After5.Infrastructure;
using Microsoft.EntityFrameworkCore;
namespace After5.Api;

public static class DevelopmentSeed
{
    public static async Task Run(After5DbContext db)
    {
        if (await db.Users.AnyAsync()) return;
        db.Users.Add(new() { Name = "Development admin", Phone = "+919999999999", Role = Role.Admin });
        var profiles = new[] { ("Ananya Rao", "Mathematics", "1–8", "Kondapur", 450, 6), ("Rahul Mehta", "Mathematics", "6–10", "Gachibowli", 600, 8), ("Sneha Reddy", "Science", "1–8", "Nallagandla", 400, 5), ("Vikram Shah", "Mathematics", "1–5", "Miyapur", 350, 4), ("Priya Nair", "English", "1–8", "Chandanagar", 400, 7), ("Arjun Kumar", "Mathematics", "6–10", "Tellapur", 500, 5) };
        var n = 0; foreach (var (name, subject, grades, locality, price, years) in profiles) { var user = new User { Name = name, Phone = $"+91800000000{n++}", Role = Role.Tutor }; db.Users.Add(user); db.Tutors.Add(new() { UserId = user.Id, Name = name, Subjects = subject, Grades = grades, Locality = locality, Address = "Fictional development address", Qualification = "M.Sc., B.Ed.", Experience = years, HourlyRate = price, Languages = "English, Telugu, Hindi", Availability = "Weekdays, 4–8 PM", Status = ReviewStatus.Approved }); }
        await db.SaveChangesAsync();
    }
}
