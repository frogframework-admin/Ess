using EssApp.ViewModels;

namespace EssApp.Views;

public partial class SubordinatesPage : ContentPage
{
    private readonly SubordinatesViewModel _vm;

    public SubordinatesPage(SubordinatesViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadAsync();
    }
}
