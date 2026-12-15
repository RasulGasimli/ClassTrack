using System.ComponentModel.DataAnnotations;

namespace ClassTrack.Api.Entities;

// A topic label for problems, for example "arrays" or "graphs". Names are unique.
public class Tag
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = "";

    public List<Problem> Problems { get; set; } = new();
}
