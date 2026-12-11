using EssApp.ViewModels;

namespace EssApp.Views;

public partial class OtherApprovalDetailPage : ContentPage
{
    public OtherApprovalDetailPage(OtherApprovalDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
