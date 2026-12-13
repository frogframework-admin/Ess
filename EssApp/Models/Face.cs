namespace EssApp.Models;

/// <summary>Status registrasi wajah karyawan dan kebijakan HR (GET /api/ess/v1/face).</summary>
public sealed class FaceStatus
{
    /// <summary>HR mewajibkan pencocokan wajah saat absen (ess_require_face).</summary>
    public bool Required { get; init; }
    public decimal MinScore { get; init; } = 0.8m;
    /// <summary>none, pending, active, atau rejected.</summary>
    public string Status { get; init; } = "none";
    /// <summary>Nama Face Registration yang aktif (sudah diverifikasi HR), bila ada.</summary>
    public string? ActiveRegistration { get; init; }
    public IReadOnlyList<FaceRegistrationItem> Registrations { get; init; } = [];

    public bool IsActive => Status == "active";
    public bool IsPending => Status == "pending";
    public bool CanRegister => Status is "none" or "rejected" or "active";

    public string StatusText => Status switch
    {
        "active" => "Active — your face is verified for attendance",
        "pending" => "Waiting for HR verification",
        "rejected" => "Rejected by HR — please register again",
        _ => "Not registered",
    };
}

public sealed class FaceRegistrationItem
{
    public string Name { get; init; } = string.Empty;
    public string? State { get; init; }
    public string? ModelVersion { get; init; }
    public DateTimeOffset? Created { get; init; }
}

/// <summary>Template wajah aktif (embedding) untuk dicocokkan di perangkat (GET /api/ess/v1/face/template).</summary>
public sealed record FaceTemplate(string Registration, string? ModelName, string? ModelVersion, string? Sha256, double[] Template);

/// <summary>Hasil pencocokan wajah yang dikirim bersama absen.</summary>
/// <param name="Score">0–1; 0.8 = ambang resmi model (lihat FaceEngine.ScoreFromCosine).</param>
public sealed record FaceMatch(decimal Score, string Registration, string ModelVersion, decimal? Liveness);

public sealed record FaceRegistrationRequest(
    IReadOnlyList<ReceiptFile> Photos,
    double[] Template,
    string ModelName,
    string ModelVersion,
    bool Consent,
    decimal? QualityScore,
    decimal? LivenessScore);
