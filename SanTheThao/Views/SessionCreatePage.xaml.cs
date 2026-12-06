using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class SessionCreatePage : ContentPage
{
    private readonly SessionCreateViewModel _vm;

    public SessionCreatePage(SessionCreateViewModel vm)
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