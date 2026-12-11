using EssApp.ViewModels;

namespace EssApp.Views;

public partial class ShiftSwapListPage : ContentPage
{
    private readonly ShiftSwapListViewModel _vm;

    public ShiftSwapListPage(ShiftSwapListViewModel vm)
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
