using EssApp.ViewModels;

namespace EssApp.Views;

public partial class RequestPage : ContentPage
{
    public RequestPage(RequestViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
