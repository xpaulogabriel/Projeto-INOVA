using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;

namespace InovaLog.ViewModels;

public class PreviaParcelaItem
{
    public string Titulo { get; init; } = string.Empty;
    public string ValorTexto { get; init; } = string.Empty;
}

public partial class NovaDividaViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");

    private readonly Supabase.Client _supabaseClient;
    private readonly DatabaseService _db;

    public ObservableCollection<PreviaParcelaItem> PreviaParcelas { get; } = new();

    [ObservableProperty] private string descricao = string.Empty;
    [ObservableProperty] private string quantidadeParcelasTexto = string.Empty;
    [ObservableProperty] private string valorParcelaTexto = string.Empty;
    [ObservableProperty] private string somaTotalTexto = "R$ 0,00";
    [ObservableProperty] private string valorQuitacaoTexto = string.Empty;
    [ObservableProperty] private DateTime dataInicioVencimento = DateTime.Today;
    [ObservableProperty] private bool simularFalha;
    [ObservableProperty] private bool temPrevia;
    [ObservableProperty] private bool estaSalvando;

    public bool PodeSalvar => !EstaSalvando;

    public NovaDividaViewModel(Supabase.Client supabaseClient, DatabaseService db)
    {
        _supabaseClient = supabaseClient;
        _db = db;
    }

    partial void OnEstaSalvandoChanged(bool value) => OnPropertyChanged(nameof(PodeSalvar));
    partial void OnQuantidadeParcelasTextoChanged(string value) => RecalcularPrevia();
    partial void OnValorParcelaTextoChanged(string value) => RecalcularPrevia();
    partial void OnDataInicioVencimentoChanged(DateTime value) => RecalcularPrevia();

    private void RecalcularPrevia()
    {
        PreviaParcelas.Clear();

        if (!int.TryParse(QuantidadeParcelasTexto?.Trim(), out var qtd) || qtd <= 0 || qtd > 120 ||
            !TryParseDecimal(ValorParcelaTexto, out var valorParcela) || valorParcela <= 0)
        {
            SomaTotalTexto = "R$ 0,00";
            TemPrevia = false;
            return;
        }

        var total = qtd * valorParcela;
        SomaTotalTexto = total.ToString("C2", Pt);

        // Mostra até 12 parcelas na prévia para não pesar a tela em financiamentos longos
        var limiteExibicao = Math.Min(qtd, 12);
        for (int i = 1; i <= limiteExibicao; i++)
        {
            var venc = DataInicioVencimento.AddMonths(i - 1);
            PreviaParcelas.Add(new PreviaParcelaItem
            {
                Titulo = $"Parcela {i}/{qtd} • Venc. {venc:dd/MM/yyyy}",
                ValorTexto = valorParcela.ToString("C2", Pt)
            });
        }

        if (qtd > limiteExibicao)
        {
            PreviaParcelas.Add(new PreviaParcelaItem
            {
                Titulo = $"+ {qtd - limiteExibicao} parcela(s) restante(s) até {DataInicioVencimento.AddMonths(qtd - 1):dd/MM/yyyy}",
                ValorTexto = "..."
            });
        }

        TemPrevia = true;
    }

    [RelayCommand]
    private async Task GerarParcelasAsync()
    {
        if (EstaSalvando) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para cadastrar financiamentos.");
            return;
        }

        if (string.IsNullOrWhiteSpace(Descricao))
        {
            await ExibirAlerta("Campo obrigatório", "Informe a descrição da dívida ou financiamento.");
            return;
        }

        if (!int.TryParse(QuantidadeParcelasTexto?.Trim(), out var qtd) || qtd <= 0 || qtd > 120)
        {
            await ExibirAlerta("Parcelas inválidas", "Informe uma quantidade de parcelas entre 1 e 120.");
            return;
        }

        if (!TryParseDecimal(ValorParcelaTexto, out var valorParcela) || valorParcela <= 0)
        {
            await ExibirAlerta("Valor inválido", "Informe um valor de parcela maior que zero.");
            return;
        }

        decimal? valorQuitacao = null;
        if (!string.IsNullOrWhiteSpace(ValorQuitacaoTexto) && TryParseDecimal(ValorQuitacaoTexto, out var vq) && vq > 0)
            valorQuitacao = vq;

        EstaSalvando = true;
        try
        {
            // Busca categoria de Financiamento (ou primeira de SAIDA) e forma de pagamento padrão
            var categorias = await _db.GetAllAsync<Categoria>();
            var catFin = categorias.FirstOrDefault(c => c.Nome.Contains("financ", StringComparison.OrdinalIgnoreCase))
                         ?? categorias.FirstOrDefault(c => !string.Equals(c.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase));

            var formas = await _db.GetAllAsync<FormaPagamento>();
            var formaPadrao = formas.FirstOrDefault();

            if (catFin == null || formaPadrao == null)
            {
                await ExibirAlerta("Configuração pendente", "Cadastre ao menos uma categoria de saída e uma forma de pagamento.");
                return;
            }

            string? usuarioId = null;
            var emailLogado = _supabaseClient.Auth.CurrentUser?.Email;
            if (!string.IsNullOrWhiteSpace(emailLogado))
            {
                var usuarios = await _db.GetAllAsync<Usuario>();
                usuarioId = usuarios.FirstOrDefault(u =>
                    string.Equals(u.Email, emailLogado, StringComparison.OrdinalIgnoreCase))?.Id;
            }

            var parametros = new Dictionary<string, object?>
            {
                ["p_divida_id"] = Guid.NewGuid().ToString(),
                ["p_categoria_id"] = catFin.Id,
                ["p_forma_pagamento_id"] = formaPadrao.Id,
                ["p_usuario_id"] = usuarioId,
                ["p_descricao"] = Descricao.Trim(),
                ["p_qtd_parcelas"] = qtd,
                ["p_valor_parcela"] = valorParcela,
                ["p_valor_quitacao"] = valorQuitacao,
                ["p_data_inicio"] = DataInicioVencimento.ToString("yyyy-MM-dd"),
                ["p_simular_falha"] = SimularFalha
            };

            await _supabaseClient.Rpc("criar_divida_com_parcelas", parametros);

            await ExibirAlerta("Sucesso", $"Financiamento criado com {qtd} parcela(s) gerada(s) no financeiro!");
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            var titulo = SimularFalha ? "Rollback Transacional Confirmado" : "Erro ao gerar parcelas";
            await ExibirAlerta(titulo, ex.Message);
        }
        finally
        {
            EstaSalvando = false;
        }
    }

    [RelayCommand]
    private async Task CancelarAsync() => await Shell.Current.GoToAsync("..");

    private static bool TryParseDecimal(string? texto, out decimal valor)
    {
        var limpo = (texto ?? string.Empty).Trim().Replace("R$", "").Replace(".", "").Replace(",", ".").Trim();
        return decimal.TryParse(limpo, NumberStyles.Any, CultureInfo.InvariantCulture, out valor);
    }

    private static async Task ExibirAlerta(string titulo, string mensagem)
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina != null)
            await pagina.DisplayAlertAsync(titulo, mensagem, "OK");
    }
}