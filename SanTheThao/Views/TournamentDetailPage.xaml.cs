using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class TournamentDetailPage : ContentPage
{
    private readonly TournamentDetailViewModel _vm;

    public TournamentDetailPage(TournamentDetailViewModel vm)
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