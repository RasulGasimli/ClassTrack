using System.ComponentModel.DataAnnotations;

namespace ClassTrack.Api.Entities;

// A programming problem in a teacher's problem bank.
public class Problem
{
    public int Id { get; set; }

    [Required, MaxLength(150)]
    public string Title { get; set; } = "";

    [Required, MaxLength(4000)]
    public string Description { get; set; } = "";

    public int TeacherId { get; set; }
    public User? Teacher { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Tag> Tags { get; set; } = new();
    public List<Homework> Homeworks { get; set; } = new();
}
