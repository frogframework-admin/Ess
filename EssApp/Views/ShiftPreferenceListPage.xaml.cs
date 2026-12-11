using EssApp.ViewModels;

namespace EssApp.Views;

public partial class ShiftPreferenceListPage : ContentPage
{
    private readonly ShiftPreferenceListViewModel _vm;

    public ShiftPreferenceListPage(ShiftPreferenceListViewModel vm)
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
