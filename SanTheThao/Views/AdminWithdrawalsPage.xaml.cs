using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class AdminWithdrawalsPage : ContentPage
{
    private readonly AdminWithdrawalsViewModel _vm;

    public AdminWithdrawalsPage(AdminWithdrawalsViewModel vm)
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