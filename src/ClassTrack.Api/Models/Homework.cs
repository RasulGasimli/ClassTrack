namespace ClassTrack.Api.Models;

// The information that we save about one homework assignment.
public class Homework
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string GroupId { get; set; } = "";
    public string DueDate { get; set; } = "";
    public string OwnerId { get; set; } = "";
}

// The information a teacher sends when creating or updating homework.
// OwnerId is not here because the API decides who owns the homework.
public class HomeworkInput
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? GroupId { get; set; }
    public string? DueDate { get; set; }
}
