using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class SplitQrPage : ContentPage
{
    public SplitQrPage(SplitQrViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}