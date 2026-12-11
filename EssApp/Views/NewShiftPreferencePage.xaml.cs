using EssApp.ViewModels;

namespace EssApp.Views;

public partial class NewShiftPreferencePage : ContentPage
{
    public NewShiftPreferencePage(NewShiftPreferenceViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
