using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;
using EssApp.Services.Face;

namespace EssApp.ViewModels;

/// <summary>
/// Registrasi wajah: persetujuan karyawan, 3 foto wajah, embedding dihitung di HP lalu dikirim ke FrogFrame.
/// HR memverifikasi foto sebelum template dipakai untuk absen.
/// </summary>
public partial class FaceRegistrationViewModel : BaseViewModel
{
    private const int PhotoCount = 3;
    private readonly IEssApiService _api;
    private readonly FaceService _faces;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(CanRegister), nameof(IsRequiredText))]
    private FaceStatus? status;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RegisterCommand))]
    private bool consent;

    [ObservableProperty] private string progressText = string.Empty;

    public string StatusText => Status?.StatusText ?? "Loading…";
    public bool CanRegister => Status?.CanRegister ?? false;
    public string IsRequiredText => Status?.Required == true
        ? "Your company requires face verification when you clock in and out."
        : "Face verification is optional for your company at the moment.";

    public string ConsentText =>
        "I agree that my face photos and a face template (a list of numbers derived from my face) are processed " +
        "to verify my attendance. The template is stored encrypted, is only used for attendance, and can be removed " +
        "at my request through HR.";

    public FaceRegistrationViewModel(IEssApiService api, FaceService faces, IDialogService dialog) : base(dialog)
    {
        _api = api;
        _faces = faces;
    }

    public Task LoadAsync() => RunAsync(async () => Status = await _api.GetFaceStatusAsync());

    private bool CanStartRegistration() => Consent;

    [RelayCommand(CanExecute = nameof(CanStartRegistration))]
    private Task RegisterAsync() => RunAsync(async () =>
    {
        if (Status?.IsActive == true &&
            !await Dialog.ConfirmAsync("Register again?", "Your current registration stays active until HR verifies the new one.", "Continue", "Cancel"))
            return;

        var photos = new List<ReceiptFile>();
        var vectors = new List<float[]>();
        var quality = new List<float>();
        while (photos.Count < PhotoCount)
        {
            var step = photos.Count + 1;
            ProgressText = $"Photo {step} of {PhotoCount}" + (step > 1 ? " — turn your head very slightly" : string.Empty);
            ReceiptFile? photo;
            try
            {
                photo = await PunchPhoto.CaptureAsync($"Face {step}/{PhotoCount}");
            }
            catch (Exception ex) when (ex is PermissionException or FeatureNotSupportedException)
            {
                await Dialog.AlertAsync("Camera unavailable", "Allow camera access for this app, then try again.");
                return;
            }
            if (photo is null)
            {
                ProgressText = string.Empty;
                return; // dibatalkan
            }

            ProgressText = "Preparing face recognition…";
            if (await _faces.GetEngineAsync() is null)
            {
                ProgressText = string.Empty;
                await Dialog.AlertAsync("Not available", "Face recognition is not included in this build of the app. Please update the app.");
                return;
            }

            var analysis = await _faces.AnalyzeAsync(photo.Data, allowMultipleFaces: false);
            if (analysis.Embedding is null)
            {
                if (!await Dialog.ConfirmAsync("Photo not usable", $"{FaceService.Describe(analysis.Problem)}\n\nRetake this photo?", "Retake", "Cancel"))
                {
                    ProgressText = string.Empty;
                    return;
                }
                continue;
            }

            // Ketiga foto harus orang yang sama (mencegah foto orang lain terselip).
            if (vectors.Count > 0 &&
                FaceEngine.Cosine(analysis.Embedding.Vector, FaceEngine.Average(vectors)) < FaceEngine.CosineThreshold)
            {
                await Dialog.AlertAsync("Different face", "This photo does not look like the previous ones. Registration restarts from the first photo.");
                photos.Clear();
                vectors.Clear();
                quality.Clear();
                continue;
            }

            photos.Add(photo);
            vectors.Add(analysis.Embedding.Vector);
            quality.Add(analysis.Embedding.Face.Score);
        }

        ProgressText = "Sending to HR for verification…";
        await _api.RegisterFaceAsync(new FaceRegistrationRequest(
            photos,
            FaceEngine.Average(vectors),
            FaceEngine.ModelName,
            FaceEngine.ModelVersion,
            Consent,
            QualityScore: Math.Round((decimal)quality.Average(), 4),
            LivenessScore: null));
        FaceService.ClearCache();
        ProgressText = string.Empty;
        Consent = false;
        Status = await _api.GetFaceStatusAsync();
        await Dialog.AlertAsync("Face registered", "Your face was sent to HR. You can use it for attendance once HR has verified it.");
    });
}
