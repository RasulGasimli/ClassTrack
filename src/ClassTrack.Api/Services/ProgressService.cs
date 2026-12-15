using ClassTrack.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ClassTrack.Api.Services;

public record StudentProgress(int StudentId, string FullName, int Completed, int Assigned, double Percent);

public record HomeworkProgress(int HomeworkId, string Title, DateTime DueDateUtc, int ProblemCount,
    int Completed, int Possible, double Percent);

public record GroupProgress(int GroupId, string GroupName, int TeacherId, int StudentCount, double OverallPercent,
    List<StudentProgress> Students, List<HomeworkProgress> Homeworks);

// Works out completion numbers for a group (FR-07). Used by the progress page,
// the AI summary and the "low completion at deadline" business alert.
public class ProgressService
{
    private readonly AppDbContext db;

    public ProgressService(AppDbContext db)
    {
        this.db = db;
    }

    // Percent rounded to one decimal; 0 when nothing is assigned.
    public static double Percent(int completed, int total) =>
        total <= 0 ? 0 : Math.Round(100.0 * completed / total, 1);

    public async Task<GroupProgress?> GetGroupProgressAsync(int groupId)
    {
        var group = await db.Groups.AsNoTracking()
            .Include(g => g.Members).ThenInclude(m => m.Student)
            .Include(g => g.Homeworks).ThenInclude(h => h.Problems)
            .Include(g => g.Homeworks).ThenInclude(h => h.Completions)
            .AsSplitQuery()
            .FirstOrDefaultAsync(g => g.Id == groupId);

        if (group == null)
            return null;

        var memberIds = group.Members.Select(m => m.StudentId).ToHashSet();
        int studentCount = memberIds.Count;

        // Only count completions of current members for problems still in the homework.
        bool Counts(Entities.Homework h, Entities.Completion c) =>
            memberIds.Contains(c.StudentId) && h.Problems.Any(p => p.Id == c.ProblemId);

        var homeworks = group.Homeworks
            .OrderBy(h => h.DueDateUtc)
            .Select(h =>
            {
                int completed = h.Completions.Count(c => Counts(h, c));
                int possible = h.Problems.Count * studentCount;
                return new HomeworkProgress(h.Id, h.Title, DateUtil.AsUtc(h.DueDateUtc), h.Problems.Count,
                    completed, possible, Percent(completed, possible));
            })
            .ToList();

        int assignedPerStudent = group.Homeworks.Sum(h => h.Problems.Count);

        var students = group.Members
            .Where(m => m.Student != null)
            .Select(m =>
            {
                int completed = group.Homeworks.Sum(h => h.Completions.Count(c => c.StudentId == m.StudentId && Counts(h, c)));
                return new StudentProgress(m.StudentId, m.Student!.FullName, completed, assignedPerStudent,
                    Percent(completed, assignedPerStudent));
            })
            .OrderByDescending(s => s.Percent)
            .ThenBy(s => s.FullName)
            .ToList();

        int totalCompleted = homeworks.Sum(h => h.Completed);
        int totalPossible = homeworks.Sum(h => h.Possible);

        return new GroupProgress(group.Id, group.Name, group.TeacherId, studentCount,
            Percent(totalCompleted, totalPossible), students, homeworks);
    }
}

public static class DateUtil
{
    // SQL Server returns dates without a time zone; we always store UTC,
    // so mark them as UTC before sending them to the browser.
    public static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
