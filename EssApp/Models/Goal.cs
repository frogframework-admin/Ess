using CommunityToolkit.Mvvm.ComponentModel;

namespace EssApp.Models;

public enum GoalScope { Mine, Team, Company }

public static class GoalDisplay
{
    public static string ToServerValue(this GoalScope scope) => scope switch
    {
        GoalScope.Team => "team",
        GoalScope.Company => "company",
        _ => "mine"
    };

    public static string ToStatusName(string? status) => status switch
    {
        "Draft" => "Draft",
        "Active" => "In progress",
        "Achieved" => "Achieved",
        "Missed" => "Missed",
        "Cancelled" => "Cancelled",
        _ => status ?? string.Empty
    };

    public static string ToConfidenceName(string? confidence) => confidence switch
    {
        "On track" => "On track",
        "At risk" => "At risk",
        "Off track" => "Off track",
        _ => confidence ?? string.Empty
    };
}

public class GoalKeyResult
{
    public int Index { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Direction { get; init; } = "Increase";
    public decimal StartValue { get; init; }
    public decimal TargetValue { get; init; }
    public decimal CurrentValue { get; init; }
    public string Unit { get; init; } = string.Empty;
    public bool IsDone { get; init; }
    public decimal Weight { get; init; }
    public decimal Progress { get; init; }
    public string Confidence { get; init; } = "On track";
    public string LatestUpdate { get; init; } = string.Empty;

    public bool IsMilestone => Direction == "Milestone";
    public double ProgressFraction => (double)Math.Clamp(Progress, 0m, 100m) / 100d;
    public string ProgressText => $"{Progress:0.#}%";
    public string WeightText => $"Weight {Weight:0.#}%";
    public string ConfidenceName => GoalDisplay.ToConfidenceName(Confidence);
    public bool HasLatestUpdate => !string.IsNullOrWhiteSpace(LatestUpdate);

    public string MeasureText
    {
        get
        {
            if (IsMilestone) return IsDone ? "Milestone reached" : "Milestone not reached";
            var unit = string.IsNullOrWhiteSpace(Unit) ? string.Empty : " " + Unit;
            return $"{CurrentValue:0.##}{unit} of target {TargetValue:0.##}{unit} (start {StartValue:0.##}{unit})";
        }
    }
}

public partial class Goal : ObservableObject
{
    public string Name { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Period { get; init; } = string.Empty;
    public string Level { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public decimal Progress { get; init; }
    public string EmployeeName { get; init; } = string.Empty;
    public DateTime? StartDate { get; init; }
    public DateTime? EndDate { get; init; }
    public string? ParentTitle { get; init; }
    public List<GoalKeyResult> KeyResults { get; init; } = [];

    /// <summary>Milik pengguna sendiri; hanya sasaran sendiri yang bisa di-check-in.</summary>
    public bool IsMine { get; set; }

    public bool IsClosed => Status is "Achieved" or "Missed" or "Cancelled";
    public bool CanCheckIn => IsMine && !IsClosed;
    public double ProgressFraction => (double)Math.Clamp(Progress, 0m, 100m) / 100d;
    public string ProgressText => $"{Progress:0.#}%";
    public string StatusName => GoalDisplay.ToStatusName(Status);
    public string LevelName => Level switch { "Company" => "Company", "Department" => "Department", "Individual" => "Individual", _ => Level };
    public string Subtitle => $"{Period} · {LevelName} · {StatusName}";
    public string DateRangeText => StartDate is { } s && EndDate is { } e ? $"{s:dd MMM yyyy} – {e:dd MMM yyyy}" : string.Empty;
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public bool HasParent => !string.IsNullOrWhiteSpace(ParentTitle);
    public string ParentText => $"Aligned with: {ParentTitle}";
    public bool ShowOwner => !IsMine;
}

public record GoalCheckIn(decimal? CurrentValue, bool? IsDone, string? Confidence, string? LatestUpdate);
