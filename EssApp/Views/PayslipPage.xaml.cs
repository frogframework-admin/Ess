using EssApp.ViewModels;

namespace EssApp.Views;

public partial class PayslipPage : ContentPage
{
    private readonly PayslipViewModel _vm;

    public PayslipPage(PayslipViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_vm.Payslips.Count == 0)
            await _vm.LoadAsync();
    }
}
