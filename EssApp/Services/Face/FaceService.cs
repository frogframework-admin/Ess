using System.Text.Json;
using EssApp.Models;

namespace EssApp.Services.Face;

/// <summary>
/// Pengenalan wajah di perangkat untuk absen. Model ONNX dibaca dari paket aplikasi (Resources/Raw/models),
/// template wajah yang sudah diverifikasi HR disimpan di SecureStorage agar tetap bisa dicocokkan saat sinyal buruk.
/// Keputusan akhir tetap di server: skor dari HP hanya sinyal, server menghitung ulang dari foto absen.
/// </summary>
public sealed class FaceService(IEssApiService api)
{
    private const string TemplateKey = "ess_face_template";
    private readonly SemaphoreSlim _gate = new(1, 1);
    private FaceEngine? _engine;
    private bool _modelsMissing;

    /// <summary>Memuat model sekali (±10 MB). Null bila file model belum disertakan di build.</summary>
    public async Task<FaceEngine?> GetEngineAsync()
    {
        if (_engine is not null || _modelsMissing) return _engine;
        await _gate.WaitAsync();
        try
        {
            if (_engine is not null || _modelsMissing) return _engine;
            var detector = await ReadAssetAsync($"models/{FaceEngine.DetectorFile}");
            var recognizer = await ReadAssetAsync($"models/{FaceEngine.RecognizerFile}");
            if (detector is null || recognizer is null)
            {
                _modelsMissing = true;
                return null;
            }
            _engine = await Task.Run(() => new FaceEngine(detector, recognizer));
            return _engine;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static async Task<byte[]?> ReadAssetAsync(string name)
    {
        try
        {
            await using var stream = await FileSystem.OpenAppPackageFileAsync(name);
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            return ms.ToArray();
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Menganalisis satu foto di thread latar (inferensi ±100–300 ms di HP kelas menengah).</summary>
    public async Task<FaceAnalysis> AnalyzeAsync(byte[] photo, bool allowMultipleFaces = true)
    {
        var engine = await GetEngineAsync()
                     ?? throw new InvalidOperationException("Face recognition is not available in this build of the app.");
        return await Task.Run(() => engine.Analyze(photo, allowMultipleFaces));
    }

    public static string Describe(FaceProblem problem) => problem switch
    {
        FaceProblem.NoFace => "No face was found. Face the camera in good lighting and try again.",
        FaceProblem.MultipleFaces => "More than one face is visible. Make sure only you are in the photo.",
        FaceProblem.FaceTooSmall => "Your face is too far away. Fill the oval guide with your face.",
        FaceProblem.LowConfidence => "Your face is not clear enough. Avoid backlight and hold the phone still.",
        FaceProblem.InvalidImage => "The camera returned an invalid photo. Please try again.",
        _ => string.Empty,
    };

    // ------------------------------------------------------------------ template

    /// <summary>
    /// Template aktif: diambil dari server bila online (dan disimpan), atau dari cache bila offline.
    /// Null bila karyawan belum punya registrasi wajah yang aktif.
    /// </summary>
    public async Task<FaceTemplate?> GetTemplateAsync(FaceStatus? status)
    {
        if (status is not null)
        {
            if (status.ActiveRegistration is null)
            {
                SecureStorage.Default.Remove(TemplateKey);
                return null;
            }
            var cached = await ReadCachedAsync();
            if (cached is not null && cached.Registration == status.ActiveRegistration && cached.ModelVersion == FaceEngine.ModelVersion)
                return cached;
            try
            {
                var fresh = await api.GetFaceTemplateAsync();
                if (fresh is not null) await SecureStorage.Default.SetAsync(TemplateKey, JsonSerializer.Serialize(fresh));
                return fresh;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                return cached;
            }
        }
        return await ReadCachedAsync();
    }

    private static async Task<FaceTemplate?> ReadCachedAsync()
    {
        try
        {
            var json = await SecureStorage.Default.GetAsync(TemplateKey);
            return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<FaceTemplate>(json);
        }
        catch
        {
            return null; // keystore direset / data rusak: anggap tidak ada cache
        }
    }

    public static void ClearCache() => SecureStorage.Default.Remove(TemplateKey);

    /// <summary>Mencocokkan wajah di foto absen dengan template. Melempar dengan pesan siap tampil bila wajah tidak terbaca.</summary>
    public async Task<FaceMatch> MatchAsync(byte[] photo, FaceTemplate template)
    {
        if (template.ModelVersion != FaceEngine.ModelVersion)
            throw new InvalidOperationException("Your registered face was made with another version of the app. Please register your face again.");
        var analysis = await AnalyzeAsync(photo);
        if (analysis.Embedding is null) throw new InvalidOperationException(Describe(analysis.Problem));
        var cosine = FaceEngine.Cosine(analysis.Embedding.Vector, template.Template);
        return new FaceMatch(FaceEngine.ScoreFromCosine(cosine), template.Registration, FaceEngine.ModelVersion, Liveness: null);
    }
}
