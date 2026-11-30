using InovaLog.ViewModels;

namespace InovaLog.Views;

public partial class NovaViagemPage : ContentPage
{
    private readonly NovaViagemViewModel _viewModel;

    public NovaViagemPage(NovaViagemViewModel viewModel)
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