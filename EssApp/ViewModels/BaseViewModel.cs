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
    protected async Task RunAsync(Func<Task> action, string errorTitle = "Gagal")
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
            await Dialog.AlertAsync("Sesi berakhir", "Silakan masuk kembali.");
            await Shell.Current.GoToAsync(AppShell.Routes.Login);
        }
        catch (HttpRequestException)
        {
            await Dialog.AlertAsync("Koneksi bermasalah", "Tidak dapat terhubung ke server. Periksa koneksi internet Anda.");
        }
        catch (TaskCanceledException)
        {
            await Dialog.AlertAsync("Waktu habis", "Server tidak merespons. Silakan coba lagi.");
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
