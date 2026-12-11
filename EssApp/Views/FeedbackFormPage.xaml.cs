using EssApp.ViewModels;

namespace EssApp.Views;

public partial class FeedbackFormPage : ContentPage
{
    public FeedbackFormPage(FeedbackFormViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
