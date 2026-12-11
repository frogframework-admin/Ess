using CommunityToolkit.Mvvm.ComponentModel;

namespace EssApp.Models;

/// <summary>Satu permintaan penilaian 360 yang harus diisi karyawan sebagai penilai.</summary>
public class FeedbackRequest
{
    public string Name { get; init; } = string.Empty;
    public string SubjectName { get; init; } = string.Empty;
    public string Relationship { get; init; } = string.Empty;
    public DateTime? DueDate { get; init; }
    public bool Submitted { get; init; }
    public DateTime? SubmittedAt { get; init; }

    public bool IsOverdue => !Submitted && DueDate is { } d && d.Date < DateTime.Today;
    public string DueText => DueDate is { } d ? $"Batas {d:dd MMM yyyy}" : "Tanpa batas waktu";
    public string StatusText => Submitted ? "Terkirim" : IsOverdue ? "Terlambat" : "Perlu diisi";
}

/// <summary>Satu pertanyaan penilaian; <see cref="Score"/> 1–5 untuk Rating, hanya komentar untuk Comment.</summary>
public partial class FeedbackQuestion : ObservableObject
{
    public int QuestionNo { get; init; }
    public string Question { get; init; } = string.Empty;
    public string Competency { get; init; } = string.Empty;
    public bool IsRating { get; init; }
    public bool Required { get; init; }

    [ObservableProperty] private int? score;
    [ObservableProperty] private string comment = string.Empty;

    public IReadOnlyList<int> Scale { get; } = [1, 2, 3, 4, 5];

    public bool HasCompetency => !string.IsNullOrWhiteSpace(Competency);
    public string RequiredText => Required ? "Wajib diisi" : "Opsional";
}

public class FeedbackForm
{
    public FeedbackRequest Request { get; init; } = new();
    public string Instructions { get; init; } = string.Empty;
    public string OverallComment { get; init; } = string.Empty;
    public List<FeedbackQuestion> Questions { get; init; } = [];
}

public record FeedbackAnswerInput(int QuestionNo, int? Score, string? Comment);

public class FeedbackQuestionResult
{
    public int QuestionNo { get; init; }
    public string Question { get; init; } = string.Empty;
    public string Competency { get; init; } = string.Empty;
    public decimal? Self { get; init; }
    public decimal? Manager { get; init; }
    public decimal? Peers { get; init; }
    public decimal? DirectReports { get; init; }
    public decimal? InternalCustomers { get; init; }
    public decimal? Others { get; init; }
    public decimal? Gap { get; init; }

    public string ScoresText
    {
        get
        {
            var parts = new List<string>();
            void Add(string label, decimal? v) { if (v is { } x) parts.Add($"{label} {x:0.0}"); }
            Add("Diri", Self); Add("Atasan", Manager); Add("Rekan", Peers);
            Add("Bawahan", DirectReports); Add("Pelanggan internal", InternalCustomers); Add("Lainnya", Others);
            return parts.Count == 0 ? "Belum ada skor" : string.Join(" · ", parts);
        }
    }

    public string GapText => Gap is { } g ? $"Selisih diri vs penilai lain: {g:+0.0;-0.0;0.0}" : string.Empty;
    public bool HasGap => Gap is not null;
}

public class FeedbackResult
{
    public string Name { get; init; } = string.Empty;
    public string Cycle { get; init; } = string.Empty;
    public DateTime? ClosedAt { get; init; }
    public int Responses { get; init; }
    public decimal? OverallSelf { get; init; }
    public decimal? OverallManager { get; init; }
    public decimal? OverallOthers { get; init; }
    public string Notes { get; init; } = string.Empty;
    public string Comments { get; init; } = string.Empty;
    public List<FeedbackQuestionResult> Questions { get; init; } = [];

    public string Title => string.IsNullOrWhiteSpace(Cycle) ? Name : Cycle;
    public string ClosedText => ClosedAt is { } d ? $"Ditutup {d:dd MMM yyyy}" : "Ditutup";
    public string ResponsesText => $"{Responses} penilai mengirim";
    public string OverallText
    {
        get
        {
            var parts = new List<string>();
            if (OverallSelf is { } s) parts.Add($"Diri {s:0.0}");
            if (OverallManager is { } m) parts.Add($"Atasan {m:0.0}");
            if (OverallOthers is { } o) parts.Add($"Lainnya {o:0.0}");
            return parts.Count == 0 ? "Belum ada skor" : "Rata-rata: " + string.Join(" · ", parts);
        }
    }
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
    public bool HasComments => !string.IsNullOrWhiteSpace(Comments);
}
