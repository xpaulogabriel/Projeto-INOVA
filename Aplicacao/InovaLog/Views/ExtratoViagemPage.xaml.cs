using InovaLog.ViewModels;

namespace InovaLog.Views;

public partial class ExtratoViagemPage : ContentPage
{
    private readonly ExtratoViagemViewModel _viewModel;

    public ExtratoViagemPage(ExtratoViagemViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.CarregarAsync();
    }

    private void OnInspecionarClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is DespesaViagemItem item)
            _viewModel.InspecionarDespesaCommand.Execute(item);
    }

    private void OnEditarClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is DespesaViagemItem item)
            _viewModel.EditarDespesaCommand.Execute(item);
    }

    private void OnExcluirClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is DespesaViagemItem item)
            _viewModel.ExcluirDespesaCommand.Execute(item);
    }
}