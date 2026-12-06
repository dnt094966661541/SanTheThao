using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class TournamentCreatePage : ContentPage
{
    private readonly TournamentCreateViewModel _vm;

    public TournamentCreatePage(TournamentCreateViewModel vm)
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