using EssApp.ViewModels;

namespace EssApp.Views;

public partial class NewClaimPage : ContentPage
{
    private readonly NewClaimViewModel _vm;

    public NewClaimPage(NewClaimViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.InitializeAsync();
    }
}
