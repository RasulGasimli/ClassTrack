using System.ComponentModel.DataAnnotations;

namespace ClassTrack.Api.Entities;

// The two roles in ClassTrack.
public static class Roles
{
    public const string Teacher = "Teacher";
    public const string Student = "Student";
}

// A person who can sign in: a teacher or a student.
public class User
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(200)]
    public string Email { get; set; } = "";

    // Never the real password: a salted hash made by ASP.NET Core's PasswordHasher.
    [Required]
    public string PasswordHash { get; set; } = "";

    [Required, MaxLength(20)]
    public string Role { get; set; } = Roles.Student;
}
