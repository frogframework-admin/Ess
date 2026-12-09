using CommunityToolkit.Mvvm.ComponentModel;
using EssApp.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EssApp.ViewModels;

public abstract partial class BaseViewModel : ObservableObject
{
    protected readonly IDialogService Dialog;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool isBusy;

    [ObservableProperty]
    private bool isRefreshing;

    public bool IsNotBusy => !IsBusy;

    protected BaseViewModel(IDialogService dialog) => Dialog = dialog;

    /// <summary>
    /// Menjalankan aksi async dengan indikator loading dan penanganan error terpusat.
    /// </summary>
    protected async Task RunAsync(Func<Task> action, string errorTitle = "Error")
    {
        if (IsBusy)
        {
            IsRefreshing = false;
            return;
        }

        try
        {
            IsBusy = true;
            await action();
        }
        catch (UnauthorizedAccessException)
        {
            var auth = IPlatformApplication.Current?.Services.GetService<IAuthService>();
            if (auth is not null) await auth.LogoutAsync();
            await Dialog.AlertAsync("Session expired", "Please sign in again.");
            await Shell.Current.GoToAsync(AppShell.Routes.Login);
        }
        catch (HttpRequestException)
        {
            await Dialog.AlertAsync("Connection error", "Unable to reach the server. Please check your internet connection.");
        }
        catch (TaskCanceledException)
        {
            await Dialog.AlertAsync("Request timed out", "The server did not respond. Please try again.");
        }
        catch (Exception ex)
        {
            await Dialog.AlertAsync(errorTitle, ex.Message);
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }
}
