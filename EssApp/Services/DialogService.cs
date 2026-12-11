namespace EssApp.Services;

public interface IDialogService
{
    Task AlertAsync(string title, string message, string cancel = "OK");
    Task<bool> ConfirmAsync(string title, string message, string accept = "Ya", string cancel = "Batal");

    /// <summary>Meminta satu baris teks dari pengguna; null bila dibatalkan.</summary>
    Task<string?> PromptAsync(string title, string message, string accept = "Kirim", string cancel = "Batal", string? placeholder = null);
}

public class DialogService : IDialogService
{
    private static Page? CurrentPage =>
        Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;

    public Task AlertAsync(string title, string message, string cancel = "OK") =>
        MainThread.InvokeOnMainThreadAsync(() =>
            CurrentPage?.DisplayAlert(title, message, cancel) ?? Task.CompletedTask);

    public Task<bool> ConfirmAsync(string title, string message, string accept = "Ya", string cancel = "Batal") =>
        MainThread.InvokeOnMainThreadAsync(() =>
            CurrentPage?.DisplayAlert(title, message, accept, cancel) ?? Task.FromResult(false));

    public Task<string?> PromptAsync(string title, string message, string accept = "Kirim", string cancel = "Batal", string? placeholder = null) =>
        MainThread.InvokeOnMainThreadAsync(() =>
            CurrentPage?.DisplayPromptAsync(title, message, accept, cancel, placeholder, maxLength: 300) ?? Task.FromResult<string?>(null));
}
