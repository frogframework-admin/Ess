using EssApp.ViewModels;

namespace EssApp.Views;

// Data dimuat lewat ApplyQueryAttributes (parameter "Id") di ViewModel.
public partial class ApprovalDetailPage : ContentPage
{
    public ApprovalDetailPage(ApprovalDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
