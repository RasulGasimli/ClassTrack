using System.ComponentModel.DataAnnotations;

namespace ClassTrack.Api.Entities;

// A set of problems assigned to one group, with a due date.
// The teacher who owns the group owns the homework.
public class Homework
{
    public int Id { get; set; }

    [Required, MaxLength(150)]
    public string Title { get; set; } = "";

    [MaxLength(2000)]
    public string Description { get; set; } = "";

    public int GroupId { get; set; }
    public Group? Group { get; set; }

    // Always stored in UTC.
    public DateTime DueDateUtc { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Set once the "low completion at deadline" business alert has been sent,
    // so the same homework never alerts twice.
    public bool LowCompletionAlertSent { get; set; }

    public List<Problem> Problems { get; set; } = new();
    public List<Completion> Completions { get; set; } = new();
}
