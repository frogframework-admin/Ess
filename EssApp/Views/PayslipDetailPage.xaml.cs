using EssApp.ViewModels;

namespace EssApp.Views;

public partial class PayslipDetailPage : ContentPage
{
    public PayslipDetailPage(PayslipDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
