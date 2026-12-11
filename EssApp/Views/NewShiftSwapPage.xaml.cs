using EssApp.ViewModels;

namespace EssApp.Views;

public partial class NewShiftSwapPage : ContentPage
{
    public NewShiftSwapPage(NewShiftSwapViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
