using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;
using InovaLog.Views;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Networking;
using Microsoft.Maui.Storage;

namespace InovaLog.ViewModels;

// ==================================================================
// ITENS EXIBIDOS NA TELA INICIAL
// ==================================================================

public class AlertaDashboardItem
{
    public string Titulo { get; init; } = string.Empty;
    public string Detalhe { get; init; } = string.Empty;
    public string Badge { get; init; } = string.Empty;
    public Color CorFundoBadge { get; init; } = Color.FromArgb("#FEE2E2");
    public Color CorTextoBadge { get; init; } = Color.FromArgb("#DC2626");
    public ModuloApp ModuloDestino { get; init; }
}

public class AtividadeViagem
{
    public string ViagemId { get; init; } = string.Empty;
    public string Codigo { get; init; } = string.Empty;
    public string Rota { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public Color CorFundoStatus { get; init; } = Colors.Transparent;
    public Color CorTextoStatus { get; init; } = Colors.Black;
    public string RodapeEsquerda { get; init; } = string.Empty;
    public string RodapeDireita { get; init; } = string.Empty;
    public Color CorRodapeDireita { get; init; } = Color.FromArgb("#64748B");
}

public class RotaLucrativa
{
    public int Posicao { get; init; }
    public string PosicaoTexto => $"{Posicao}º";
    public string Rota { get; init; } = string.Empty;
    public decimal ValorLiquido { get; init; }
    public string ValorTexto { get; init; } = string.Empty;
    public Color CorValor { get; init; } = Colors.Black;
    public Color CorFundoPosicao { get; init; } = Colors.Transparent;
    public Color CorTextoPosicao { get; init; } = Colors.Black;
}

public class ResultadoBusca
{
    public string? ItemId { get; init; }
    public string Titulo { get; init; } = string.Empty;
    public string Detalhe { get; init; } = string.Empty;
    public string Tipo { get; init; } = string.Empty;
    public ModuloApp Modulo { get; init; }
}

// ==================================================================
// VIEW MODEL DA TELA INICIAL
// ==================================================================

public partial class HomeViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");
    private const string ChaveMetaMensal = "inovalog_meta_mensal_fretes";

    private readonly DatabaseService _db;
    private readonly SyncService _syncService;
    private readonly Supabase.Client _supabaseClient;

    private List<ResultadoBusca> _indiceBusca = new();

    // ---------------- CABEÇALHO ----------------
    [ObservableProperty] private string nomeUsuario = string.Empty;
    [ObservableProperty] private string rotuloPerfil = string.Empty;
    [ObservableProperty] private string iniciais = string.Empty;
    [ObservableProperty] private string textoStatus = "ONLINE";
    [ObservableProperty] private Color corStatus = Color.FromArgb("#10B981");

    // ---------------- SINCRONIZAÇÃO ----------------
    [ObservableProperty] private bool sincronizando;
    [ObservableProperty] private int pendentesSync;
    public bool PodeSincronizar => !Sincronizando;
    public string TextoBotaoSync => Sincronizando
        ? "Sincronizando..."
        : PendentesSync > 0 ? $"Sincronizar ({PendentesSync})" : "Sincronizar";
    public Color CorFundoBotaoSync => PendentesSync > 0
        ? Color.FromArgb("#F59E0B")
        : Color.FromArgb("#33FFFFFF");

    // ---------------- PERMISSÕES ----------------
    [ObservableProperty] private bool acessoViagens;
    [ObservableProperty] private bool acessoFrota;
    [ObservableProperty] private bool acessoFinanceiro;
    [ObservableProperty] private bool mostrarAtividades;
    [ObservableProperty] private bool mostrarFinanceiro;
    [ObservableProperty] private bool carregando;

    // ---------------- RESUMO DO DIA (3 KPIs ADAPTÁVEIS AO PERFIL) ----------------
    public string DataHoje { get; }

    [ObservableProperty] private string kpi1Valor = "0";
    [ObservableProperty] private string kpi1Rotulo = "Viagens ativas";
    [ObservableProperty] private Color kpi1Cor = Color.FromArgb("#2C63B1");

    [ObservableProperty] private string kpi2Valor = "0";
    [ObservableProperty] private string kpi2Rotulo = "Na garagem";
    [ObservableProperty] private Color kpi2Cor = Color.FromArgb("#10B981");

    [ObservableProperty] private string kpi3Valor = "0";
    [ObservableProperty] private string kpi3Rotulo = "Alertas";
    [ObservableProperty] private Color kpi3Cor = Color.FromArgb("#10B981");

    // ---------------- PESQUISA RÁPIDA ----------------
    [ObservableProperty] private string textoBusca = string.Empty;
    [ObservableProperty] private string placeholderBusca = "Buscar viagens, veículos, rotas...";
    [ObservableProperty] private bool mostrarResultados;
    [ObservableProperty] private bool semResultados;
    public ObservableCollection<ResultadoBusca> Resultados { get; } = new();

    // ---------------- CENTRAL DE ALERTAS ----------------
    public ObservableCollection<AlertaDashboardItem> Alertas { get; } = new();
    [ObservableProperty] private bool temAlertas;

    // ---------------- CAIXA DO MÊS (SOMENTE FINANCEIRO) ----------------
    [ObservableProperty] private string saldoMesTexto = "R$ 0,00";
    [ObservableProperty] private Color corSaldoMes = Color.FromArgb("#0F172A");
    [ObservableProperty] private string aReceberMesTexto = "R$ 0,00";
    [ObservableProperty] private string aPagarMesTexto = "R$ 0,00";

    // ---------------- ÚLTIMAS ATIVIDADES / TOP 3 ----------------
    public ObservableCollection<AtividadeViagem> UltimasAtividades { get; } = new();
    public ObservableCollection<RotaLucrativa> TopRotas { get; } = new();
    [ObservableProperty] private string subtituloAtividades = "Ciclos de Viagem";
    [ObservableProperty] private bool temAtividades;
    [ObservableProperty] private bool temTopRotas;

    // ---------------- META MENSAL (SOMENTE FINANCEIRO) ----------------
    public string MesMeta { get; }
    [ObservableProperty] private string metaTexto = "R$ 0,00";
    [ObservableProperty] private string faturadoTexto = "R$ 0,00";
    [ObservableProperty] private string restanteTexto = "R$ 0,00";
    [ObservableProperty] private string percentualTexto = "0%";
    [ObservableProperty] private double progressoMeta;

    public HomeViewModel(DatabaseService db, SyncService syncService, Supabase.Client supabaseClient)
    {
        _db = db;
        _syncService = syncService;
        _supabaseClient = supabaseClient;

        var agora = DateTime.Now;
        DataHoje = $"Hoje, {agora.ToString("dd/MM", Pt)}";

        var mes = Pt.DateTimeFormat.GetMonthName(agora.Month);
        MesMeta = char.ToUpper(mes[0], Pt) + mes[1..];

        AtualizarSessao();
    }

    partial void OnSincronizandoChanged(bool value)
    {
        OnPropertyChanged(nameof(PodeSincronizar));
        OnPropertyChanged(nameof(TextoBotaoSync));
    }

    partial void OnPendentesSyncChanged(int value)
    {
        OnPropertyChanged(nameof(TextoBotaoSync));
        OnPropertyChanged(nameof(CorFundoBotaoSync));
    }

    // ==============================================================
    // SESSÃO / PERMISSÕES
    // ==============================================================
    public void AtualizarSessao()
    {
        NomeUsuario = SessaoPerfil.NomeUsuario;
        RotuloPerfil = SessaoPerfil.RotuloPerfil(SessaoPerfil.PerfilAtual);
        Iniciais = SessaoPerfil.Iniciais(NomeUsuario);

        AcessoViagens = SessaoPerfil.TemAcesso(ModuloApp.Viagens);
        AcessoFrota = SessaoPerfil.TemAcesso(ModuloApp.Frota);
        AcessoFinanceiro = SessaoPerfil.TemAcesso(ModuloApp.Financeiro);
        MostrarAtividades = SessaoPerfil.PodeVerAtividades();
        MostrarFinanceiro = SessaoPerfil.PodeVerFinanceiroNaHome();

        SubtituloAtividades = MostrarFinanceiro
            ? "Ciclos de Viagem & Custo/KM"
            : "Últimas Viagens Registradas";

        AtualizarPlaceholderBusca();

        var online = Connectivity.Current.NetworkAccess == NetworkAccess.Internet;
        TextoStatus = online ? "ONLINE" : "OFFLINE";
        CorStatus = online ? Color.FromArgb("#10B981") : Color.FromArgb("#F59E0B");
    }

    private void AtualizarPlaceholderBusca()
    {
        var itens = new List<string>();
        if (AcessoViagens) itens.Add("viagens");
        if (AcessoFrota) { itens.Add("veículos"); itens.Add("rotas"); }
        if (AcessoFinanceiro) itens.Add("lançamentos");

        PlaceholderBusca = itens.Count > 0
            ? $"Buscar {string.Join(", ", itens)}..."
            : "Pesquisa rápida...";
    }

    // ==============================================================
    // CARREGAMENTO REAL DO DASHBOARD (RESPEITANDO PERFIL)
    // ==============================================================
    public async Task CarregarDashboardAsync()
    {
        AtualizarSessao();
        Carregando = true;

        try
        {
            var viagens = await _db.GetAllAsync<Viagem>();
            if (!AcessoFrota && !AcessoFinanceiro)
            {
                var usuarios = await _db.GetAllAsync<Usuario>();
                var motoristas = await _db.GetAllAsync<Motorista>();
                var idsMotorista = ObterIdsMotoristaLogado(usuarios, motoristas);

                viagens = idsMotorista.Count > 0
                    ? viagens.Where(v => !string.IsNullOrWhiteSpace(v.MotoristaId) &&
                                         idsMotorista.Contains(v.MotoristaId)).ToList()
                    : new List<Viagem>();
            }
            var veiculos = (await _db.GetAllAsync<Veiculo>()).Where(v => v.Ativo ?? true).ToList();
            var rotas = await _db.GetAllAsync<Rota>();
            var planos = (await _db.GetAllAsync<PlanoManutencao>()).Where(p => p.Ativo ?? true).ToList();
            var historicos = await _db.GetAllAsync<HistoricoManutencao>();
            var movimentacoes = (await _db.GetAllAsync<Movimentacao>()).Where(m => m.Ativo ?? true).ToList();
            var categorias = (await _db.GetAllAsync<Categoria>()).ToDictionary(c => c.Id, c => c);

            var mapaVeiculos = veiculos.ToDictionary(v => v.Id, v => v);
            var mapaRotas = rotas.ToDictionary(r => r.Id, r => r);

            // Fila offline (quantos registros ainda aguardam subida)
            var pendMovs = (await _db.GetPendentesSincronizacaoAsync<Movimentacao>()).Count;
            var pendViagens = (await _db.GetPendentesSincronizacaoAsync<Viagem>()).Count;
            var pendManut = (await _db.GetPendentesSincronizacaoAsync<HistoricoManutencao>()).Count;
            PendentesSync = pendMovs + pendViagens + pendManut;

            // 1. Alertas pertinentes ao perfil
            var listaAlertas = new List<AlertaDashboardItem>();
            int alertasRevisao = 0;
            int contasVencidas = 0;

            if (AcessoFrota)
            {
                foreach (var p in planos)
                {
                    if (!mapaVeiculos.TryGetValue(p.VeiculoId ?? "", out var v)) continue;

                    var ultimaKm = historicos
                        .Where(h => h.PlanoManutencaoId == p.Id)
                        .OrderByDescending(h => h.KmRealizado)
                        .FirstOrDefault()?.KmRealizado ?? (p.KmBaseInicial ?? 0m);

                    var proximaKm = ultimaKm + (p.IntervaloKm ?? 0m);
                    var kmAtual = v.KmAcumulado ?? 0m;
                    var restanteKm = proximaKm - kmAtual;
                    var limiteAlerta = p.AlertaAntecipadoKm ?? 1000m;

                    if (proximaKm > 0 && restanteKm <= limiteAlerta)
                    {
                        alertasRevisao++;
                        bool vencida = restanteKm <= 0;
                        listaAlertas.Add(new AlertaDashboardItem
                        {
                            Titulo = $"{v.Placa.ToUpperInvariant()} • {p.Titulo}",
                            Detalhe = vencida
                                ? $"Passou {Math.Abs(restanteKm).ToString("N0", Pt)} KM do limite"
                                : $"Faltam {restanteKm.ToString("N0", Pt)} KM para a revisão",
                            Badge = vencida ? "VENCIDA" : "EM BREVE",
                            CorFundoBadge = vencida ? Color.FromArgb("#FEE2E2") : Color.FromArgb("#FEF3C7"),
                            CorTextoBadge = vencida ? Color.FromArgb("#DC2626") : Color.FromArgb("#D97706"),
                            ModuloDestino = ModuloApp.Frota
                        });
                    }
                }
            }

            if (AcessoFinanceiro)
            {
                var limiteProximo = DateTime.Today.AddDays(3);
                var pendentesFin = movimentacoes
                    .Where(m => !string.Equals(m.Status, "PAGO", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(m => m.DataVencimento)
                    .ToList();

                foreach (var m in pendentesFin)
                {
                    if (m.DataVencimento.Date < DateTime.Today)
                    {
                        contasVencidas++;
                        var dias = (DateTime.Today - m.DataVencimento.Date).Days;
                        listaAlertas.Add(new AlertaDashboardItem
                        {
                            Titulo = string.IsNullOrWhiteSpace(m.Descricao) ? "Lançamento vencido" : m.Descricao,
                            Detalhe = $"{Brl(m.Valor)} • venceu há {dias} dia(s)",
                            Badge = "VENCIDO",
                            CorFundoBadge = Color.FromArgb("#FEE2E2"),
                            CorTextoBadge = Color.FromArgb("#DC2626"),
                            ModuloDestino = ModuloApp.Financeiro
                        });
                    }
                    else if (m.DataVencimento.Date <= limiteProximo)
                    {
                        listaAlertas.Add(new AlertaDashboardItem
                        {
                            Titulo = string.IsNullOrWhiteSpace(m.Descricao) ? "Lançamento próximo" : m.Descricao,
                            Detalhe = $"{Brl(m.Valor)} • vence em {m.DataVencimento:dd/MM}",
                            Badge = "VENCE LOGO",
                            CorFundoBadge = Color.FromArgb("#FEF3C7"),
                            CorTextoBadge = Color.FromArgb("#D97706"),
                            ModuloDestino = ModuloApp.Financeiro
                        });
                    }
                }
            }

            Alertas.Clear();
            foreach (var a in listaAlertas.Take(5))
                Alertas.Add(a);
            TemAlertas = Alertas.Count > 0;

            // 2. Resumo do Dia (KPIs moldados ao perfil)
            var viagensAtivas = viagens.Where(v => EhViagemEmAndamento(v.Status)).ToList();
            var placasEmRota = viagensAtivas
                .Where(v => !string.IsNullOrWhiteSpace(v.VeiculoId))
                .Select(v => v.VeiculoId)
                .Distinct()
                .Count();
            var naGaragem = Math.Max(0, veiculos.Count - placasEmRota);

            var movsMesAtual = movimentacoes
                .Where(m => m.DataVencimento.Year == DateTime.Today.Year &&
                            m.DataVencimento.Month == DateTime.Today.Month)
                .ToList();

            if (AcessoFrota && AcessoFinanceiro)
            {
                // Gestor / Admin completo
                int totalCriticos = alertasRevisao + contasVencidas;
                Kpi1Valor = viagensAtivas.Count.ToString();
                Kpi1Rotulo = "Viagens ativas";
                Kpi1Cor = Color.FromArgb("#2C63B1");

                Kpi2Valor = naGaragem.ToString();
                Kpi2Rotulo = "Na garagem";
                Kpi2Cor = Color.FromArgb("#10B981");

                Kpi3Valor = totalCriticos.ToString();
                Kpi3Rotulo = "Alertas críticos";
                Kpi3Cor = totalCriticos > 0 ? Color.FromArgb("#DC2626") : Color.FromArgb("#10B981");
            }
            else if (AcessoFrota)
            {
                // Perfil Frota
                Kpi1Valor = viagensAtivas.Count.ToString();
                Kpi1Rotulo = "Viagens ativas";
                Kpi1Cor = Color.FromArgb("#2C63B1");

                Kpi2Valor = naGaragem.ToString();
                Kpi2Rotulo = "Na garagem";
                Kpi2Cor = Color.FromArgb("#10B981");

                Kpi3Valor = alertasRevisao.ToString();
                Kpi3Rotulo = "Alertas revisão";
                Kpi3Cor = alertasRevisao > 0 ? Color.FromArgb("#DC2626") : Color.FromArgb("#10B981");
            }
            else if (AcessoFinanceiro)
            {
                // Perfil Financeiro
                var pendentesMes = movsMesAtual.Count(m => !string.Equals(m.Status, "PAGO", StringComparison.OrdinalIgnoreCase));
                var pagasMes = movsMesAtual.Count(m => string.Equals(m.Status, "PAGO", StringComparison.OrdinalIgnoreCase));

                Kpi1Valor = contasVencidas.ToString();
                Kpi1Rotulo = "Contas vencidas";
                Kpi1Cor = contasVencidas > 0 ? Color.FromArgb("#DC2626") : Color.FromArgb("#10B981");

                Kpi2Valor = pendentesMes.ToString();
                Kpi2Rotulo = "Pendentes (mês)";
                Kpi2Cor = Color.FromArgb("#F59E0B");

                Kpi3Valor = pagasMes.ToString();
                Kpi3Rotulo = "Pagas (mês)";
                Kpi3Cor = Color.FromArgb("#10B981");
            }
            else
            {
                // Perfil Motorista / Operacional
                var concluidasMes = viagens.Count(v =>
                {
                    var data = v.DataInicio ?? v.CriadoEm;
                    return !EhViagemEmAndamento(v.Status) &&
                           data.HasValue &&
                           data.Value.Month == DateTime.Today.Month &&
                           data.Value.Year == DateTime.Today.Year;
                });

                Kpi1Valor = viagensAtivas.Count.ToString();
                Kpi1Rotulo = "Em andamento";
                Kpi1Cor = Color.FromArgb("#2C63B1");

                Kpi2Valor = concluidasMes.ToString();
                Kpi2Rotulo = "Concluídas (mês)";
                Kpi2Cor = Color.FromArgb("#10B981");

                Kpi3Valor = PendentesSync.ToString();
                Kpi3Rotulo = "Fila offline";
                Kpi3Cor = PendentesSync > 0 ? Color.FromArgb("#F59E0B") : Color.FromArgb("#10B981");
            }

            // 3. Caixa do Mês, Meta e Top 3 Rotas (somente se MostrarFinanceiro)
            if (MostrarFinanceiro)
            {
                CalcularCaixaEMeta(movsMesAtual, movimentacoes, categorias);
                CalcularTopRotas(viagens, movimentacoes, categorias, mapaRotas);
            }
            else
            {
                TopRotas.Clear();
                TemTopRotas = false;
            }

            // 4. Últimas Atividades (somente se MostrarAtividades; valores ocultos sem MostrarFinanceiro)
            if (MostrarAtividades)
                MontarUltimasAtividades(viagens, movimentacoes, categorias, mapaRotas, mapaVeiculos);
            else
            {
                UltimasAtividades.Clear();
                TemAtividades = false;
            }

            // 5. Índice de Pesquisa Rápida (somente o que o perfil pode acessar)
            MontarIndiceBusca(viagens, veiculos, rotas, movimentacoes, mapaRotas, mapaVeiculos);
            if (!string.IsNullOrWhiteSpace(TextoBusca))
                Buscar(TextoBusca);
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível carregar o painel: {ex.Message}");
        }
        finally
        {
            Carregando = false;
        }
    }

    private void CalcularCaixaEMeta(
        List<Movimentacao> movsMesAtual,
        List<Movimentacao> todasAtivas,
        Dictionary<int, Categoria> categorias)
    {
        decimal entradasPagasMes = 0, saidasPagasMes = 0, faturadoMes = 0;

        foreach (var m in movsMesAtual)
        {
            categorias.TryGetValue(m.CategoriaId, out var cat);
            var ehEntrada = string.Equals(cat?.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase);
            var pago = string.Equals(m.Status, "PAGO", StringComparison.OrdinalIgnoreCase);

            if (ehEntrada)
            {
                faturadoMes += m.Valor;
                if (pago) entradasPagasMes += m.Valor;
            }
            else if (pago)
            {
                saidasPagasMes += m.Valor;
            }
        }

        decimal aReceber = 0, aPagar = 0;
        foreach (var m in todasAtivas.Where(x => !string.Equals(x.Status, "PAGO", StringComparison.OrdinalIgnoreCase)))
        {
            categorias.TryGetValue(m.CategoriaId, out var cat);
            if (string.Equals(cat?.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase))
                aReceber += m.Valor;
            else
                aPagar += m.Valor;
        }

        var saldoMes = entradasPagasMes - saidasPagasMes;
        SaldoMesTexto = Brl(saldoMes);
        CorSaldoMes = saldoMes < 0 ? Color.FromArgb("#DC2626") : Color.FromArgb("#0F172A");
        AReceberMesTexto = Brl(aReceber);
        APagarMesTexto = Brl(aPagar);

        var meta = (decimal)Preferences.Default.Get(ChaveMetaMensal, 65000.0);
        var restante = Math.Max(0m, meta - faturadoMes);
        var pct = meta > 0 ? (double)(faturadoMes / meta) : 0d;

        MetaTexto = Brl(meta);
        FaturadoTexto = Brl(faturadoMes);
        RestanteTexto = Brl(restante);
        PercentualTexto = $"{Math.Round(pct * 100, MidpointRounding.AwayFromZero):0}%";
        ProgressoMeta = Math.Clamp(pct, 0d, 1d);
    }

    private void CalcularTopRotas(
        List<Viagem> viagens,
        List<Movimentacao> movimentacoes,
        Dictionary<int, Categoria> categorias,
        Dictionary<string, Rota> mapaRotas)
    {
        var saldoPorRota = new Dictionary<string, decimal>();

        foreach (var vg in viagens)
        {
            if (string.IsNullOrWhiteSpace(vg.RotaId)) continue;

            var movsVg = movimentacoes.Where(m => m.ViagemId == vg.Id);
            decimal rec = 0, desp = 0;

            foreach (var m in movsVg)
            {
                categorias.TryGetValue(m.CategoriaId, out var cat);
                if (string.Equals(cat?.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase))
                    rec += m.Valor;
                else
                    desp += m.Valor;
            }

            if (rec == 0 && desp == 0) continue;

            saldoPorRota.TryGetValue(vg.RotaId, out var acumulado);
            saldoPorRota[vg.RotaId] = acumulado + (rec - desp);
        }

        TopRotas.Clear();
        var top3 = saldoPorRota.OrderByDescending(x => x.Value).Take(3).ToList();

        for (int i = 0; i < top3.Count; i++)
        {
            var par = top3[i];
            var nomeRota = mapaRotas.TryGetValue(par.Key, out var r)
                ? $"{r.CidadeOrigem} → {r.CidadeDestino}"
                : "Rota";

            var (bgPos, txtPos) = i switch
            {
                0 => (Color.FromArgb("#FEF3C7"), Color.FromArgb("#92400E")),
                1 => (Color.FromArgb("#F1F5F9"), Color.FromArgb("#475569")),
                _ => (Color.FromArgb("#FFEDD5"), Color.FromArgb("#C2410C"))
            };

            TopRotas.Add(new RotaLucrativa
            {
                Posicao = i + 1,
                Rota = nomeRota,
                ValorLiquido = par.Value,
                ValorTexto = Brl(par.Value),
                CorValor = par.Value >= 0 ? Color.FromArgb("#10B981") : Color.FromArgb("#EF4444"),
                CorFundoPosicao = bgPos,
                CorTextoPosicao = txtPos
            });
        }

        TemTopRotas = TopRotas.Count > 0;
    }

    private void MontarUltimasAtividades(
        List<Viagem> viagens,
        List<Movimentacao> movimentacoes,
        Dictionary<int, Categoria> categorias,
        Dictionary<string, Rota> mapaRotas,
        Dictionary<string, Veiculo> mapaVeiculos)
    {
        UltimasAtividades.Clear();

        var recentes = viagens
            .OrderByDescending(v => v.DataInicio ?? v.CriadoEm)
            .Take(4)
            .ToList();

        foreach (var vg in recentes)
        {
            var cod = vg.NumeroViagem.HasValue && vg.NumeroViagem.Value > 0
                ? $"VG-{vg.NumeroViagem.Value}"
                : "Viagem";

            var trajeto = !string.IsNullOrWhiteSpace(vg.RotaId) && mapaRotas.TryGetValue(vg.RotaId, out var r)
                ? $"{r.CidadeOrigem} → {r.CidadeDestino}"
                : "Rota não informada";

            var emAndamento = EhViagemEmAndamento(vg.Status);
            string rodapeEsq;
            string rodapeDir;
            Color corDir;

            if (MostrarFinanceiro)
            {
                decimal rec = 0, desp = 0;
                foreach (var m in movimentacoes.Where(x => x.ViagemId == vg.Id))
                {
                    categorias.TryGetValue(m.CategoriaId, out var cat);
                    if (string.Equals(cat?.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase))
                        rec += m.Valor;
                    else
                        desp += m.Valor;
                }

                var km = ObterKmPercorrido(vg);
                var liquido = rec - desp;
                rodapeEsq = km > 0 ? $"{Brl(desp / km)}/km" : $"Despesas: {Brl(desp)}";
                rodapeDir = $"Líquido: {Brl(liquido)}";
                corDir = liquido > 0
                    ? Color.FromArgb("#10B981")
                    : liquido < 0 ? Color.FromArgb("#EF4444") : Color.FromArgb("#64748B");
            }
            else
            {
                // Motorista / Operacional: sem valores financeiros
                var placa = !string.IsNullOrWhiteSpace(vg.VeiculoId) && mapaVeiculos.TryGetValue(vg.VeiculoId, out var v)
                    ? $"{v.Placa.ToUpperInvariant()} • {v.Modelo}"
                    : "Veículo";

                var dataVig = vg.DataInicio ?? vg.CriadoEm;
                rodapeEsq = placa;
                rodapeDir = dataVig.HasValue ? dataVig.Value.ToString("dd/MM/yyyy", Pt) : "-";
                corDir = Color.FromArgb("#64748B");
            }

            UltimasAtividades.Add(new AtividadeViagem
            {
                ViagemId = vg.Id,
                Codigo = cod,
                Rota = trajeto,
                Status = emAndamento ? "EM ANDAMENTO" : "CONCLUÍDA",
                CorFundoStatus = emAndamento ? Color.FromArgb("#FEF3C7") : Color.FromArgb("#DCFCE7"),
                CorTextoStatus = emAndamento ? Color.FromArgb("#92400E") : Color.FromArgb("#166534"),
                RodapeEsquerda = rodapeEsq,
                RodapeDireita = rodapeDir,
                CorRodapeDireita = corDir
            });
        }

        TemAtividades = UltimasAtividades.Count > 0;
    }

    private void MontarIndiceBusca(
        List<Viagem> viagens,
        List<Veiculo> veiculos,
        List<Rota> rotas,
        List<Movimentacao> movimentacoes,
        Dictionary<string, Rota> mapaRotas,
        Dictionary<string, Veiculo> mapaVeiculos)
    {
        var indice = new List<ResultadoBusca>();

        if (AcessoViagens)
        {
            foreach (var vg in viagens.OrderByDescending(x => x.DataInicio ?? x.CriadoEm).Take(40))
            {
                var cod = vg.NumeroViagem.HasValue && vg.NumeroViagem.Value > 0 ? $"VG-{vg.NumeroViagem.Value}" : "Viagem";
                var trajeto = !string.IsNullOrWhiteSpace(vg.RotaId) && mapaRotas.TryGetValue(vg.RotaId, out var r)
                    ? $"{r.CidadeOrigem} → {r.CidadeDestino}"
                    : "Rota";
                var placa = !string.IsNullOrWhiteSpace(vg.VeiculoId) && mapaVeiculos.TryGetValue(vg.VeiculoId, out var v)
                    ? $" • {v.Placa.ToUpperInvariant()}"
                    : "";

                indice.Add(new ResultadoBusca
                {
                    ItemId = vg.Id,
                    Titulo = cod,
                    Detalhe = $"{trajeto}{placa}",
                    Tipo = "VIAGEM",
                    Modulo = ModuloApp.Viagens
                });
            }
        }

        if (AcessoFrota)
        {
            foreach (var v in veiculos)
            {
                indice.Add(new ResultadoBusca
                {
                    ItemId = v.Id,
                    Titulo = $"{v.Marca} {v.Modelo}".Trim(),
                    Detalhe = $"Placa {v.Placa.ToUpperInvariant()} • {(v.KmAcumulado ?? 0).ToString("N0", Pt)} KM",
                    Tipo = "VEÍCULO",
                    Modulo = ModuloApp.Frota
                });
            }

            foreach (var r in rotas)
            {
                indice.Add(new ResultadoBusca
                {
                    ItemId = r.Id,
                    Titulo = $"{r.CidadeOrigem} → {r.CidadeDestino}",
                    Detalhe = "Rota cadastrada",
                    Tipo = "ROTA",
                    Modulo = ModuloApp.Frota
                });
            }
        }

        if (AcessoFinanceiro)
        {
            foreach (var m in movimentacoes.OrderByDescending(x => x.DataVencimento).Take(50))
            {
                indice.Add(new ResultadoBusca
                {
                    ItemId = m.Id,
                    Titulo = string.IsNullOrWhiteSpace(m.Descricao) ? "Lançamento" : m.Descricao,
                    Detalhe = $"{Brl(m.Valor)} • {m.DataVencimento:dd/MM/yyyy} • {m.Status}",
                    Tipo = "FINANCEIRO",
                    Modulo = ModuloApp.Financeiro
                });
            }
        }

        _indiceBusca = indice;
    }

    // ==============================================================
    // PESQUISA RÁPIDA
    // ==============================================================
    partial void OnTextoBuscaChanged(string value) => Buscar(value);

    private void Buscar(string? texto)
    {
        Resultados.Clear();

        var termo = (texto ?? string.Empty).Trim();
        if (termo.Length < 2)
        {
            MostrarResultados = false;
            SemResultados = false;
            return;
        }

        var termoNormalizado = Normalizar(termo);

        var encontrados = _indiceBusca
            .Where(item => SessaoPerfil.TemAcesso(item.Modulo))
            .Where(item => Normalizar($"{item.Titulo} {item.Detalhe} {item.Tipo}").Contains(termoNormalizado))
            .Take(6);

        foreach (var item in encontrados)
            Resultados.Add(item);

        SemResultados = Resultados.Count == 0;
        MostrarResultados = true;
    }

    private static string Normalizar(string texto)
    {
        var decomposto = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();

        foreach (var c in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }

        return sb.ToString().ToLowerInvariant();
    }

    // ==============================================================
    // COMANDOS
    // ==============================================================

    [RelayCommand]
    private async Task AbrirMinhaContaAsync()
        => await Shell.Current.GoToAsync(nameof(MinhaContaPage));

    [RelayCommand]
    private async Task SincronizarAsync()
    {
        if (Sincronizando) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Modo Offline", "Sem conexão com a internet. Os dados serão enviados assim que a rede voltar.");
            return;
        }

        Sincronizando = true;
        try
        {
            await _syncService.SincronizarTudoAsync();
            await CarregarDashboardAsync();
            await ExibirAlerta("Sincronizado", "Todos os dados foram atualizados com a nuvem.");
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro na Sincronização", ex.Message);
        }
        finally
        {
            Sincronizando = false;
        }
    }

    [RelayCommand]
    private async Task AbrirAcaoRapidaAsync(string? acao)
    {
        switch (acao)
        {
            case "NovaViagem" when AcessoViagens && (AcessoFrota || AcessoFinanceiro):
                await Shell.Current.GoToAsync(nameof(NovaViagemPage));
                break;
            case "GastoEstrada" when AcessoViagens:
                await Shell.Current.GoToAsync(nameof(GastoEstradaPage));
                break;
            case "Revisao" when AcessoFrota:
                await Shell.Current.GoToAsync(nameof(ManutencaoPlanoKmPage));
                break;
            case "NovoLancamento" when AcessoFinanceiro:
                await Shell.Current.GoToAsync(nameof(NovaDespesaPag));
                break;
            case "NovaDivida" when AcessoFinanceiro:
                await Shell.Current.GoToAsync(nameof(NovaDividaPage));
                break;
        }
    }

    [RelayCommand]
    private async Task AbrirModuloAsync(string? nome)
    {
        if (Enum.TryParse<ModuloApp>(nome, out var modulo))
            await IrParaModuloAsync(modulo);
    }

    [RelayCommand]
    private async Task AbrirAlertaAsync(AlertaDashboardItem? alerta)
    {
        if (alerta == null) return;
        await IrParaModuloAsync(alerta.ModuloDestino);
    }

    [RelayCommand]
    private async Task AbrirAtividadeAsync(AtividadeViagem? atividade)
    {
        if (atividade == null) return;
        await IrParaModuloAsync(ModuloApp.Viagens);
    }

    [RelayCommand]
    private async Task AbrirResultadoAsync(ResultadoBusca? resultado)
    {
        if (resultado == null) return;

        TextoBusca = string.Empty;

        if (resultado.Tipo == "FINANCEIRO" && AcessoFinanceiro && !string.IsNullOrWhiteSpace(resultado.ItemId))
        {
            await Shell.Current.GoToAsync($"{nameof(NovaDespesaPag)}?MovimentacaoId={resultado.ItemId}&Modo=inspecionar");
            return;
        }

        await IrParaModuloAsync(resultado.Modulo);
    }

    [RelayCommand]
    private async Task EditarMetaAsync()
    {
        if (!MostrarFinanceiro) return;

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        var atual = (decimal)Preferences.Default.Get(ChaveMetaMensal, 65000.0);
        var entrada = await pagina.DisplayPromptAsync(
            "Meta Mensal de Fretes",
            "Informe o valor da meta para o mês (R$):",
            accept: "Salvar",
            cancel: "Cancelar",
            keyboard: Keyboard.Numeric,
            initialValue: atual.ToString("0.00", Pt));

        if (string.IsNullOrWhiteSpace(entrada)) return;

        var limpo = entrada.Trim().Replace("R$", "").Replace(".", "").Replace(",", ".").Trim();
        if (!double.TryParse(limpo, NumberStyles.Any, CultureInfo.InvariantCulture, out var novaMeta) || novaMeta <= 0)
        {
            await ExibirAlerta("Valor inválido", "Informe um valor maior que zero.");
            return;
        }

        Preferences.Default.Set(ChaveMetaMensal, novaMeta);
        await CarregarDashboardAsync();
    }

    [RelayCommand]
    private async Task ExportarCsvAsync()
    {
        if (!MostrarFinanceiro || TopRotas.Count == 0)
        {
            await ExibirAlerta("Sem dados", "Não há rotas com movimentações financeiras para exportar.");
            return;
        }

        try
        {
            var csv = new StringBuilder();
            csv.AppendLine("Posição;Rota;Líquido (R$)");

            foreach (var rota in TopRotas)
                csv.AppendLine($"{rota.Posicao};{Csv(rota.Rota)};{rota.ValorLiquido.ToString("N2", Pt)}");

            var nomeArquivo = $"top3_rotas_lucrativas_{DateTime.Now:yyyyMMdd_HHmm}.csv";
            var caminho = Path.Combine(FileSystem.CacheDirectory, nomeArquivo);

            await File.WriteAllTextAsync(caminho, csv.ToString(), new UTF8Encoding(true));

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Exportar CSV - Top 3 Rotas Mais Lucrativas",
                File = new ShareFile(caminho)
            });
        }
        catch (Exception erro)
        {
            await ExibirAlerta("Erro ao exportar", erro.Message);
        }
    }

    // ==============================================================
    // APOIO
    // ==============================================================

    private static bool EhViagemEmAndamento(string? status)
    {
        var s = (status ?? string.Empty).Trim().ToUpperInvariant();
        return s.Contains("ANDAMENTO") || s == "ABERTA" || s == "EM_ROTA";
    }

    // Caso o seu Models/Viagem.cs use outro nome para hodômetro (ex.: KmSaida/KmChegada), ajuste aqui
    private static decimal ObterKmPercorrido(Viagem vg)
    {
        if (vg.DistanciaRealKm.HasValue && vg.DistanciaRealKm.Value > 0)
            return vg.DistanciaRealKm.Value;

        var fim = vg.HodometroFinal ?? 0m;
        return fim > vg.HodometroInicial ? fim - vg.HodometroInicial : 0m;
    }

    private static async Task IrParaModuloAsync(ModuloApp modulo)
    {
        if (!SessaoPerfil.TemAcesso(modulo))
        {
            await ExibirAlerta("Acesso restrito", "Seu perfil não tem permissão para acessar este módulo.");
            return;
        }

        await Shell.Current.GoToAsync($"//{SessaoPerfil.RotaDe(modulo)}");
    }

    private static async Task ExibirAlerta(string titulo, string mensagem)
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina != null)
            await pagina.DisplayAlertAsync(titulo, mensagem, "OK");
    }

    private static string Csv(string texto) => $"\"{texto.Replace("\"", "\"\"")}\"";
    private static string Brl(decimal valor) => valor.ToString("C2", Pt);

    private HashSet<string> ObterIdsMotoristaLogado(List<Usuario> usuarios, List<Motorista> motoristas)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var authId = _supabaseClient.Auth.CurrentUser?.Id;
        var authEmail = _supabaseClient.Auth.CurrentUser?.Email;

        if (!string.IsNullOrWhiteSpace(authId))
            ids.Add(authId);

        var usuario = (!string.IsNullOrWhiteSpace(authId)
                ? usuarios.FirstOrDefault(u => string.Equals(u.Id, authId, StringComparison.OrdinalIgnoreCase))
                : null)
            ?? (!string.IsNullOrWhiteSpace(authEmail)
                ? usuarios.FirstOrDefault(u => string.Equals(u.Email, authEmail, StringComparison.OrdinalIgnoreCase))
                : null)
            ?? (!string.IsNullOrWhiteSpace(SessaoPerfil.NomeUsuario)
                ? usuarios.FirstOrDefault(u => string.Equals(u.Nome, SessaoPerfil.NomeUsuario, StringComparison.OrdinalIgnoreCase))
                : null);

        if (usuario != null)
        {
            ids.Add(usuario.Id);
            foreach (var m in motoristas.Where(m => string.Equals(m.UsuarioId, usuario.Id, StringComparison.OrdinalIgnoreCase)))
                ids.Add(m.Id);
        }

        return ids;
    }
}