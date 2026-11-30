using InovaLog.ViewModels;

namespace InovaLog.Views;

public partial class ManutencaoPlanoKmPage : ContentPage
{
    private readonly ManutencaoPlanoKmViewModel _viewModel;

    public ManutencaoPlanoKmPage(ManutencaoPlanoKmViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.InicializarAsync();
    }
}