using EssApp.ViewModels;

namespace EssApp.Views;

public partial class BiodataListPage : ContentPage
{
    private readonly BiodataListViewModel _vm;

    public BiodataListPage(BiodataListViewModel vm)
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
