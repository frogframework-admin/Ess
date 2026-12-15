using System.Text.Json.Serialization;

namespace EssApp.Models;

public class Employee
{
    public int Id { get; set; }
    public string EmployeeNo { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string ManagerName { get; set; } = string.Empty;
    public int? ManagerId { get; set; }
    public bool IsManager { get; set; }
    public DateTime JoinDate { get; set; }
    public string? PhotoUrl { get; set; }

    [JsonIgnore]
    public string FirstName =>
        FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? FullName;

    [JsonIgnore]
    public string Initials =>
        string.Concat(FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                              .Take(2)
                              .Select(p => char.ToUpperInvariant(p[0])));

    [JsonIgnore]
    public string YearsOfServiceText
    {
        get
        {
            var today = DateTime.Today;
            var months = (today.Year - JoinDate.Year) * 12 + today.Month - JoinDate.Month;
            if (today.Day < JoinDate.Day) months--;
            months = Math.Max(0, months);
            return $"{months / 12} yr {months % 12} mo";
        }
    }
}

public record UpdateProfileRequest(string Phone, string Address);

public class AuthResult
{
    public string Token { get; set; } = string.Empty;
    /// <summary>Refresh token (null bila backend tidak menyediakannya, mis. mode mock).</summary>
    public string? RefreshToken { get; set; }
    public DateTime ExpiresAt { get; set; }
    public Employee Employee { get; set; } = new();
}

public class Announcement
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTime PublishedAt { get; set; }
    public bool RequireAcknowledgment { get; set; }
    public bool Acknowledged { get; set; }

    [JsonIgnore] public bool CanAcknowledge => RequireAcknowledgment && !Acknowledged;

    [JsonIgnore]
    public string DateText => PublishedAt.ToString("dd MMMM yyyy");
}

public class Subordinate
{
    public string Employee { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? PreferredName { get; set; }
    public string? JobTitle { get; set; }
    public string? Position { get; set; }
    public string? OrganizationUnit { get; set; }
    public string? Company { get; set; }
    public string? Location { get; set; }
    public string Status { get; set; } = "Active";
    public string? WorkEmail { get; set; }
    public string? Mobile { get; set; }
    public string? ReportsTo { get; set; }
    public string? PhotoUrl { get; set; }

    [JsonIgnore]
    public string Initials =>
        string.Concat(FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(p => char.ToUpperInvariant(p[0])));

    [JsonIgnore]
    public string Subtitle =>
        string.Join(" • ", new[] { JobTitle, OrganizationUnit }.Where(s => !string.IsNullOrWhiteSpace(s)));

    [JsonIgnore]
    public string ContactText =>
        string.Join(" • ", new[] { WorkEmail, Mobile }.Where(s => !string.IsNullOrWhiteSpace(s)));

    [JsonIgnore]
    public bool HasContact => !string.IsNullOrWhiteSpace(ContactText);
}

public record SubordinatesPage(int Total, int Skip, int Take, bool HasMore, IReadOnlyList<Subordinate> Items);

public class WhoIsAwayItem
{
    public string Employee { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Position { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public bool HalfDay { get; set; }
    public string? PhotoUrl { get; set; }

    [JsonIgnore]
    public string Initials =>
        string.Concat(FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(p => char.ToUpperInvariant(p[0])));

    [JsonIgnore]
    public string Subtitle =>
        string.Join(" • ", new[] { Employee, Position }.Where(s => !string.IsNullOrWhiteSpace(s)));

    [JsonIgnore]
    public string DetailLine =>
        string.Join(" • ", new[] { Detail, PeriodText }.Where(s => !string.IsNullOrWhiteSpace(s)));

    [JsonIgnore]
    public string PeriodText =>
        string.IsNullOrWhiteSpace(From) ? string.Empty
        : From == To ? (HalfDay ? $"{From} (Half day)" : From)
        : $"{From} → {To}";
}

public record WhoIsAwayPage(
    string Date,
    string Scope,
    bool CompanyWide,
    int Total,
    int Skip,
    int Take,
    bool HasMore,
    IReadOnlyList<WhoIsAwayItem> Items);
