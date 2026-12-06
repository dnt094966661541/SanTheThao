using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class TournamentsPage : ContentPage
{
    private readonly TournamentsViewModel _vm;

    public TournamentsPage(TournamentsViewModel vm)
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