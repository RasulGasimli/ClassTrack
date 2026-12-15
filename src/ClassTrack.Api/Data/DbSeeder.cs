using ClassTrack.Api.Entities;
using Microsoft.AspNetCore.Identity;

namespace ClassTrack.Api.Data;

// Fills an empty database with demo data: 2 teachers, 6 students, groups,
// tags, problems, homework and some completions. Runs only when there are
// no users yet, so it never overwrites real data.
public static class DbSeeder
{
    public const string DemoPassword = "Demo123!";

    public static void Seed(AppDbContext db)
    {
        if (db.Users.Any())
            return;

        var hasher = new PasswordHasher<User>();
        User NewUser(string name, string email, string role)
        {
            var user = new User { FullName = name, Email = email, Role = role };
            user.PasswordHash = hasher.HashPassword(user, DemoPassword);
            return user;
        }

        // People
        var leyla = NewUser("Leyla Aliyeva", "leyla@classtrack.local", Roles.Teacher);
        var kamran = NewUser("Kamran Huseynov", "kamran@classtrack.local", Roles.Teacher);
        var nigar = NewUser("Nigar Mammadova", "nigar@classtrack.local", Roles.Student);
        var murad = NewUser("Murad Ismayilov", "murad@classtrack.local", Roles.Student);
        var aydan = NewUser("Aydan Karimova", "aydan@classtrack.local", Roles.Student);
        var elvin = NewUser("Elvin Rzayev", "elvin@classtrack.local", Roles.Student);
        var sabina = NewUser("Sabina Guliyeva", "sabina@classtrack.local", Roles.Student);
        var tural = NewUser("Tural Hasanov", "tural@classtrack.local", Roles.Student);
        db.Users.AddRange(leyla, kamran, nigar, murad, aydan, elvin, sabina, tural);

        // Tags
        var tagNames = new[]
        {
            "arrays", "strings", "hashing", "two-pointers", "sorting", "binary-search",
            "recursion", "dynamic-programming", "greedy", "graphs", "trees", "math"
        };
        var tags = tagNames.ToDictionary(n => n, n => new Tag { Name = n });
        db.Tags.AddRange(tags.Values);

        Problem NewProblem(User teacher, string title, string description, params string[] tagList) => new()
        {
            Title = title,
            Description = description,
            Teacher = teacher,
            Tags = tagList.Select(t => tags[t]).ToList()
        };

        // Problems (Leyla's bank)
        var twoSum = NewProblem(leyla, "Two Sum",
            "Given an array of integers and a target, return the indices of the two numbers that add up to the target. Aim for O(n) using a lookup table.",
            "arrays", "hashing");
        var reverseString = NewProblem(leyla, "Reverse a String In Place",
            "Reverse a character array in place using O(1) extra memory by swapping characters from both ends.",
            "strings", "two-pointers");
        var palindrome = NewProblem(leyla, "Valid Palindrome",
            "Check whether a sentence reads the same forwards and backwards, ignoring spaces, punctuation and letter case.",
            "strings", "two-pointers");
        var binarySearch = NewProblem(leyla, "Search in a Sorted Array",
            "Given a sorted array and a value, return its index or -1. The solution must run in O(log n).",
            "arrays", "binary-search");
        var mergeIntervals = NewProblem(leyla, "Merge Intervals",
            "Given a list of intervals, merge all overlapping intervals. Sort the intervals by start time first.",
            "arrays", "sorting");
        var activities = NewProblem(leyla, "Activity Selection",
            "Choose the maximum number of non-overlapping activities by always picking the one that finishes first.",
            "greedy", "sorting");
        var fibonacci = NewProblem(leyla, "Fibonacci with Memoization",
            "Compute the n-th Fibonacci number recursively, storing results that were already computed so each value is computed once.",
            "recursion", "dynamic-programming");
        var coinChange = NewProblem(leyla, "Coin Change",
            "Find the fewest coins needed to make an amount from given coin values, building the answer from smaller amounts.",
            "dynamic-programming");
        var treeDepth = NewProblem(leyla, "Maximum Depth of a Binary Tree",
            "Return the number of nodes on the longest path from the root of a binary tree down to a leaf.",
            "trees", "recursion");
        var gridPath = NewProblem(leyla, "Shortest Path in a Grid",
            "Find the length of the shortest path from the top-left to the bottom-right cell of a grid with walls, moving in 4 directions.",
            "graphs");
        var countPrimes = NewProblem(leyla, "Count Primes",
            "Count the prime numbers smaller than n using the Sieve of Eratosthenes.",
            "math", "arrays");

        // Problems (Kamran's bank)
        var anagrams = NewProblem(kamran, "Group Anagrams",
            "Group words that are anagrams of each other, using the sorted letters of each word as a key.",
            "strings", "hashing");
        var islands = NewProblem(kamran, "Number of Islands",
            "Count the islands in a grid of land and water cells, visiting connected land cells with DFS or BFS.",
            "graphs");

        db.Problems.AddRange(twoSum, reverseString, palindrome, binarySearch, mergeIntervals, activities,
            fibonacci, coinChange, treeDepth, gridPath, countPrimes, anagrams, islands);

        // Groups
        var morning = new Group { Name = "CS-101 Morning", Teacher = leyla };
        morning.Members.AddRange(new[] { nigar, murad, aydan, elvin }.Select(s => new GroupMember { Student = s }));
        var evening = new Group { Name = "CS-101 Evening", Teacher = leyla };
        evening.Members.AddRange(new[] { sabina, tural }.Select(s => new GroupMember { Student = s }));
        var dbGroup = new Group { Name = "Algorithms-201", Teacher = kamran };
        dbGroup.Members.AddRange(new[] { sabina, tural, nigar }.Select(s => new GroupMember { Student = s }));
        db.Groups.AddRange(morning, evening, dbGroup);

        // Homework
        var now = DateTime.UtcNow;
        var week1 = new Homework
        {
            Title = "Week 1: Arrays and Strings",
            Description = "Warm-up problems on arrays and strings.",
            Group = morning,
            DueDateUtc = now.AddDays(-2),
            LowCompletionAlertSent = true, // old demo homework: do not alert for it
            Problems = new List<Problem> { twoSum, reverseString, palindrome }
        };
        var week2 = new Homework
        {
            Title = "Week 2: Searching and Sorting",
            Description = "Binary search, sorting and a first greedy problem.",
            Group = morning,
            DueDateUtc = now.AddDays(5),
            Problems = new List<Problem> { binarySearch, mergeIntervals, activities }
        };
        var week3 = new Homework
        {
            Title = "Week 3: Recursion and DP",
            Description = "Recursion, memoization and trees.",
            Group = morning,
            DueDateUtc = now.AddDays(12),
            Problems = new List<Problem> { fibonacci, coinChange, treeDepth }
        };
        var eveningWeek1 = new Homework
        {
            Title = "Week 1: Arrays and Strings (Evening)",
            Description = "Same warm-up set for the evening group.",
            Group = evening,
            DueDateUtc = now.AddDays(3),
            Problems = new List<Problem> { twoSum, reverseString }
        };
        var graphsIntro = new Homework
        {
            Title = "Graphs Intro",
            Description = "Grid graphs and hashing practice.",
            Group = dbGroup,
            DueDateUtc = now.AddDays(4),
            Problems = new List<Problem> { anagrams, islands }
        };
        db.Homeworks.AddRange(week1, week2, week3, eveningWeek1, graphsIntro);

        // Completions: a realistic mix so progress pages have data.
        void Done(User student, Homework homework, Problem problem, int daysAgo) =>
            db.Completions.Add(new Completion
            {
                Student = student,
                Homework = homework,
                Problem = problem,
                CompletedAt = now.AddDays(-daysAgo)
            });

        Done(nigar, week1, twoSum, 5); Done(nigar, week1, reverseString, 4); Done(nigar, week1, palindrome, 3);
        Done(murad, week1, twoSum, 4); Done(murad, week1, reverseString, 3);
        Done(aydan, week1, twoSum, 3);
        Done(nigar, week2, binarySearch, 1); Done(nigar, week2, mergeIntervals, 0);
        Done(murad, week2, binarySearch, 0);
        Done(sabina, eveningWeek1, twoSum, 1);

        db.SaveChanges();
    }
}
