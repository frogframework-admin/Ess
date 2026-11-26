using EssApp.ViewModels;

namespace EssApp.Views;

public partial class LeaveRequestPage : ContentPage
{
    private readonly LeaveRequestViewModel _vm;

    public LeaveRequestPage(LeaveRequestViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.InitializeAsync();
    }
}
