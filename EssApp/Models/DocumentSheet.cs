using System.Text.Json.Serialization;

namespace EssApp.Models;

/// <summary>
/// Complete read-only document sheet returned by <c>GET /api/ess/v1/documents/{doctype}/{name}/sheet</c>,
/// mirroring the Web Inbox reading pane (stacked sections, child tables, attachments, workflow stepper, and history).
/// </summary>
public class DocumentSheet
{
    public string DocType { get; set; } = string.Empty;
    public string DocTypeTitle { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public int DocStatus { get; set; }
    public string Tone { get; set; } = "neutral";
    public string? Party { get; set; }
    public string? Amount { get; set; }
    public string? Owner { get; set; }
    public DateTimeOffset? Created { get; set; }
    public DateTimeOffset? Modified { get; set; }
    public DocumentSheetWorkflow? Workflow { get; set; }
    public List<DocumentSheetSection> Sections { get; set; } = [];
    public List<DocumentSheetAttachment> Attachments { get; set; } = [];
    public List<DocumentSheetTimelineItem> Timeline { get; set; } = [];
    public List<DocumentSheetAction> Actions { get; set; } = [];

    [JsonIgnore] public bool HasParty => !string.IsNullOrWhiteSpace(Party);
    [JsonIgnore] public bool HasAmount => !string.IsNullOrWhiteSpace(Amount);
    [JsonIgnore] public bool HasWorkflow => Workflow is not null && (Workflow.Steps.Count > 0 || Workflow.WaitingOn.Count > 0);
    [JsonIgnore] public bool HasAttachments => Attachments.Count > 0;
    [JsonIgnore] public bool HasTimeline => Timeline.Count > 0;
    [JsonIgnore] public bool HasActions => Actions.Count > 0;
    [JsonIgnore] public string ModifiedText => Modified is { } m ? $"Modified {m.LocalDateTime:dd MMM yyyy, HH:mm}" : string.Empty;
}

public class DocumentSheetWorkflow
{
    public bool IsFinalized { get; set; }
    public List<DocumentSheetStep> Steps { get; set; } = [];
    public List<DocumentSheetApprover> WaitingOn { get; set; } = [];

    [JsonIgnore] public bool HasSteps => Steps.Count > 1;
    [JsonIgnore] public bool HasWaitingOn => WaitingOn.Count > 0;
}

public class DocumentSheetStep
{
    public string State { get; set; } = string.Empty;
    public bool IsCurrent { get; set; }
    public bool IsCompleted { get; set; }
    public bool IsNegative { get; set; }
    public bool IsFinalDone { get; set; }

    [JsonIgnore] public bool IsDone => IsCompleted || IsFinalDone;
    [JsonIgnore] public bool IsActive => IsCurrent && !IsDone && !IsNegative;
    [JsonIgnore] public string Symbol => IsNegative ? "✕" : IsDone ? "✓" : IsActive ? "●" : "○";
}

public class DocumentSheetApprover
{
    public string DisplayName { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public string Kind { get; set; } = "role";

    [JsonIgnore] public string Label => string.IsNullOrWhiteSpace(Detail) ? DisplayName : $"{DisplayName} ({Detail})";
}

public class DocumentSheetSection
{
    public string? Title { get; set; }
    public string? TabTitle { get; set; }
    public List<DocumentSheetField> Fields { get; set; } = [];
    public List<DocumentSheetTable> Tables { get; set; } = [];

    [JsonIgnore] public bool HasTitle => !string.IsNullOrWhiteSpace(Title);
    [JsonIgnore] public bool HasFields => Fields.Count > 0;
    [JsonIgnore] public bool HasTables => Tables.Count > 0;
}

public class DocumentSheetField
{
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Type { get; set; } = "Data";
    public string? Badge { get; set; }
    public string Value { get; set; } = "—";
    public string? FileUrl { get; set; }
    public string? FileName { get; set; }
    public bool IsImage { get; set; }

    [JsonIgnore] public bool HasBadge => !string.IsNullOrWhiteSpace(Badge);
    [JsonIgnore] public bool HasFile => !string.IsNullOrWhiteSpace(FileUrl);
}

public class DocumentSheetTable
{
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public List<DocumentSheetRow> Rows { get; set; } = [];

    [JsonIgnore] public bool HasRows => Rows.Count > 0;
    [JsonIgnore] public bool IsEmpty => Rows.Count == 0;
}

public class DocumentSheetRow
{
    public int RowNumber { get; set; }
    public List<DocumentSheetCell> Cells { get; set; } = [];

    [JsonIgnore] public string Header => $"Item #{RowNumber}";
}

public class DocumentSheetCell
{
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Type { get; set; } = "Data";
    public string Value { get; set; } = "—";
    public string? FileUrl { get; set; }
    public string? FileName { get; set; }
    public bool IsImage { get; set; }

    [JsonIgnore] public bool HasFile => !string.IsNullOrWhiteSpace(FileUrl);
}

public class DocumentSheetAttachment
{
    public string Id { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Size { get; set; }
    public string UploadedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public string Url { get; set; } = string.Empty;

    [JsonIgnore]
    public string MetaText => $"{FormatBytes(Size)} · {UploadedBy} · {CreatedAt.LocalDateTime:dd MMM yyyy}";

    private static string FormatBytes(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / (1024.0 * 1024):0.#} MB",
    };
}

public class DocumentSheetTimelineItem
{
    public string Actor { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? FromState { get; set; }
    public string? ToState { get; set; }
    public string? Text { get; set; }
    public DateTimeOffset At { get; set; }
    public bool IsWorkflowStep { get; set; }

    [JsonIgnore] public bool HasText => !string.IsNullOrWhiteSpace(Text);
    [JsonIgnore]
    public string HeaderText => IsWorkflowStep && !string.IsNullOrWhiteSpace(ToState)
        ? $"{Actor} · {Action} ({FromState} → {ToState})"
        : $"{Actor} · {Action}";
    [JsonIgnore] public string TimeText => At.LocalDateTime.ToString("dd MMM yyyy, HH:mm");
}

public class DocumentSheetAction
{
    public string Action { get; set; } = string.Empty;
    public string ToState { get; set; } = string.Empty;
    public bool RequireComment { get; set; }
    public string Tone { get; set; } = "neutral";
    public string Kind { get; set; } = "neutral";

    [JsonIgnore] public bool IsPositive => Tone == "positive" || Kind == "approve";
    [JsonIgnore] public bool IsNegative => Tone == "negative" || Kind == "reject";
}
