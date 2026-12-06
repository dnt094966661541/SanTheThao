using SanTheThao.ViewModels;

namespace SanTheThao.Views;

public partial class ChallengePage : ContentPage
{
    private readonly ChallengeViewModel _vm;

    public ChallengePage(ChallengeViewModel vm)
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