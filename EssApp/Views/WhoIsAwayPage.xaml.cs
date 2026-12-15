using EssApp.ViewModels;

namespace EssApp.Views;

public partial class WhoIsAwayPage : ContentPage
{
    private readonly WhoIsAwayViewModel _vm;

    public WhoIsAwayPage(WhoIsAwayViewModel vm)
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
