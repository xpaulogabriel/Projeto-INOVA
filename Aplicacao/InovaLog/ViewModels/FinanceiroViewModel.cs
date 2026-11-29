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

namespace InovaLog.ViewModels;

public class MovimentacaoItem
{
    public string Id { get; init; } = string.Empty;
    public string Descricao { get; init; } = string.Empty;
    public string Subtitulo { get; init; } = string.Empty;
    public string OrigemBadge { get; init; } = string.Empty;
    public string ValorTexto { get; init; } = string.Empty;
    public string StatusTexto { get; init; } = string.Empty;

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
    public Divida ModelOriginal { get; init; } = null!;
    public ObservableCollection<ParcelaFinanciamentoItem> Parcelas { get; } = new();
}

public partial class FinanceiroViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");
    private const int TamanhoPagina = 15;

    private readonly DatabaseService _db;
    private readonly Supabase.Client _supabaseClient;

    private List<Movimentacao> _todasMovimentacoes = new();
    private Dictionary<int, Categoria> _mapaCategorias = new();
    private Dictionary<string, Viagem> _mapaViagens = new();
    private List<MovimentacaoItem> _transacoesFiltradas = new();
    private int _exibidas = TamanhoPagina;

    public ObservableCollection<MovimentacaoItem> Transacoes { get; } = new();
    public ObservableCollection<FinanciamentoItem> Financiamentos { get; } = new();
    public List<string> OpcoesFiltroTipo { get; } = new() { "Todas", "Receitas", "Despesas", "Pendentes", "Inativos" };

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

    public FinanceiroViewModel(DatabaseService db, Supabase.Client supabaseClient)
    {
        _db = db;
        _supabaseClient = supabaseClient;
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
                var respMovs = await _supabaseClient.From<Movimentacao>().Get();
                var respCats = await _supabaseClient.From<Categoria>().Get();
                var respViagens = await _supabaseClient.From<Viagem>().Get();
                var respDividas = await _supabaseClient.From<Divida>().Get();
                await _db.ReplaceAllSyncedAsync(respDividas.Models);

                await _db.ReplaceAllSyncedAsync(respMovs.Models);
                if (respCats.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respCats.Models);
                await _db.ReplaceAllSyncedAsync(respViagens.Models);
            }

            _todasMovimentacoes = await _db.GetAllAsync<Movimentacao>();
            _mapaCategorias = (await _db.GetAllAsync<Categoria>()).ToDictionary(c => c.Id, c => c);
            _mapaViagens = (await _db.GetAllAsync<Viagem>()).ToDictionary(v => v.Id, v => v);

            RecalcularResumo();
            await CarregarFinanciamentosAsync();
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

            listaMontada.Add(new MovimentacaoItem
            {
                Id = m.Id,
                Descricao = string.IsNullOrWhiteSpace(m.Descricao) ? nomeCat : m.Descricao,
                Subtitulo = $"{nomeCat} • {m.DataVencimento:dd/MM/yyyy}",
                OrigemBadge = origem,
                ValorTexto = $"{sinal} {m.Valor.ToString("C2", Pt)}",
                StatusTexto = pago ? "PAGO" : "PENDENTE",
                EhEntrada = ehEntrada,
                EhPendente = ativo && !pago,
                CorValor = corValor,
                CorFundoIcone = corFundoIcone,
                IconeSource = icone,
                CorFundoStatus = pago ? Color.FromArgb("#DCFCE7") : Color.FromArgb("#FFEDD5"),
                CorTextoStatus = pago ? Color.FromArgb("#15803D") : Color.FromArgb("#EA580C"),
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
                   (filtro == "Pendentes" && t.EhPendente))) &&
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

    private void AtualizarGrafico(double receitas, double despesasGerais, double combustivel)
    {
        Series = new ISeries[]
        {
            CriarBarra("Receitas", new double?[] { receitas, null, null }, "#10B981"),
            CriarBarra("Despesas Gerais", new double?[] { null, despesasGerais, null }, "#EF4444"),
            CriarBarra("Combustível", new double?[] { null, null, combustivel }, "#F59E0B")
        };

        XAxes = new Axis[]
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

        YAxes = new Axis[]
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
        var dividas = await _db.GetAllAsync<Divida>();
        var movsAtivas = _todasMovimentacoes.Where(m => (m.Ativo ?? true) && !string.IsNullOrWhiteSpace(m.DividaId)).ToList();

        Financiamentos.Clear();
        foreach (var d in dividas.OrderByDescending(x => x.CriadoEm))
        {
            var parcelas = movsAtivas
                .Where(m => m.DividaId == d.Id)
                .OrderBy(m => m.NumeroParcela ?? 0)
                .ThenBy(m => m.DataVencimento)
                .ToList();

            var totalParcelas = d.QuantidadeParcelas > 0 ? d.QuantidadeParcelas : parcelas.Count;
            var pagas = parcelas.Count(p => string.Equals(p.Status, "PAGO", StringComparison.OrdinalIgnoreCase));
            var pendentes = Math.Max(0, totalParcelas - pagas);
            var saldoDevedor = parcelas.Where(p => !string.Equals(p.Status, "PAGO", StringComparison.OrdinalIgnoreCase)).Sum(p => p.Valor);

            var quitacaoInfo = d.ValorQuitacaoAntecipada.HasValue && d.ValorQuitacaoAntecipada.Value > 0
                ? $"Quitação antecipada: {d.ValorQuitacaoAntecipada.Value.ToString("C2", Pt)} • "
                : "";

            var item = new FinanciamentoItem
            {
                Id = d.Id,
                Descricao = d.Descricao,
                ResumoValores = $"Total: {d.ValorTotal.ToString("C2", Pt)} ({totalParcelas}x de {d.ValorParcela.ToString("C2", Pt)})",
                ResumoQuitacao = $"{quitacaoInfo}Saldo devedor: {saldoDevedor.ToString("C2", Pt)}",
                Progresso = totalParcelas > 0 ? (double)pagas / totalParcelas : 0,
                ProgressoTexto = $"{pagas}/{totalParcelas} pagas • {pendentes} pendente(s)",
                ModelOriginal = d
            };

            foreach (var p in parcelas)
            {
                var pago = string.Equals(p.Status, "PAGO", StringComparison.OrdinalIgnoreCase);
                item.Parcelas.Add(new ParcelaFinanciamentoItem
                {
                    Titulo = $"Parcela {p.NumeroParcela}/{totalParcelas} ({p.DataVencimento:dd/MM/yyyy})",
                    ValorTexto = p.Valor.ToString("C2", Pt),
                    StatusTexto = pago ? "PAGA" : "PENDENTE",
                    EhPendente = !pago,
                    CorTextoStatus = pago ? Color.FromArgb("#15803D") : Color.FromArgb("#EA580C"),
                    ModelOriginal = p
                });
            }

            Financiamentos.Add(item);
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

    [RelayCommand]
    private async Task ExcluirFinanciamentoAsync(FinanciamentoItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir o contrato.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Excluir Financiamento",
            $"Deseja excluir o contrato \"{item.Descricao}\" e inativar suas parcelas pendentes?",
            "Excluir",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            foreach (var p in item.Parcelas.Where(x => x.EhPendente))
            {
                p.ModelOriginal.Ativo = false;
                await _supabaseClient.From<Movimentacao>().Update(p.ModelOriginal);
                await _db.SaveAsync(p.ModelOriginal);
            }

            await _supabaseClient.From<Divida>().Delete(item.ModelOriginal);
            await _db.DeleteAsync(item.ModelOriginal);
            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Não foi possível excluir", $"Se já existem parcelas pagas vinculadas, o contrato não pode ser removido fisicamente. Detalhe: {ex.Message}");
        }
    }
}