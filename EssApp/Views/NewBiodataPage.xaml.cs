using EssApp.ViewModels;

namespace EssApp.Views;

public partial class NewBiodataPage : ContentPage
{
    private readonly NewBiodataViewModel _vm;

    public NewBiodataPage(NewBiodataViewModel vm)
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
