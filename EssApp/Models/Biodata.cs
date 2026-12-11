using CommunityToolkit.Mvvm.ComponentModel;

namespace EssApp.Models;

/// <summary>Satu kolom biodata yang boleh diajukan perubahannya. Kolom tabel (rekening, tanggungan, dll.) belum bisa diedit di aplikasi.</summary>
public partial class BiodataField : ObservableObject
{
    public string Field { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string Type { get; init; } = "Data";
    public List<string> Options { get; init; } = [];
    public string CurrentValue { get; init; } = string.Empty;

    [ObservableProperty] private string newValue = string.Empty;

    public bool IsTable => Type == "Table";
    public bool IsEditable => !IsTable;
    public bool IsSelect => Type == "Select" && Options.Count > 0;
    public bool IsMultiline => Type == "Text";
    public bool IsPlainText => IsEditable && !IsSelect && !IsMultiline;
    public Keyboard InputKeyboard => Type switch
    {
        "Email" => Keyboard.Email,
        "Phone" => Keyboard.Telephone,
        _ => Field is "nik" or "npwp" or "bpjs_health_no" or "bpjs_employment_no" ? Keyboard.Numeric : Keyboard.Text
    };

    public string CurrentText => string.IsNullOrWhiteSpace(CurrentValue) ? "(empty)" : CurrentValue;
    public string TableNote => "This section is a list and can't be changed in the app yet. Contact HR or submit a request through the web portal.";

    /// <summary>Terisi dan berbeda dari nilai sekarang; hanya kolom seperti ini yang dikirim.</summary>
    public bool IsChanged => IsEditable && !string.IsNullOrWhiteSpace(NewValue) &&
                             !string.Equals(NewValue.Trim(), CurrentValue.Trim(), StringComparison.Ordinal);
}

public class BiodataCategory
{
    public string Name { get; init; } = string.Empty;
    public bool AttachmentRequired { get; init; }
    public List<BiodataField> Fields { get; init; } = [];

    public string DisplayName => Name switch
    {
        "Contact & address" => "Contact & address",
        "Marital status & dependents" => "Marital status & dependents",
        "Bank account" => "Bank account",
        "Identity numbers" => "Identity numbers",
        _ => Name
    };

    public bool HasEditableFields => Fields.Any(f => f.IsEditable);
    public override string ToString() => DisplayName;
}

public class BiodataChange
{
    public string Label { get; init; } = string.Empty;
    public string CurrentValue { get; init; } = string.Empty;
    public string NewValue { get; init; } = string.Empty;
    public string Text => $"{Label}: {(string.IsNullOrWhiteSpace(CurrentValue) ? "(empty)" : CurrentValue)} → {(string.IsNullOrWhiteSpace(NewValue) ? "(empty)" : NewValue)}";
}

public class BiodataChangeRequest
{
    public string Name { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
    public LeaveStatus Status { get; init; }
    public DateTime? CreatedAt { get; init; }
    public List<BiodataChange> Changes { get; init; } = [];

    public string CategoryName => new BiodataCategory { Name = Category }.DisplayName;
    public string StatusName => Status.ToDisplayName();
    public bool CanWithdraw => Status == LeaveStatus.Pending;
    public string CreatedText => CreatedAt is { } d ? d.ToString("dd MMM yyyy") : string.Empty;
    public string ChangesText => string.Join("\n", Changes.Select(c => c.Text));
}

public record NewBiodataChangeRequest(
    string Category,
    IReadOnlyDictionary<string, string> Changes,
    string? Reason,
    ReceiptFile? Attachment);
