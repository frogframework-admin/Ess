using EssApp.ViewModels;

namespace EssApp.Views;

public partial class DocumentSheetPage : ContentPage
{
    public DocumentSheetPage(DocumentSheetViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
