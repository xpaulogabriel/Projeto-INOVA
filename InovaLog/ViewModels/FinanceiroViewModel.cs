using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;
using InovaLog.Views;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Maui.Graphics;
using SkiaSharp;
using System.Text;

namespace InovaLog.ViewModels;

public class MovimentacaoItem
{
    public string Id { get; init; } = string.Empty;
    public string Descricao { get; init; } = string.Empty;
    public string Subtitulo { get; init; } = string.Empty;
    public string OrigemBadge { get; init; } = string.Empty;
    public string ValorTexto { get; init; } = string.Empty;
    public string StatusTexto { get; init; } = string.Empty;

    public bool EhAtrasada { get; init; }

    public bool EhInativo => !(ModelOriginal?.Ativo ?? true);
    public bool EhAtivo => !EhInativo;

    public bool EhEntrada { get; init; }
    public bool EhPendente { get; init; }
    public bool TemOrigem => !string.IsNullOrWhiteSpace(OrigemBadge);
    public bool TemComprovante => !string.IsNullOrWhiteSpace(ModelOriginal?.ComprovanteUrl);

    public Color CorValor { get; init; } = Color.FromArgb("#EF4444");
    public Color CorFundoIcone { get; init; } = Color.FromArgb("#FEE2E2");
    public string IconeSource { get; init; } = "dollarsignsolidfull.png";

    public Color CorFundoStatus { get; init; } = Color.FromArgb("#DCFCE7");
    public Color CorTextoStatus { get; init; } = Color.FromArgb("#15803D");

    public Movimentacao ModelOriginal { get; init; } = null!;
}

public class ParcelaFinanciamentoItem
{
    public string Titulo { get; init; } = string.Empty;
    public string ValorTexto { get; init; } = string.Empty;
    public string StatusTexto { get; init; } = string.Empty;
    public bool EhPendente { get; init; }
    public Color CorTextoStatus { get; init; } = Color.FromArgb("#EA580C");
    public Movimentacao ModelOriginal { get; init; } = null!;
}

public class FinanciamentoItem
{
    public string Id { get; init; } = string.Empty;
    public string Descricao { get; init; } = string.Empty;
    public string ResumoValores { get; init; } = string.Empty;
    public string ResumoQuitacao { get; init; } = string.Empty;
    public double Progresso { get; init; }
    public string ProgressoTexto { get; init; } = string.Empty;
    public decimal SaldoDevedor { get; init; }
    public bool TemPendentes { get; init; }
    public bool EhInativo => !(ModelOriginal?.Ativo ?? true);
    public bool EhAtivo => !EhInativo;
    public bool PodeQuitar => EhAtivo && TemPendentes;
    public Divida ModelOriginal { get; init; } = null!;
    public ObservableCollection<ParcelaFinanciamentoItem> Parcelas { get; } = new();
}

public class ProjecaoMesItem
{
    public string MesTexto { get; init; } = string.Empty;
    public string ReceitasTexto { get; init; } = string.Empty;
    public string DespesasTexto { get; init; } = string.Empty;
    public string SaldoTexto { get; init; } = string.Empty;
    public Color CorSaldo { get; init; } = Color.FromArgb("#15803D");
}

public class CategoriaResumoItem
{
    public string Nome { get; init; } = string.Empty;
    public string ValorTexto { get; init; } = string.Empty;
    public string PercentualTexto { get; init; } = string.Empty;
    public double Proporcao { get; init; }
}

public class RentabilidadeVeiculoItem
{
    public string PlacaModelo { get; init; } = string.Empty;
    public string ReceitasTexto { get; init; } = string.Empty;
    public string DespesasTexto { get; init; } = string.Empty;
    public string LucroTexto { get; init; } = string.Empty;
    public string ConsumoMedioTexto { get; init; } = string.Empty;
    public bool TemConsumo => !string.IsNullOrWhiteSpace(ConsumoMedioTexto);
    public Color CorLucro { get; init; } = Color.FromArgb("#15803D");
}

public partial class FinanceiroViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");
    private const int TamanhoPagina = 15;

    private readonly DatabaseService _db;
    private readonly Supabase.Client _supabaseClient;
    private readonly SyncService _syncService;

    private Dictionary<string, Veiculo> _mapaVeiculos = new();
    public ObservableCollection<RentabilidadeVeiculoItem> RentabilidadeVeiculos { get; } = new();

    private List<Movimentacao> _todasMovimentacoes = new();
    private Dictionary<int, Categoria> _mapaCategorias = new();
    private Dictionary<string, Viagem> _mapaViagens = new();
    private List<MovimentacaoItem> _transacoesFiltradas = new();
    private int _exibidas = TamanhoPagina;

    public ObservableCollection<MovimentacaoItem> Transacoes { get; } = new();
    public ObservableCollection<FinanciamentoItem> Financiamentos { get; } = new();
    public ObservableCollection<ProjecaoMesItem> ProjecoesMensais { get; } = new();
    public ObservableCollection<CategoriaResumoItem> ResumoCategorias { get; } = new();

    [ObservableProperty] private string totalReceberFuturoTexto = "R$ 0,00";
    [ObservableProperty] private string totalPagarFuturoTexto = "R$ 0,00";
    [ObservableProperty] private string saldoProjetadoTexto = "R$ 0,00";
    [ObservableProperty] private Color corSaldoProjetado = Color.FromArgb("#15803D");
    public List<string> OpcoesFiltroTipo { get; } = new () { "Todas", "Receitas", "Despesas", "Pendentes", "Atrasadas", "Inativos" };

    public List<string> OpcoesFiltroFinanciamento { get; } = new() { "Ativos", "Inativos" };
    [ObservableProperty] private string filtroFinanciamentoSelecionado = "Ativos";
    partial void OnFiltroFinanciamentoSelecionadoChanged(string value) => _ = CarregarFinanciamentosAsync();

    private (double Receitas, double DespesasGerais, double Combustivel) _ultimosValoresGrafico;
    [ObservableProperty] private string escopoProjecaoSelecionado = "Mês Atual";

    [ObservableProperty] private DateTime mesReferencia = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    [ObservableProperty] private bool mostrarTodosMeses;
    [ObservableProperty] private string periodoTexto = string.Empty;

    [ObservableProperty] private bool usarPeriodoPersonalizado;
    [ObservableProperty] private DateTime dataInicioFiltro = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    [ObservableProperty] private DateTime dataFimFiltro = DateTime.Today;

    [ObservableProperty] private string saldoRealizadoTexto = "R$ 0,00";
    [ObservableProperty] private string saldoPrevistoTexto = "Previsto (c/ pendentes): R$ 0,00";
    [ObservableProperty] private Color corSaldo = Color.FromArgb("#0F172A");

    [ObservableProperty] private string totalReceitasTexto = "R$ 0,00";
    [ObservableProperty] private string totalDespesasGeraisTexto = "R$ 0,00";
    [ObservableProperty] private string totalCombustivelTexto = "R$ 0,00";

    [ObservableProperty] private string buscaTransacao = string.Empty;
    [ObservableProperty] private string filtroTipoSelecionado = "Todas";
    [ObservableProperty] private bool temMaisTransacoes;
    [ObservableProperty] private bool carregando;

    [ObservableProperty] private ISeries[] series = Array.Empty<ISeries>();
    [ObservableProperty] private Axis[] xAxes = Array.Empty<Axis>();
    [ObservableProperty] private Axis[] yAxes = Array.Empty<Axis>();

    public FinanceiroViewModel(DatabaseService db, Supabase.Client supabaseClient, SyncService syncService)
    {
        _db = db;
        _supabaseClient = supabaseClient;
        _syncService = syncService;
        AtualizarTextoPeriodo();
        AtualizarGrafico(0, 0, 0);
    }

    partial void OnBuscaTransacaoChanged(string value) => AplicarFiltrosLista();
    partial void OnFiltroTipoSelecionadoChanged(string value) => AplicarFiltrosLista();

    public async Task CarregarDadosAsync()
    {
        Carregando = true;
        try
        {
            if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet &&
                _supabaseClient.Auth.CurrentSession != null)
            {
                // Sobe lançamentos salvos offline (e comprovantes) antes de atualizar o cache
                await _syncService.PushTabelaAsync<Movimentacao>("movimentacoes");

                var respMovs = await _supabaseClient.From<Movimentacao>().Get();
                var respCats = await _supabaseClient.From<Categoria>().Get();
                var respViagens = await _supabaseClient.From<Viagem>().Get();
                var respDividas = await _supabaseClient.From<Divida>().Get();
                var respVeiculos = await _supabaseClient.From<Veiculo>().Get();

                await _db.ReplaceAllSyncedAsync(respDividas.Models);
                await _db.ReplaceAllSyncedAsync(respMovs.Models);
                if (respCats.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respCats.Models);
                await _db.ReplaceAllSyncedAsync(respViagens.Models);
                if (respVeiculos.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respVeiculos.Models);
            }

            _todasMovimentacoes = await _db.GetAllAsync<Movimentacao>();
            _mapaCategorias = (await _db.GetAllAsync<Categoria>()).ToDictionary(c => c.Id, c => c);
            _mapaViagens = (await _db.GetAllAsync<Viagem>()).ToDictionary(v => v.Id, v => v);
            _mapaVeiculos = (await _db.GetAllAsync<Veiculo>()).ToDictionary(v => v.Id, v => v);

            RecalcularResumo();
            await CarregarFinanciamentosAsync();
            RecalcularProjecoes();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível carregar o financeiro: {ex.Message}");
        }
        finally
        {
            Carregando = false;
        }
    }

    [RelayCommand]
    private void MesAnterior()
    {
        MostrarTodosMeses = false;
        UsarPeriodoPersonalizado = false;
        MesReferencia = MesReferencia.AddMonths(-1);
        AtualizarTextoPeriodo();
        RecalcularResumo();
    }

    [RelayCommand]
    private void ProximoMes()
    {
        MostrarTodosMeses = false;
        UsarPeriodoPersonalizado = false;
        MesReferencia = MesReferencia.AddMonths(1);
        AtualizarTextoPeriodo();
        RecalcularResumo();
    }

    [RelayCommand]
    private async Task EscolherPeriodoAsync()
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        var opcao = await pagina.DisplayActionSheetAsync(
            "Selecionar Período",
            "Cancelar",
            null,
            "Mês Atual",
            "Escolher Mês/Ano (ex.: 04/2020)",
            "Período Personalizado (De / Até)",
            "Todos os Períodos");

        if (string.IsNullOrWhiteSpace(opcao) || opcao == "Cancelar") return;

        if (opcao == "Mês Atual")
        {
            MostrarTodosMeses = false;
            UsarPeriodoPersonalizado = false;
            MesReferencia = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        }
        else if (opcao.StartsWith("Escolher Mês/Ano"))
        {
            var entrada = await pagina.DisplayPromptAsync(
                "Ir para Mês/Ano",
                "Digite no formato MM/AAAA (ex.: 04/2020):",
                accept: "Ir",
                cancel: "Cancelar",
                placeholder: "04/2020",
                initialValue: MesReferencia.ToString("MM/yyyy"));

            if (string.IsNullOrWhiteSpace(entrada)) return;

            if (DateTime.TryParseExact($"01/{entrada.Trim()}", "dd/MM/yyyy", Pt, DateTimeStyles.None, out var dataEscolhida))
            {
                MostrarTodosMeses = false;
                UsarPeriodoPersonalizado = false;
                MesReferencia = dataEscolhida;
            }
            else
            {
                await ExibirAlerta("Formato inválido", "Use o formato MM/AAAA, como 04/2020.");
                return;
            }
        }
        else if (opcao.StartsWith("Período Personalizado"))
        {
            MostrarTodosMeses = false;
            UsarPeriodoPersonalizado = true;
        }
        else if (opcao == "Todos os Períodos")
        {
            UsarPeriodoPersonalizado = false;
            MostrarTodosMeses = true;
        }

        AtualizarTextoPeriodo();
        RecalcularResumo();
    }

    private void AtualizarTextoPeriodo()
    {
        if (MostrarTodosMeses)
        {
            PeriodoTexto = "Todos os períodos";
            return;
        }

        if (UsarPeriodoPersonalizado)
        {
            PeriodoTexto = $"{DataInicioFiltro:dd/MM/yy} até {DataFimFiltro:dd/MM/yy}";
            return;
        }

        var texto = MesReferencia.ToString("MMMM yyyy", Pt);
        PeriodoTexto = char.ToUpper(texto[0]) + texto[1..];
    }

    private void RecalcularResumo()
    {
        var doPeriodo = MostrarTodosMeses
             ? _todasMovimentacoes
             : UsarPeriodoPersonalizado
                 ? _todasMovimentacoes.Where(m =>
                     m.DataVencimento.Date >= DataInicioFiltro.Date &&
                     m.DataVencimento.Date <= DataFimFiltro.Date).ToList()
                 : _todasMovimentacoes.Where(m =>
                     m.DataVencimento.Year == MesReferencia.Year &&
                     m.DataVencimento.Month == MesReferencia.Month).ToList();

        decimal receitasTotal = 0, receitasPagas = 0;
        decimal combustivelTotal = 0, combustivelPago = 0;
        decimal outrasDespesasTotal = 0, outrasDespesasPagas = 0;

        var listaMontada = new List<MovimentacaoItem>();

        foreach (var m in doPeriodo.OrderByDescending(x => x.DataVencimento).ThenByDescending(x => x.CriadoEm))
        {
            _mapaCategorias.TryGetValue(m.CategoriaId, out var cat);
            var nomeCat = cat?.Nome ?? "Geral";
            var ehEntrada = string.Equals(cat?.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase);
            var ehCombustivel = !ehEntrada &&
                (nomeCat.Contains("combust", StringComparison.OrdinalIgnoreCase) ||
                 nomeCat.Contains("diesel", StringComparison.OrdinalIgnoreCase) ||
                 (m.QuantidadeLitros ?? 0) > 0);
            var pago = string.Equals(m.Status, "PAGO", StringComparison.OrdinalIgnoreCase);

            var ativo = m.Ativo ?? true;

            if (ativo)
            {
                if (ehEntrada)
                {
                    receitasTotal += m.Valor;
                    if (pago) receitasPagas += m.Valor;
                }
                else if (ehCombustivel)
                {
                    combustivelTotal += m.Valor;
                    if (pago) combustivelPago += m.Valor;
                }
                else
                {
                    outrasDespesasTotal += m.Valor;
                    if (pago) outrasDespesasPagas += m.Valor;
                }
            }

            string origem = string.Empty;
            if (!string.IsNullOrWhiteSpace(m.ViagemId) && _mapaViagens.TryGetValue(m.ViagemId, out var vg))
                origem = vg.NumeroViagem.HasValue && vg.NumeroViagem.Value > 0 ? $"VG-{vg.NumeroViagem.Value}" : "Viagem";
            else if (!string.IsNullOrWhiteSpace(m.DividaId))
                origem = m.NumeroParcela.HasValue ? $"Parcela {m.NumeroParcela.Value}" : "Financiamento";

            var sinal = ehEntrada ? "+" : "-";
            var corValor = ehEntrada
                ? Color.FromArgb("#10B981")
                : ehCombustivel ? Color.FromArgb("#F59E0B") : Color.FromArgb("#EF4444");

            var corFundoIcone = ehEntrada
                ? Color.FromArgb("#D1FAE5")
                : ehCombustivel ? Color.FromArgb("#FEF3C7") : Color.FromArgb("#FEE2E2");

            var icone = ehEntrada
                ? "fileinvoicedollarsolidfull.png"
                : ehCombustivel ? "gaspumpsolidfull.png" : "dollarsignsolidfull.png";

            var atrasada = ativo && !pago && m.DataVencimento.Date < DateTime.Today;
            var diasAtraso = atrasada ? (DateTime.Today - m.DataVencimento.Date).Days : 0;

            var statusTexto = pago
                ? "PAGO"
                : atrasada ? $"VENCIDO ({diasAtraso}d)" : "PENDENTE";

            var corFundoStatus = pago
                ? Color.FromArgb("#DCFCE7")
                : atrasada ? Color.FromArgb("#FEE2E2") : Color.FromArgb("#FFEDD5");

            var corTextoStatus = pago
                ? Color.FromArgb("#15803D")
                : atrasada ? Color.FromArgb("#DC2626") : Color.FromArgb("#EA580C");

            listaMontada.Add(new MovimentacaoItem
            {
                Id = m.Id,
                Descricao = string.IsNullOrWhiteSpace(m.Descricao) ? nomeCat : m.Descricao,
                Subtitulo = $"{nomeCat} • {m.DataVencimento:dd/MM/yyyy}",
                OrigemBadge = origem,
                ValorTexto = $"{sinal} {m.Valor.ToString("C2", Pt)}",
                StatusTexto = statusTexto,
                EhEntrada = ehEntrada,
                EhPendente = ativo && !pago,
                EhAtrasada = atrasada,
                CorValor = corValor,
                CorFundoIcone = corFundoIcone,
                IconeSource = icone,
                CorFundoStatus = corFundoStatus,
                CorTextoStatus = corTextoStatus,
                ModelOriginal = m
            });
        }

        var saldoRealizado = receitasPagas - (outrasDespesasPagas + combustivelPago);
        var saldoPrevisto = receitasTotal - (outrasDespesasTotal + combustivelTotal);

        SaldoRealizadoTexto = saldoRealizado.ToString("C2", Pt);
        SaldoPrevistoTexto = $"Previsto (c/ pendentes): {saldoPrevisto.ToString("C2", Pt)}";
        CorSaldo = saldoRealizado < 0 ? Color.FromArgb("#DC2626") : Color.FromArgb("#0F172A");

        TotalReceitasTexto = receitasTotal.ToString("C2", Pt);
        TotalDespesasGeraisTexto = outrasDespesasTotal.ToString("C2", Pt);
        TotalCombustivelTexto = combustivelTotal.ToString("C2", Pt);

        AtualizarGrafico((double)receitasTotal, (double)outrasDespesasTotal, (double)combustivelTotal);

        _transacoesFiltradas = listaMontada;
        _exibidas = TamanhoPagina;
        AplicarFiltrosLista();
    }

    private void AplicarFiltrosLista()
    {
        var termo = (BuscaTransacao ?? string.Empty).Trim();
        var filtro = FiltroTipoSelecionado ?? "Todas";
        var vendoInativos = string.Equals(filtro, "Inativos", StringComparison.OrdinalIgnoreCase);

        var filtradas = _transacoesFiltradas.Where(t =>
            (vendoInativos
                ? t.EhInativo
                : t.EhAtivo &&
                  (filtro == "Todas" ||
                   (filtro == "Receitas" && t.EhEntrada) ||
                   (filtro == "Despesas" && !t.EhEntrada) ||
                   (filtro == "Pendentes" && t.EhPendente) ||
                   (filtro == "Atrasadas" && t.EhAtrasada))) &&
            (string.IsNullOrEmpty(termo) ||
             t.Descricao.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
             t.Subtitulo.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
             t.OrigemBadge.Contains(termo, StringComparison.OrdinalIgnoreCase))).ToList();

        Transacoes.Clear();
        foreach (var item in filtradas.Take(_exibidas))
            Transacoes.Add(item);

        TemMaisTransacoes = filtradas.Count > Transacoes.Count;
    }

    [RelayCommand]
    private void CarregarMaisTransacoes()
    {
        _exibidas += TamanhoPagina;
        AplicarFiltrosLista();
    }

    // ==============================================================
    // AÇÕES DAS TRANSAÇÕES
    // ==============================================================

    [RelayCommand]
    private async Task DarBaixaAsync(MovimentacaoItem? item)
    {
        if (item == null || !item.EhPendente) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para dar baixa no lançamento.");
            return;
        }

        try
        {
            item.ModelOriginal.Status = "PAGO";
            item.ModelOriginal.DataPagamento = DateTime.Today;

            await _supabaseClient.From<Movimentacao>().Update(item.ModelOriginal);
            await _db.SaveAsync(item.ModelOriginal);
            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível dar baixa: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task InspecionarTransacaoAsync(MovimentacaoItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(NovaDespesaPag)}?MovimentacaoId={item.Id}&Modo=inspecionar");
    }

    [RelayCommand]
    private async Task EditarTransacaoAsync(MovimentacaoItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(NovaDespesaPag)}?MovimentacaoId={item.Id}&Modo=editar");
    }

    [RelayCommand]
    private async Task ExcluirTransacaoAsync(MovimentacaoItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir lançamentos.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Confirmar Exclusão",
            $"Deseja excluir \"{item.Descricao}\" ({item.ValorTexto})?",
            "Excluir",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            item.ModelOriginal.Ativo = false;
            await _supabaseClient.From<Movimentacao>().Update(item.ModelOriginal);
            await _db.SaveAsync(item.ModelOriginal);
            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível excluir: {ex.Message}");
        }
    }

    // ==============================================================
    // GRÁFICO LIVECHARTSCORE DINÂMICO
    // ==============================================================

    public void ReaplicarGrafico() =>
        AtualizarGrafico(_ultimosValoresGrafico.Receitas, _ultimosValoresGrafico.DespesasGerais, _ultimosValoresGrafico.Combustivel);

    private void AtualizarGrafico(double receitas, double despesasGerais, double combustivel)
    {
        _ultimosValoresGrafico = (receitas, despesasGerais, combustivel);

        var novasSeries = new ISeries[]
        {
            CriarBarra("Receitas", new double?[] { receitas, null, null }, "#10B981"),
            CriarBarra("Despesas Gerais", new double?[] { null, despesasGerais, null }, "#EF4444"),
            CriarBarra("Combustível", new double?[] { null, null, combustivel }, "#F59E0B")
        };

        var novosXAxes = new Axis[]
        {
            new Axis
            {
                Labels = new[]
                {
                    FormatarCompacto(receitas),
                    FormatarCompacto(despesasGerais),
                    FormatarCompacto(combustivel)
                },
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#0F172A")),
                TextSize = 12,
                MinStep = 1,
                ForceStepToMin = true
            }
        };

        double maior = Math.Max(receitas, Math.Max(despesasGerais, combustivel));
        double passo = CalcularPassoDinamico(maior);
        double limiteY = maior <= 0 ? passo * 4 : Math.Ceiling(maior / passo) * passo;

        var separadores = new List<double>();
        for (double v = 0; v <= limiteY + (passo * 0.001); v += passo)
            separadores.Add(Math.Round(v, 2));

        var novosYAxes = new Axis[]
        {
            new Axis
            {
                MinLimit = 0,
                MaxLimit = limiteY,
                CustomSeparators = separadores.ToArray(),
                Labeler = FormatarEixoY,
                TextSize = 12,
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#64748B")),
                SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#E2E8F0")) { StrokeThickness = 1 }
            }
        };

        MainThread.BeginInvokeOnMainThread(() =>
        {
            Series = novasSeries;
            XAxes = novosXAxes;
            YAxes = novosYAxes;
        });
    }

    private static double CalcularPassoDinamico(double maiorValor)
    {
        if (maiorValor <= 0) return 1000;

        double bruto = maiorValor / 4.0;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(bruto)));
        double normalizado = bruto / magnitude;

        double multiplicador = normalizado switch
        {
            <= 1 => 1,
            <= 2 => 2,
            <= 2.5 => 2.5,
            <= 5 => 5,
            _ => 10
        };

        return multiplicador * magnitude;
    }

    private static string FormatarEixoY(double valor)
    {
        if (valor <= 0) return "0";
        if (valor >= 1_000_000_000) return $"{valor / 1_000_000_000:0.#}B";
        if (valor >= 1_000_000) return $"{valor / 1_000_000:0.#}M";
        if (valor >= 1_000) return $"{valor / 1_000:0.#}k";
        return $"{valor:0}";
    }

    private static string FormatarCompacto(double valor)
    {
        if (valor >= 1_000_000_000) return $"R$ {valor / 1_000_000_000:0.#}B";
        if (valor >= 1_000_000) return $"R$ {valor / 1_000_000:0.#}M";
        return valor.ToString("C0", Pt);
    }

    private static StackedColumnSeries<double?> CriarBarra(string nome, double?[] valores, string cor) =>
        new()
        {
            Name = nome,
            Values = valores,
            Fill = new SolidColorPaint(SKColor.Parse(cor)),
            Stroke = null,
            MaxBarWidth = 120,
            Rx = 10,
            Ry = 10
        };

    private static async Task ExibirAlerta(string titulo, string mensagem)
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina != null)
            await pagina.DisplayAlertAsync(titulo, mensagem, "OK");
    }

    partial void OnDataInicioFiltroChanged(DateTime value)
    {
        if (UsarPeriodoPersonalizado)
        {
            AtualizarTextoPeriodo();
            RecalcularResumo();
        }
    }

    partial void OnDataFimFiltroChanged(DateTime value)
    {
        if (UsarPeriodoPersonalizado)
        {
            AtualizarTextoPeriodo();
            RecalcularResumo();
        }
    }

    [RelayCommand]
    private async Task ReativarTransacaoAsync(MovimentacaoItem? item)
    {
        if (item == null) return;
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para reativar lançamentos.");
            return;
        }

        try
        {
            item.ModelOriginal.Ativo = true;
            await _supabaseClient.From<Movimentacao>().Update(item.ModelOriginal);
            await _db.SaveAsync(item.ModelOriginal);
            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível reativar: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ExcluirDefinitivoTransacaoAsync(MovimentacaoItem? item)
    {
        if (item == null) return;
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir definitivamente.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Exclusão Permanente",
            $"ATENÇÃO: Deseja apagar DEFINITIVAMENTE \"{item.Descricao}\" ({item.ValorTexto})? Esta ação não pode ser desfeita.",
            "Apagar de vez",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            await _supabaseClient.From<Movimentacao>().Delete(item.ModelOriginal);
            await _db.DeleteAsync(item.ModelOriginal);
            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível excluir definitivamente: {ex.Message}");
        }
    }
    private async Task CarregarFinanciamentosAsync()
    {
        var vendoInativos = string.Equals(FiltroFinanciamentoSelecionado, "Inativos", StringComparison.OrdinalIgnoreCase);

        var dividas = (await _db.GetAllAsync<Divida>())
            .Where(d => vendoInativos ? !(d.Ativo ?? true) : (d.Ativo ?? true))
            .ToList();

        var movsDividas = _todasMovimentacoes
            .Where(m => !string.IsNullOrWhiteSpace(m.DividaId) && (vendoInativos || (m.Ativo ?? true)))
            .ToList();

        Financiamentos.Clear();
        foreach (var d in dividas.OrderByDescending(x => x.CriadoEm))
        {
            var parcelas = movsDividas
                .Where(m => m.DividaId == d.Id)
                .OrderBy(m => m.NumeroParcela ?? int.MaxValue)
                .ThenBy(m => m.DataVencimento)
                .ToList();

            var pendentesLista = parcelas
                .Where(p => !string.Equals(p.Status, "PAGO", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var totalParcelas = d.QuantidadeParcelas > 0 ? d.QuantidadeParcelas : parcelas.Count;
            var pendentes = pendentesLista.Count;
            var saldoDevedor = pendentesLista.Sum(p => p.Valor);
            var quitadoTotal = !vendoInativos && pendentes == 0 && parcelas.Count > 0;
            var pagas = quitadoTotal ? totalParcelas : Math.Max(0, totalParcelas - pendentes);

            var quitacaoInfo = d.ValorQuitacaoAntecipada.HasValue && d.ValorQuitacaoAntecipada.Value > 0 && !quitadoTotal && !vendoInativos
                ? $"Quitação antecipada: {d.ValorQuitacaoAntecipada.Value.ToString("C2", Pt)} • "
                : "";

            var item = new FinanciamentoItem
            {
                Id = d.Id,
                Descricao = d.Descricao,
                ResumoValores = $"Total: {d.ValorTotal.ToString("C2", Pt)} ({totalParcelas}x de {d.ValorParcela.ToString("C2", Pt)})",
                ResumoQuitacao = vendoInativos
                    ? "Contrato inativado"
                    : quitadoTotal
                        ? "Contrato 100% quitado"
                        : $"{quitacaoInfo}Saldo devedor: {saldoDevedor.ToString("C2", Pt)}",
                Progresso = totalParcelas > 0 ? (double)pagas / totalParcelas : 0,
                ProgressoTexto = vendoInativos
                    ? $"{pagas}/{totalParcelas} pagas • inativo"
                    : quitadoTotal
                        ? "Quitado"
                        : $"{pagas}/{totalParcelas} pagas • {pendentes} pendente(s)",
                SaldoDevedor = saldoDevedor,
                TemPendentes = pendentes > 0,
                ModelOriginal = d
            };

            foreach (var p in parcelas)
            {
                var pago = string.Equals(p.Status, "PAGO", StringComparison.OrdinalIgnoreCase);
                var atrasada = !pago && p.DataVencimento.Date < DateTime.Today;
                var tituloParcela = p.NumeroParcela.HasValue
                    ? $"Parcela {p.NumeroParcela}/{totalParcelas} ({p.DataVencimento:dd/MM/yyyy})"
                    : $"Quitação Antecipada ({p.DataVencimento:dd/MM/yyyy})";

                item.Parcelas.Add(new ParcelaFinanciamentoItem
                {
                    Titulo = tituloParcela,
                    ValorTexto = p.Valor.ToString("C2", Pt),
                    StatusTexto = pago ? "PAGA" : vendoInativos ? "CANCELADA" : atrasada ? "VENCIDA" : "PENDENTE",
                    EhPendente = !vendoInativos && !pago,
                    CorTextoStatus = pago
                        ? Color.FromArgb("#15803D")
                        : vendoInativos
                            ? Color.FromArgb("#64748B")
                            : atrasada ? Color.FromArgb("#DC2626") : Color.FromArgb("#EA580C"),
                    ModelOriginal = p
                });
            }

            Financiamentos.Add(item);
        }
    }

    [RelayCommand]
    private async Task ReativarFinanciamentoAsync(FinanciamentoItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para reativar o contrato.");
            return;
        }

        try
        {
            var parcelasDoContrato = _todasMovimentacoes
                .Where(m => m.DividaId == item.Id && !string.Equals(m.Status, "PAGO", StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var p in parcelasDoContrato)
            {
                p.Ativo = true;
                await _supabaseClient.From<Movimentacao>().Update(p);
                await _db.SaveAsync(p);
            }

            item.ModelOriginal.Ativo = true;
            await _supabaseClient.From<Divida>().Update(item.ModelOriginal);
            await _db.SaveAsync(item.ModelOriginal);

            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível reativar o contrato: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ExcluirDefinitivoFinanciamentoAsync(FinanciamentoItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir definitivamente.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Exclusão Permanente",
            $"ATENÇÃO: Deseja apagar DEFINITIVAMENTE o contrato \"{item.Descricao}\" e todas as suas parcelas? Esta ação não pode ser desfeita.",
            "Apagar de vez",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            // Remove primeiro todas as parcelas vinculadas (chave estrangeira)
            var parcelasDoContrato = _todasMovimentacoes
                .Where(m => m.DividaId == item.Id)
                .ToList();

            foreach (var p in parcelasDoContrato)
            {
                await _supabaseClient.From<Movimentacao>().Delete(p);
                await _db.DeleteAsync(p);
            }

            await _supabaseClient.From<Divida>().Delete(item.ModelOriginal);
            await _db.DeleteAsync(item.ModelOriginal);

            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível excluir definitivamente: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task QuitarAntecipadoAsync(FinanciamentoItem? item)
    {
        if (item == null || !item.TemPendentes) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para quitar o contrato.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        var valorSugerido = item.ModelOriginal.ValorQuitacaoAntecipada.HasValue &&
                            item.ModelOriginal.ValorQuitacaoAntecipada.Value > 0
            ? item.ModelOriginal.ValorQuitacaoAntecipada.Value
            : item.SaldoDevedor;

        var entrada = await pagina.DisplayPromptAsync(
            "Quitação Antecipada",
            $"Saldo devedor atual: {item.SaldoDevedor.ToString("C2", Pt)}.\nInforme o valor negociado para quitação (R$):",
            accept: "Continuar",
            cancel: "Cancelar",
            keyboard: Keyboard.Numeric,
            initialValue: valorSugerido.ToString("0.00", Pt));

        if (string.IsNullOrWhiteSpace(entrada)) return;

        var limpo = entrada.Trim().Replace("R$", "").Replace(".", "").Replace(",", ".").Trim();
        if (!decimal.TryParse(limpo, NumberStyles.Any, CultureInfo.InvariantCulture, out var valorQuitacao) || valorQuitacao <= 0)
        {
            await ExibirAlerta("Valor inválido", "Informe um valor maior que zero.");
            return;
        }

        var economia = item.SaldoDevedor - valorQuitacao;
        var textoEconomia = economia > 0
            ? $"\nEconomia de juros: {economia.ToString("C2", Pt)}."
            : string.Empty;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Confirmar Quitação",
            $"Quitar \"{item.Descricao}\" por {valorQuitacao.ToString("C2", Pt)}?{textoEconomia}\nAs parcelas pendentes serão inativadas.",
            "Quitar Agora",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            var formas = await _db.GetAllAsync<FormaPagamento>();
            var formaPadrao = formas.FirstOrDefault();
            if (formaPadrao == null)
            {
                await ExibirAlerta("Configuração", "Nenhuma forma de pagamento encontrada.");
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
                ["p_divida_id"] = item.Id,
                ["p_categoria_id"] = item.ModelOriginal.CategoriaId,
                ["p_forma_pagamento_id"] = formaPadrao.Id,
                ["p_usuario_id"] = usuarioId,
                ["p_descricao"] = item.Descricao,
                ["p_valor_quitacao"] = valorQuitacao,
                ["p_data_pagamento"] = DateTime.Today.ToString("yyyy-MM-dd")
            };

            await _supabaseClient.Rpc("quitar_divida_antecipadamente", parametros);
            await ExibirAlerta("Contrato Quitado", $"Quitação registrada com sucesso!{textoEconomia}");
            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível quitar o contrato: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ExcluirFinanciamentoAsync(FinanciamentoItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para inativar o contrato.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Inativar Financiamento",
            $"Deseja inativar o contrato \"{item.Descricao}\" e cancelar suas parcelas pendentes? Parcelas já pagas permanecerão no histórico.",
            "Inativar",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            await _supabaseClient.Rpc("inativar_divida_com_parcelas", new Dictionary<string, object?>
            {
                ["p_divida_id"] = item.Id
            });

            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível inativar o contrato: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task PagarParcelaAsync(ParcelaFinanciamentoItem? parcela)
    {
        if (parcela == null || !parcela.EhPendente) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para registrar o pagamento.");
            return;
        }

        try
        {
            parcela.ModelOriginal.Status = "PAGO";
            parcela.ModelOriginal.DataPagamento = DateTime.Today;

            await _supabaseClient.From<Movimentacao>().Update(parcela.ModelOriginal);
            await _db.SaveAsync(parcela.ModelOriginal);
            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível pagar a parcela: {ex.Message}");
        }
    }

    private void RecalcularProjecoes()
    {
        var ativas = _todasMovimentacoes.Where(m => m.Ativo ?? true).ToList();
        var inicioMesAtual = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

        // 1. Contas Pendentes (A Receber vs. A Pagar)
        decimal aReceber = 0;
        decimal aPagar = 0;

        foreach (var m in ativas.Where(x => !string.Equals(x.Status, "PAGO", StringComparison.OrdinalIgnoreCase)))
        {
            _mapaCategorias.TryGetValue(m.CategoriaId, out var cat);
            if (string.Equals(cat?.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase))
                aReceber += m.Valor;
            else
                aPagar += m.Valor;
        }

        var saldoProj = aReceber - aPagar;
        TotalReceberFuturoTexto = aReceber.ToString("C2", Pt);
        TotalPagarFuturoTexto = aPagar.ToString("C2", Pt);
        SaldoProjetadoTexto = saldoProj.ToString("C2", Pt);
        CorSaldoProjetado = saldoProj >= 0 ? Color.FromArgb("#15803D") : Color.FromArgb("#DC2626");

        // 2. Fluxo Projetado (Mês Atual + Próximos 5 Meses)
        ProjecoesMensais.Clear();
        for (int i = 0; i < 6; i++)
        {
            var mes = inicioMesAtual.AddMonths(i);
            var doMes = ativas.Where(m => m.DataVencimento.Year == mes.Year && m.DataVencimento.Month == mes.Month);

            decimal rec = 0, desp = 0;
            foreach (var m in doMes)
            {
                _mapaCategorias.TryGetValue(m.CategoriaId, out var cat);
                if (string.Equals(cat?.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase))
                    rec += m.Valor;
                else
                    desp += m.Valor;
            }

            var saldo = rec - desp;
            var nomeMes = mes.ToString("MMM/yyyy", Pt);
            nomeMes = char.ToUpper(nomeMes[0]) + nomeMes[1..];

            ProjecoesMensais.Add(new ProjecaoMesItem
            {
                MesTexto = nomeMes,
                ReceitasTexto = $"+ {rec.ToString("C2", Pt)}",
                DespesasTexto = $"- {desp.ToString("C2", Pt)}",
                SaldoTexto = saldo.ToString("C2", Pt),
                CorSaldo = saldo >= 0 ? Color.FromArgb("#15803D") : Color.FromArgb("#DC2626")
            });
        }

        // 3. Distribuição de Despesas por Categoria (com filtro de escopo)
        ResumoCategorias.Clear();
        var escopo = EscopoProjecaoSelecionado ?? "Mês Atual";

        var saidas = ativas.Where(m =>
        {
            _mapaCategorias.TryGetValue(m.CategoriaId, out var cat);
            if (string.Equals(cat?.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase))
                return false;

            return escopo switch
            {
                "Mês Atual" => m.DataVencimento.Year == DateTime.Today.Year &&
                               m.DataVencimento.Month == DateTime.Today.Month,
                "Somente Pagas" => string.Equals(m.Status, "PAGO", StringComparison.OrdinalIgnoreCase),
                _ => true
            };
        }).ToList();

        var totalSaidas = saidas.Sum(x => x.Valor);
        if (totalSaidas > 0)
        {
            var porCategoria = saidas
                .GroupBy(m => _mapaCategorias.TryGetValue(m.CategoriaId, out var c) ? c.Nome : "Outros")
                .Select(g => new { Nome = g.Key, Total = g.Sum(x => x.Valor) })
                .OrderByDescending(x => x.Total);

            foreach (var item in porCategoria)
            {
                var pct = (double)(item.Total / totalSaidas);
                ResumoCategorias.Add(new CategoriaResumoItem
                {
                    Nome = item.Nome,
                    ValorTexto = item.Total.ToString("C2", Pt),
                    PercentualTexto = $"{pct * 100:0.#}%",
                    Proporcao = pct
                });
            }
        }

        // 4. Centro de Custo — Rentabilidade e Consumo Médio (KM/L) por Veículo
        RentabilidadeVeiculos.Clear();

        var movsEscopo = ativas.Where(m => escopo switch
        {
            "Mês Atual" => m.DataVencimento.Year == DateTime.Today.Year &&
                           m.DataVencimento.Month == DateTime.Today.Month,
            "Somente Pagas" => string.Equals(m.Status, "PAGO", StringComparison.OrdinalIgnoreCase),
            _ => true
        }).ToList();

        var acumulador = new Dictionary<string, (decimal Receita, decimal Despesa, decimal Litros)>();

        foreach (var m in movsEscopo)
        {
            string? veiculoId = m.VeiculoId;
            if (string.IsNullOrWhiteSpace(veiculoId) &&
                !string.IsNullOrWhiteSpace(m.ViagemId) &&
                _mapaViagens.TryGetValue(m.ViagemId, out var vg))
            {
                veiculoId = vg.VeiculoId;
            }

            if (string.IsNullOrWhiteSpace(veiculoId)) continue;

            _mapaCategorias.TryGetValue(m.CategoriaId, out var cat);
            var ehEntrada = string.Equals(cat?.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase);

            acumulador.TryGetValue(veiculoId, out var atual);
            if (ehEntrada) atual.Receita += m.Valor;
            else atual.Despesa += m.Valor;

            if ((m.QuantidadeLitros ?? 0m) > 0m)
                atual.Litros += m.QuantidadeLitros!.Value;

            acumulador[veiculoId] = atual;
        }

        // Soma os KM rodados por veículo respeitando o mesmo escopo
        var kmPorVeiculo = new Dictionary<string, decimal>();
        foreach (var vg in _mapaViagens.Values)
        {
            if (string.IsNullOrWhiteSpace(vg.VeiculoId)) continue;

            var dataVg = vg.DataInicio ?? vg.CriadoEm;
            bool entraNoEscopo = escopo switch
            {
                "Mês Atual" => dataVg.HasValue &&
                               dataVg.Value.Year == DateTime.Today.Year &&
                               dataVg.Value.Month == DateTime.Today.Month,
                "Somente Pagas" => string.Equals(vg.Status, "CONCLUIDA", StringComparison.OrdinalIgnoreCase),
                _ => true
            };

            if (!entraNoEscopo) continue;

            var km = vg.DistanciaRealKm.HasValue && vg.DistanciaRealKm.Value > 0
                ? vg.DistanciaRealKm.Value
                : ((vg.HodometroFinal ?? 0m) > vg.HodometroInicial ? vg.HodometroFinal!.Value - vg.HodometroInicial : 0m);

            if (km <= 0) continue;

            kmPorVeiculo.TryGetValue(vg.VeiculoId, out var kmAtual);
            kmPorVeiculo[vg.VeiculoId] = kmAtual + km;
        }

        foreach (var par in acumulador.OrderByDescending(x => x.Value.Receita - x.Value.Despesa))
        {
            _mapaVeiculos.TryGetValue(par.Key, out var v);
            var titulo = v != null ? $"{v.Placa.ToUpperInvariant()} • {v.Modelo}" : "Veículo";
            var lucro = par.Value.Receita - par.Value.Despesa;

            kmPorVeiculo.TryGetValue(par.Key, out var kmTotal);
            var consumoTexto = kmTotal > 0 && par.Value.Litros > 0
                ? $"Consumo médio: {(kmTotal / par.Value.Litros).ToString("N2", Pt)} KM/L"
                : string.Empty;

            RentabilidadeVeiculos.Add(new RentabilidadeVeiculoItem
            {
                PlacaModelo = titulo,
                ReceitasTexto = $"+ {par.Value.Receita.ToString("C2", Pt)}",
                DespesasTexto = $"- {par.Value.Despesa.ToString("C2", Pt)}",
                LucroTexto = lucro.ToString("C2", Pt),
                ConsumoMedioTexto = consumoTexto,
                CorLucro = lucro >= 0 ? Color.FromArgb("#15803D") : Color.FromArgb("#DC2626")
            });
        }
    }

    [RelayCommand]
    private async Task ExportarExtratoAsync()
    {
        var itens = _transacoesFiltradas.Where(t => t.EhAtivo).ToList();
        if (itens.Count == 0)
        {
            await ExibirAlerta("Extrato vazio", "Não há lançamentos ativos no período selecionado para exportar.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        var escolha = await pagina.DisplayActionSheetAsync(
            "Exportar Relatório Financeiro",
            "Cancelar",
            null,
            "Planilha Excel (CSV)",
            "Relatório em PDF");

        if (escolha == "Planilha Excel (CSV)")
            await ExportarExtratoCsvAsync();
        else if (escolha == "Relatório em PDF")
            await ExportarExtratoPdfAsync(itens);
    }

    private async Task ExportarExtratoPdfAsync(List<MovimentacaoItem> itens)
    {
        try
        {
            var nomeArquivo = $"Relatorio_Financeiro_InovaLog_{DateTime.Now:yyyyMMdd_HHmm}.pdf";
            var caminho = Path.Combine(FileSystem.CacheDirectory, nomeArquivo);

            const float largura = 595f; // A4
            const float altura = 842f;
            const float margem = 36f;

            using var paintHeaderBg = new SKPaint { Color = SKColor.Parse("#2C63B1"), IsAntialias = true };
            using var paintTitulo = new SKPaint { Color = SKColors.White, TextSize = 18, IsAntialias = true, Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold) };
            using var paintSub = new SKPaint { Color = SKColor.Parse("#E0F2FE"), TextSize = 10, IsAntialias = true };
            using var paintSecao = new SKPaint { Color = SKColor.Parse("#0F172A"), TextSize = 12, IsAntialias = true, Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold) };
            using var paintTexto = new SKPaint { Color = SKColor.Parse("#334155"), TextSize = 9.5f, IsAntialias = true };
            using var paintBold = new SKPaint { Color = SKColor.Parse("#0F172A"), TextSize = 9.5f, IsAntialias = true, Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold) };
            using var paintVerde = new SKPaint { Color = SKColor.Parse("#15803D"), TextSize = 9.5f, IsAntialias = true, Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold) };
            using var paintVermelho = new SKPaint { Color = SKColor.Parse("#DC2626"), TextSize = 9.5f, IsAntialias = true, Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold) };
            using var paintLinha = new SKPaint { Color = SKColor.Parse("#E2E8F0"), StrokeWidth = 1 };
            using var paintBox = new SKPaint { Color = SKColor.Parse("#F8FAFC"), IsAntialias = true };

            using (var stream = File.Create(caminho))
            using (var doc = SKDocument.CreatePdf(stream))
            {
                var canvas = doc.BeginPage(largura, altura);

                // Cabeçalho azul
                canvas.DrawRect(0, 0, largura, 74, paintHeaderBg);
                canvas.DrawText("InovaLog — Relatório Financeiro", margem, 34, paintTitulo);
                canvas.DrawText($"Período: {PeriodoTexto}   •   Emitido em: {DateTime.Now:dd/MM/yyyy HH:mm}", margem, 54, paintSub);

                // Quadro de resumo
                canvas.DrawRoundRect(margem, 90, largura - (margem * 2), 64, 8, 8, paintBox);
                canvas.DrawText($"Saldo Realizado: {SaldoRealizadoTexto}", margem + 12, 112, paintSecao);
                canvas.DrawText($"Receitas: {TotalReceitasTexto}", margem + 12, 134, paintVerde);
                canvas.DrawText($"Despesas Gerais: {TotalDespesasGeraisTexto}", margem + 195, 134, paintVermelho);
                canvas.DrawText($"Combustível: {TotalCombustivelTexto}", margem + 385, 134, paintBold);

                // Cabeçalho da tabela
                float y = 180f;
                void DesenharCabecalhoTabela(SKCanvas c, float posY)
                {
                    c.DrawText("Data", margem, posY, paintBold);
                    c.DrawText("Descrição", margem + 62, posY, paintBold);
                    c.DrawText("Categoria", margem + 255, posY, paintBold);
                    c.DrawText("Status", margem + 370, posY, paintBold);
                    c.DrawText("Valor", margem + 450, posY, paintBold);
                    c.DrawLine(margem, posY + 6, largura - margem, posY + 6, paintLinha);
                }

                DesenharCabecalhoTabela(canvas, y);
                y += 22f;

                foreach (var item in itens)
                {
                    if (y > altura - 50f)
                    {
                        doc.EndPage();
                        canvas = doc.BeginPage(largura, altura);
                        y = 46f;
                        DesenharCabecalhoTabela(canvas, y);
                        y += 22f;
                    }

                    var m = item.ModelOriginal;
                    _mapaCategorias.TryGetValue(m.CategoriaId, out var cat);

                    var desc = Truncar(item.Descricao, 34);
                    var nomeCat = Truncar(cat?.Nome ?? "Geral", 20);

                    canvas.DrawText(m.DataVencimento.ToString("dd/MM/yyyy"), margem, y, paintTexto);
                    canvas.DrawText(desc, margem + 62, y, paintTexto);
                    canvas.DrawText(nomeCat, margem + 255, y, paintTexto);
                    canvas.DrawText(item.StatusTexto, margem + 370, y, paintTexto);
                    canvas.DrawText(item.ValorTexto, margem + 450, y, item.EhEntrada ? paintVerde : paintVermelho);

                    canvas.DrawLine(margem, y + 6, largura - margem, y + 6, paintLinha);
                    y += 20f;
                }

                doc.EndPage();
                doc.Close();
            }

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = $"Relatório Financeiro PDF ({PeriodoTexto})",
                File = new ShareFile(caminho)
            });
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro ao gerar PDF", $"Não foi possível gerar o PDF: {ex.Message}");
        }
    }

    private static string Truncar(string? texto, int max)
    {
        var t = (texto ?? string.Empty).Trim();
        return t.Length <= max ? t : t[..(max - 1)] + "…";
    }

    [RelayCommand]
    private async Task ExportarExtratoCsvAsync()
    {
        var itens = _transacoesFiltradas.Where(t => t.EhAtivo).ToList();
        if (itens.Count == 0)
        {
            await ExibirAlerta("Extrato vazio", "Não há lançamentos ativos no período selecionado para exportar.");
            return;
        }

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("Data;Descricao;Categoria;Origem;Tipo;Status;Valor");

            foreach (var item in itens)
            {
                var m = item.ModelOriginal;
                _mapaCategorias.TryGetValue(m.CategoriaId, out var cat);

                var data = m.DataVencimento.ToString("dd/MM/yyyy");
                var desc = LimparCsv(item.Descricao);
                var nomeCat = LimparCsv(cat?.Nome ?? "Geral");
                var origem = LimparCsv(item.OrigemBadge);
                var tipo = item.EhEntrada ? "ENTRADA" : "SAIDA";
                var status = item.StatusTexto;
                var valor = (item.EhEntrada ? m.Valor : -m.Valor).ToString("0.00", Pt);

                sb.AppendLine($"{data};{desc};{nomeCat};{origem};{tipo};{status};{valor}");
            }

            var nomeArquivo = $"Extrato_InovaLog_{DateTime.Now:yyyyMMdd_HHmm}.csv";
            var caminho = Path.Combine(FileSystem.CacheDirectory, nomeArquivo);

            // UTF-8 com BOM para abrir acentos corretamente no Excel
            await File.WriteAllTextAsync(caminho, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = $"Extrato Financeiro ({PeriodoTexto})",
                File = new ShareFile(caminho)
            });
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro ao exportar", $"Não foi possível gerar o arquivo: {ex.Message}");
        }
    }

    private static string LimparCsv(string? texto) =>
        (texto ?? string.Empty).Replace(";", ",").Replace("\r", " ").Replace("\n", " ").Trim();
}