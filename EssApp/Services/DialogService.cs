namespace EssApp.Services;

public interface IDialogService
{
    Task AlertAsync(string title, string message, string cancel = "OK");
    Task<bool> ConfirmAsync(string title, string message, string accept = "Ya", string cancel = "Batal");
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
}
