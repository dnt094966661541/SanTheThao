using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class TeamDetailPage : ContentPage
{
    private readonly TeamDetailViewModel _vm;

    public TeamDetailPage(TeamDetailViewModel vm)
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