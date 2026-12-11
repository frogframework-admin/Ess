using EssApp.ViewModels;

namespace EssApp.Views;

public partial class FeedbackResultPage : ContentPage
{
    public FeedbackResultPage(FeedbackResultViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
