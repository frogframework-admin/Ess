using EssApp.ViewModels;

namespace EssApp.Views;

public partial class ClaimListPage : ContentPage
{
    private readonly ClaimListViewModel _vm;

    public ClaimListPage(ClaimListViewModel vm)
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
