namespace ClassTrack.Api.Entities;

// A student's record that they completed one problem of one homework.
// (StudentId, HomeworkId, ProblemId) is unique, so a problem is counted once.
public class Completion
{
    public int Id { get; set; }

    public int StudentId { get; set; }
    public User? Student { get; set; }

    public int HomeworkId { get; set; }
    public Homework? Homework { get; set; }

    public int ProblemId { get; set; }
    public Problem? Problem { get; set; }

    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
}
