using InovaLog.ViewModels;

namespace InovaLog.Views;

public partial class MotoristasPage : ContentPage
{
    private readonly MotoristasViewModel _viewModel;

    public MotoristasPage(MotoristasViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.CarregarDadosAsync();
    }

    private void OnAndamentoTapped(object? sender, TappedEventArgs e) => MostrarAba(0);
    private void OnConcluidasTapped(object? sender, TappedEventArgs e) => MostrarAba(1);
    private void OnDespesasTapped(object? sender, TappedEventArgs e) => MostrarAba(2);

    private void MostrarAba(int aba)
    {
        ConteudoAndamento.IsVisible = aba == 0;
        ConteudoConcluidas.IsVisible = aba == 1;
        ConteudoDespesas.IsVisible = aba == 2;

        ConfigurarAba(AbaAndamento, aba == 0);
        ConfigurarAba(AbaConcluidas, aba == 1);
        ConfigurarAba(AbaDespesas, aba == 2);
    }

    private static void ConfigurarAba(Border aba, bool selecionada)
    {
        aba.BackgroundColor = selecionada ? Color.FromArgb("#1675F8") : Colors.White;
        aba.Stroke = selecionada ? Colors.Transparent : Color.FromArgb("#E2E8F0");

        if (aba.Content is Label texto)
        {
            texto.TextColor = selecionada ? Colors.White : Color.FromArgb("#64748B");
            texto.FontFamily = selecionada ? "PoppinsSemiBold" : "PoppinsMedium";
        }
    }

    private async void OnNovaViagemClicked(object? sender, EventArgs e)
        => await Shell.Current.GoToAsync(nameof(NovaViagemPage));

    private async void OnNovaDespesaClicked(object? sender, EventArgs e)
        => await Shell.Current.GoToAsync(nameof(GastoEstradaPage));

    private void OnLancarGastoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is ViagemItem viagem)
            _viewModel.LancarGastoCommand.Execute(viagem);
    }

    private void OnFinalizarViagemClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is ViagemItem viagem)
            _viewModel.FinalizarViagemCommand.Execute(viagem);
    }

    private void OnInspecionarViagemClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is ViagemItem viagem)
            _viewModel.InspecionarViagemCommand.Execute(viagem);
    }

    private void OnEditarViagemClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is ViagemItem viagem)
            _viewModel.EditarViagemCommand.Execute(viagem);
    }

    private void OnExcluirViagemClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is ViagemItem viagem)
            _viewModel.ExcluirViagemCommand.Execute(viagem);
    }

    private void OnInspecionarDespesaClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is DespesaViagemItem despesa)
            _viewModel.InspecionarDespesaCommand.Execute(despesa);
    }

    private void OnEditarDespesaClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is DespesaViagemItem despesa)
            _viewModel.EditarDespesaCommand.Execute(despesa);
    }

    private void OnExcluirDespesaClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is DespesaViagemItem despesa)
            _viewModel.ExcluirDespesaCommand.Execute(despesa);
    }
    private void OnAbrirExtratoClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is GrupoDespesaViagemItem grupo)
            _viewModel.AbrirExtratoViagemCommand.Execute(grupo);
    }
}