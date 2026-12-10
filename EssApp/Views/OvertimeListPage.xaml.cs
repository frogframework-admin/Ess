using EssApp.ViewModels;

namespace EssApp.Views;

public partial class OvertimeListPage : ContentPage
{
    private readonly OvertimeListViewModel _vm;

    public OvertimeListPage(OvertimeListViewModel vm)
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
