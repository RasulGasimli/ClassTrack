using System.ComponentModel.DataAnnotations;

namespace ClassTrack.Api.Entities;

// A class group that belongs to one teacher, for example "CS-101 Morning".
public class Group
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    public int TeacherId { get; set; }
    public User? Teacher { get; set; }

    public List<GroupMember> Members { get; set; } = new();
    public List<Homework> Homeworks { get; set; } = new();
}

// Links a student to a group. The pair (GroupId, StudentId) is the primary key.
public class GroupMember
{
    public int GroupId { get; set; }
    public Group? Group { get; set; }

    public int StudentId { get; set; }
    public User? Student { get; set; }
}
