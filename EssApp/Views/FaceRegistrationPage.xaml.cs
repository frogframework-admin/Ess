using EssApp.ViewModels;

namespace EssApp.Views;

public partial class FaceRegistrationPage : ContentPage
{
    private readonly FaceRegistrationViewModel _vm;

    public FaceRegistrationPage(FaceRegistrationViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadAsync();
    }

    private void OnConsentTapped(object? sender, TappedEventArgs e) => _vm.Consent = !_vm.Consent;
}
