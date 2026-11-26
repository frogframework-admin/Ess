using EssApp.ViewModels;

namespace EssApp.Views;

public partial class ClaimDetailPage : ContentPage
{
    public ClaimDetailPage(ClaimDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
