using InovaLog.Services;
using InovaLog.ViewModels;
using Microsoft.Maui.Networking;

namespace InovaLog.Views;

public partial class HomePage : ContentPage
{
    private readonly HomeViewModel _viewModel;

    public HomePage(HomeViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        OrganizarAcoesRapidas();
        await _viewModel.CarregarDashboardAsync();
        Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;
    }

    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(async () => await _viewModel.CarregarDashboardAsync());
    }

    // Exibe apenas as ações operacionais permitidas ao perfil e reorganiza em 2 colunas sem buracos.
    private void OrganizarAcoesRapidas()
    {
        bool temViagens = SessaoPerfil.TemAcesso(ModuloApp.Viagens);
        bool temFrota = SessaoPerfil.TemAcesso(ModuloApp.Frota);
        bool temFinanceiro = SessaoPerfil.TemAcesso(ModuloApp.Financeiro);

        AcaoGastoEstrada.IsVisible = temViagens;
        AcaoNovaViagem.IsVisible = temViagens && (temFrota || temFinanceiro);
        AcaoRevisao.IsVisible = temFrota;
        AcaoLancamento.IsVisible = temFinanceiro;
        AcaoNovaDivida.IsVisible = temFinanceiro && !temFrota;

        int posicao = 0;
        foreach (var acao in new[] { AcaoGastoEstrada, AcaoNovaViagem, AcaoRevisao, AcaoLancamento, AcaoNovaDivida })
        {
            if (!acao.IsVisible) continue;

            Grid.SetRow(acao, posicao / 2);
            Grid.SetColumn(acao, posicao % 2);
            posicao++;
        }

        SecaoAcoesRapidas.IsVisible = posicao > 0;
    }

    public void DefinirFotoPerfil(ImageSource? foto)
    {
        FotoPerfil.Source = foto;
        FotoPerfil.IsVisible = foto != null;
    }

    private void OnResultadoTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is ResultadoBusca resultado)
            _viewModel.AbrirResultadoCommand.Execute(resultado);
    }

    private void OnAlertaTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is AlertaDashboardItem alerta)
            _viewModel.AbrirAlertaCommand.Execute(alerta);
    }

    private void OnAtividadeTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is AtividadeViagem atividade)
            _viewModel.AbrirAtividadeCommand.Execute(atividade);
    }
}