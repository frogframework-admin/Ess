using EssApp.ViewModels;

namespace EssApp.Views;

public partial class CorrectionListPage : ContentPage
{
    private readonly CorrectionListViewModel _vm;

    public CorrectionListPage(CorrectionListViewModel vm)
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
