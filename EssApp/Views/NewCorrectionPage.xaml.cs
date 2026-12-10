using EssApp.ViewModels;

namespace EssApp.Views;

public partial class NewCorrectionPage : ContentPage
{
    private readonly NewCorrectionViewModel _vm;

    public NewCorrectionPage(NewCorrectionViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
