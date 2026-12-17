using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class WithdrawPage : ContentPage
{
    private readonly WithdrawViewModel _vm;

    public WithdrawPage(WithdrawViewModel vm)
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