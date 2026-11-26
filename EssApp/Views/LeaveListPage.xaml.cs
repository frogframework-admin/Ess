using EssApp.ViewModels;

namespace EssApp.Views;

public partial class LeaveListPage : ContentPage
{
    private readonly LeaveViewModel _vm;

    public LeaveListPage(LeaveViewModel vm)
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
