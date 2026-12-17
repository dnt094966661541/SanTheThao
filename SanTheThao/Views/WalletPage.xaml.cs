using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class WalletPage : ContentPage
{
    private readonly WalletViewModel _vm;

    public WalletPage(WalletViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }
}