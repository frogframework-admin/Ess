using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class FeedbackListViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public ObservableCollection<FeedbackRequest> Requests { get; } = new();
    public ObservableCollection<FeedbackResult> Results { get; } = new();

    [ObservableProperty] private bool hasRequests;
    [ObservableProperty] private bool hasResults;

    public FeedbackListViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var requests = await _api.GetFeedbackRequestsAsync();
        Requests.Clear();
        foreach (var r in requests) Requests.Add(r);
        HasRequests = Requests.Count > 0;

        // Hasil hanya ada setelah siklus ditutup; kegagalan memuatnya tidak boleh menyembunyikan permintaan.
        try
        {
            var results = await _api.GetFeedbackResultsAsync();
            Results.Clear();
            foreach (var r in results) Results.Add(r);
        }
        catch (Exception ex) when (ex is not UnauthorizedAccessException)
        {
            Results.Clear();
        }
        HasResults = Results.Count > 0;
    }

    [RelayCommand]
    private Task OpenRequestAsync(FeedbackRequest? request) =>
        request is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync(AppShell.Routes.FeedbackForm, new Dictionary<string, object> { ["Name"] = request.Name });

    [RelayCommand]
    private Task OpenResultAsync(FeedbackResult? result) =>
        result is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync(AppShell.Routes.FeedbackResult, new Dictionary<string, object> { ["Result"] = result });
}

public partial class FeedbackFormViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;
    private string _name = string.Empty;

    [ObservableProperty] private FeedbackRequest? request;
    [ObservableProperty] private string instructions = string.Empty;
    [ObservableProperty] private string overallComment = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanEdit))] private bool isSubmitted;

    public bool CanEdit => !IsSubmitted;

    public ObservableCollection<FeedbackQuestion> Questions { get; } = new();

    public FeedbackFormViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Name", out var v) && v is string name)
        {
            _name = name;
            _ = RunAsync(async () => Apply(await _api.GetFeedbackFormAsync(name)));
        }
    }

    private void Apply(FeedbackForm form)
    {
        Request = form.Request;
        Instructions = form.Instructions;
        OverallComment = form.OverallComment;
        IsSubmitted = form.Request.Submitted;
        Questions.Clear();
        foreach (var q in form.Questions) Questions.Add(q);
    }

    private List<FeedbackAnswerInput> Answers() =>
        Questions.Select(q => new FeedbackAnswerInput(
            q.QuestionNo,
            q.IsRating ? q.Score : null,
            string.IsNullOrWhiteSpace(q.Comment) ? null : q.Comment.Trim())).ToList();

    [RelayCommand]
    private Task SaveDraftAsync() => RunAsync(async () =>
    {
        Apply(await _api.SaveFeedbackAsync(_name, Answers(), NullIfBlank(OverallComment), false));
        await Dialog.AlertAsync("Tersimpan", "Jawaban disimpan sebagai draf. Anda bisa melanjutkannya nanti.");
    });

    [RelayCommand]
    private async Task SubmitAsync()
    {
        var missing = Questions.Where(q => q.Required && (q.IsRating ? q.Score is null : string.IsNullOrWhiteSpace(q.Comment))).ToList();
        if (missing.Count > 0)
        {
            await Dialog.AlertAsync("Belum lengkap",
                $"{missing.Count} pertanyaan wajib belum dijawab (mulai dari nomor {missing[0].QuestionNo}).");
            return;
        }

        var ok = await Dialog.ConfirmAsync("Kirim penilaian",
            "Setelah dikirim, jawaban tidak dapat diubah. Kirim sekarang?", "Kirim", "Batal");
        if (!ok) return;

        await RunAsync(async () =>
        {
            Apply(await _api.SaveFeedbackAsync(_name, Answers(), NullIfBlank(OverallComment), true));
            await Dialog.AlertAsync("Terkirim", "Terima kasih. Penilaian Anda sudah dikirim.");
            await Shell.Current.GoToAsync("..");
        });
    }

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

public partial class FeedbackResultViewModel : BaseViewModel, IQueryAttributable
{
    [ObservableProperty] private FeedbackResult? result;

    public FeedbackResultViewModel(IDialogService dialog) : base(dialog) { }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Result", out var v) && v is FeedbackResult r) Result = r;
    }
}
