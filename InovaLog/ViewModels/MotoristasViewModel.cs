using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;
using InovaLog.Views;
using Microsoft.Maui.Graphics;

namespace InovaLog.ViewModels;

public class ViagemItem
{
    public string Id { get; init; } = string.Empty;
    public string CodigoTipo { get; init; } = string.Empty;
    public string SubtituloTipo { get; init; } = string.Empty;
    public string StatusTexto { get; init; } = string.Empty;
    public Color CorFundoStatus { get; init; } = Color.FromArgb("#FEF3C7");
    public Color CorTextoStatus { get; init; } = Color.FromArgb("#B45309");

    public string RotaNome { get; init; } = string.Empty;
    public string RotaTrajeto { get; init; } = string.Empty;
    public string DistanciaEstimadaTexto { get; init; } = string.Empty;

    public string VeiculoTexto { get; init; } = string.Empty;
    public string MotoristaTexto { get; init; } = string.Empty;

    public string HodometroInicialTexto { get; init; } = string.Empty;
    public string HodometroFinalTexto { get; init; } = string.Empty;
    public string RodadosTexto { get; init; } = string.Empty;
    public string TotalDespesasTexto { get; init; } = "R$ 0,00";
    public string ValorFreteTexto { get; init; } = "R$ 0,00";
    public string SaldoLiquidoTexto { get; init; } = "R$ 0,00";
    public Color CorSaldoLiquido { get; init; } = Color.FromArgb("#10B981");
    public bool MostrarFinanceiro { get; init; }
    public bool MostrarFrete { get; init; }
    public string DataTexto { get; init; } = string.Empty;

    public bool EhEmAndamento { get; init; }
    public bool TemRotaNome => !string.IsNullOrWhiteSpace(RotaNome);
    public bool TemHodometroFinal => !string.IsNullOrWhiteSpace(HodometroFinalTexto);

    public Viagem ModelOriginal { get; init; } = null!;
    public Veiculo? VeiculoOriginal { get; init; }
}

public class DespesaViagemItem
{
    public string Id { get; init; } = string.Empty;
    public string Descricao { get; init; } = string.Empty;
    public string Subtitulo { get; init; } = string.Empty;
    public string ValorTexto { get; init; } = string.Empty;
    public string StatusTexto { get; init; } = string.Empty;
    public Movimentacao ModelOriginal { get; init; } = null!;
    public Color CorFundoStatus { get; init; } = Color.FromArgb("#DCFCE7");
    public Color CorTextoStatus { get; init; } = Color.FromArgb("#15803D");
    public Color CorValor { get; init; } = Color.FromArgb("#EF4444");
}

public class GrupoDespesaViagemItem
{
    public string ViagemId { get; init; } = string.Empty;
    public string CodigoViagem { get; init; } = string.Empty;
    public string Trajeto { get; init; } = string.Empty;
    public string VeiculoTexto { get; init; } = string.Empty;
    public string QuantidadeTexto { get; init; } = string.Empty;
    public string TotalTexto { get; init; } = string.Empty;
    public Color CorTotal { get; init; } = Color.FromArgb("#EF4444");
    public string ResumoStatusTexto { get; init; } = string.Empty;
}

public partial class MotoristasViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");
    private const int TamanhoPagina = 15;

    private readonly DatabaseService _db;
    private readonly Supabase.Client _supabaseClient;
    private readonly SyncService _syncService;

    private List<ViagemItem> _todasAndamento = new();
    private List<ViagemItem> _todasConcluidas = new();
    private List<DespesaViagemItem> _todasDespesas = new();

    private int _exibidasConcluidas = TamanhoPagina;
    private int _exibidasDespesas = TamanhoPagina;

    public ObservableCollection<ViagemItem> ViagensEmAndamento { get; } = new();
    public ObservableCollection<ViagemItem> ViagensConcluidas { get; } = new();
    public ObservableCollection<DespesaViagemItem> DespesasViagem { get; } = new();
    public ObservableCollection<GrupoDespesaViagemItem> GruposDespesas { get; } = new();

    [ObservableProperty] private string buscaViagem = string.Empty;
    [ObservableProperty] private bool temMaisConcluidas;
    [ObservableProperty] private bool temMaisDespesas;
    [ObservableProperty] private bool carregando;

    public MotoristasViewModel(DatabaseService db, Supabase.Client supabaseClient, SyncService syncService)
    {
        _db = db;
        _supabaseClient = supabaseClient;
        _syncService = syncService;
    }

    partial void OnBuscaViagemChanged(string value) => AplicarFiltros();

    public async Task CarregarDadosAsync()
    {
        Carregando = true;
        try
        {
            if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet &&
                _supabaseClient.Auth.CurrentSession != null)
            {
                // Sobe alterações salvas offline antes de atualizar o cache local
                await _syncService.PushTabelaAsync<Veiculo>("veiculos");
                await _syncService.PushTabelaAsync<Viagem>("viagens");
                await _syncService.PushTabelaAsync<Movimentacao>("movimentacoes");

                var respViagens = await _supabaseClient.From<Viagem>().Get();
                var respVeiculos = await _supabaseClient.From<Veiculo>().Get();
                var respRotas = await _supabaseClient.From<Rota>().Get();
                var respMotoristas = await _supabaseClient.From<Motorista>().Get();
                var respUsuarios = await _supabaseClient.From<Usuario>().Get();
                var respMovs = await _supabaseClient.From<Movimentacao>().Get();
                var respCats = await _supabaseClient.From<Categoria>().Get();

                await _db.ReplaceAllSyncedAsync(respViagens.Models);
                if (respVeiculos.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respVeiculos.Models);
                if (respRotas.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respRotas.Models);
                if (respMotoristas.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respMotoristas.Models);
                if (respUsuarios.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respUsuarios.Models);
                await _db.ReplaceAllSyncedAsync(respMovs.Models);
                if (respCats.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respCats.Models);
            }

            var viagens = await _db.GetAllAsync<Viagem>();
            var veiculos = (await _db.GetAllAsync<Veiculo>()).ToDictionary(v => v.Id, v => v);
            var rotas = (await _db.GetAllAsync<Rota>()).ToDictionary(r => r.Id, r => r);
            var motoristas = (await _db.GetAllAsync<Motorista>()).ToDictionary(m => m.Id, m => m);
            var usuarios = (await _db.GetAllAsync<Usuario>()).ToDictionary(u => u.Id, u => u);
            var movimentacoes = (await _db.GetAllAsync<Movimentacao>())
                .Where(m => m.Ativo ?? true)
                .ToList();
            var categorias = (await _db.GetAllAsync<Categoria>()).ToDictionary(c => c.Id, c => c);

            var authId = _supabaseClient.Auth.CurrentUser?.Id;
            var authEmail = _supabaseClient.Auth.CurrentUser?.Email;

            Usuario? usuarioLogado = null;
            if (!string.IsNullOrWhiteSpace(authId))
                usuarioLogado = usuarios.Values.FirstOrDefault(u =>
                    string.Equals(u.Id, authId, StringComparison.OrdinalIgnoreCase));

            if (usuarioLogado == null && !string.IsNullOrWhiteSpace(authEmail))
                usuarioLogado = usuarios.Values.FirstOrDefault(u =>
                    string.Equals(u.Email, authEmail, StringComparison.OrdinalIgnoreCase));

            if (usuarioLogado == null && !string.IsNullOrWhiteSpace(SessaoPerfil.NomeUsuario))
                usuarioLogado = usuarios.Values.FirstOrDefault(u =>
                    string.Equals(u.Nome, SessaoPerfil.NomeUsuario, StringComparison.OrdinalIgnoreCase));

            bool ehMotorista =
                (!SessaoPerfil.TemAcesso(ModuloApp.Frota) && !SessaoPerfil.TemAcesso(ModuloApp.Financeiro))
                || usuarioLogado?.PerfilId == 4;

            List<Viagem> viagensFiltradasPerfil;
            if (ehMotorista)
            {
                var idsMotorista = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (!string.IsNullOrWhiteSpace(authId))
                    idsMotorista.Add(authId);

                if (usuarioLogado != null)
                {
                    idsMotorista.Add(usuarioLogado.Id);
                    foreach (var m in motoristas.Values.Where(m =>
                        string.Equals(m.UsuarioId, usuarioLogado.Id, StringComparison.OrdinalIgnoreCase)))
                    {
                        idsMotorista.Add(m.Id);
                    }
                }

                // Fail-closed: se não identificar o motorista, não exibe viagens de terceiros
                viagensFiltradasPerfil = idsMotorista.Count > 0
                    ? viagens.Where(v => !string.IsNullOrWhiteSpace(v.MotoristaId) &&
                                         idsMotorista.Contains(v.MotoristaId)).ToList()
                    : new List<Viagem>();
            }
            else
            {
                viagensFiltradasPerfil = viagens;
            }

            bool podeVerFinanceiro = SessaoPerfil.TemAcesso(ModuloApp.Financeiro);

            bool EhEntrada(Movimentacao m) =>
                categorias.TryGetValue(m.CategoriaId, out var cat) &&
                string.Equals(cat.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase);

            var despesasPorViagem = movimentacoes
                .Where(m => !string.IsNullOrWhiteSpace(m.ViagemId) && !EhEntrada(m))
                .GroupBy(m => m.ViagemId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Valor));

            var receitasPorViagem = movimentacoes
                .Where(m => !string.IsNullOrWhiteSpace(m.ViagemId) && EhEntrada(m))
                .GroupBy(m => m.ViagemId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Valor));

            _todasAndamento = new List<ViagemItem>();
            _todasConcluidas = new List<ViagemItem>();

            foreach (var v in viagensFiltradasPerfil.OrderByDescending(x => x.DataInicio ?? x.CriadoEm))
            {
                veiculos.TryGetValue(v.VeiculoId ?? string.Empty, out var veic);
                rotas.TryGetValue(v.RotaId ?? string.Empty, out var rota);

                var nomeMotorista = "Motorista não informado";
                if (!string.IsNullOrWhiteSpace(v.MotoristaId))
                {
                    if (usuarios.TryGetValue(v.MotoristaId, out var uDireto))
                    {
                        nomeMotorista = uDireto.Nome ?? nomeMotorista;
                    }
                    else if (motoristas.TryGetValue(v.MotoristaId, out var mot) &&
                             usuarios.TryGetValue(mot.UsuarioId, out var uViaMot))
                    {
                        nomeMotorista = uViaMot.Nome ?? nomeMotorista;
                    }
                }

                var ehRetorno = (v.TipoViagem ?? "").Contains("RETORNO", StringComparison.OrdinalIgnoreCase);
                var ehAndamento = string.Equals(v.Status, "EM_ANDAMENTO", StringComparison.OrdinalIgnoreCase);
                var codigoCurto = v.NumeroViagem.HasValue && v.NumeroViagem.Value > 0
                    ? $"VG-{v.NumeroViagem.Value}"
                    : "VG";

                despesasPorViagem.TryGetValue(v.Id, out var totalDespesas);
                receitasPorViagem.TryGetValue(v.Id, out var totalFrete);
                var saldoLiquido = totalFrete - totalDespesas;

                var desvioTexto = v.DesvioKm.HasValue && v.DesvioKm.Value != 0
                    ? $" ({(v.DesvioKm.Value > 0 ? "+" : "")}{v.DesvioKm.Value.ToString("N0", Pt)} KM desvio)"
                    : string.Empty;

                var item = new ViagemItem
                {
                    Id = v.Id,
                    CodigoTipo = $"{codigoCurto} — {(ehRetorno ? "RETORNO VAZIO" : "IDA COM CARGA")}",
                    SubtituloTipo = v.DataInicio.HasValue ? $"Iniciada em {v.DataInicio.Value.ToLocalTime():dd/MM/yyyy HH:mm}" : "Sem data de início",
                    StatusTexto = ehAndamento ? "Em andamento" : "Concluída",
                    CorFundoStatus = ehAndamento ? Color.FromArgb("#FEF3C7") : Color.FromArgb("#D1FAE5"),
                    CorTextoStatus = ehAndamento ? Color.FromArgb("#B45309") : Color.FromArgb("#047857"),
                    RotaNome = rota?.Nome?.Trim() ?? string.Empty,
                    RotaTrajeto = rota != null ? $"{rota.CidadeOrigem} → {rota.CidadeDestino}" : "Rota não encontrada",
                    DistanciaEstimadaTexto = $"{v.DistanciaEstimadaKm.ToString("N0", Pt)} KM estimados",
                    VeiculoTexto = veic != null ? $"{veic.Placa.ToUpperInvariant()} • {veic.Marca} {veic.Modelo}" : "Veículo não encontrado",
                    MotoristaTexto = nomeMotorista,
                    HodometroInicialTexto = $"Inicial: {v.HodometroInicial.ToString("N0", Pt)} KM",
                    HodometroFinalTexto = v.HodometroFinal.HasValue ? $"Final: {v.HodometroFinal.Value.ToString("N0", Pt)} KM" : string.Empty,
                    RodadosTexto = v.DistanciaRealKm.HasValue
                        ? $"Rodados: {v.DistanciaRealKm.Value.ToString("N0", Pt)} KM{desvioTexto}"
                        : string.Empty,
                    TotalDespesasTexto = totalDespesas.ToString("C2", Pt),
                    ValorFreteTexto = totalFrete.ToString("C2", Pt),
                    SaldoLiquidoTexto = saldoLiquido.ToString("C2", Pt),
                    CorSaldoLiquido = saldoLiquido >= 0 ? Color.FromArgb("#10B981") : Color.FromArgb("#EF4444"),
                    MostrarFinanceiro = podeVerFinanceiro,
                    MostrarFrete = podeVerFinanceiro && totalFrete > 0,
                    DataTexto = v.DataFim.HasValue ? $"Finalizada em {v.DataFim.Value.ToLocalTime():dd/MM/yyyy}" : string.Empty,
                    EhEmAndamento = ehAndamento,
                    ModelOriginal = v,
                    VeiculoOriginal = veic
                };

                if (ehAndamento)
                    _todasAndamento.Add(item);
                else
                    _todasConcluidas.Add(item);
            }

            // Movimentações vinculadas às viagens visíveis
            var idsViagensVisiveis = viagensFiltradasPerfil.Select(v => v.Id).ToHashSet();
            var mapaViagens = viagensFiltradasPerfil.ToDictionary(v => v.Id, v => v);

            // Motorista vê apenas despesas; Gestor/Financeiro vê entradas + saídas com saldo líquido
            var movsParaAba = movimentacoes.Where(x =>
                !string.IsNullOrWhiteSpace(x.ViagemId) &&
                idsViagensVisiveis.Contains(x.ViagemId) &&
                (podeVerFinanceiro || !EhEntrada(x)));

            GruposDespesas.Clear();
            var grupos = movsParaAba.GroupBy(x => x.ViagemId);

            foreach (var g in grupos.OrderByDescending(gr => gr.Max(m => m.DataVencimento)))
            {
                mapaViagens.TryGetValue(g.Key, out var vig);
                var cod = vig?.NumeroViagem.HasValue == true && vig.NumeroViagem.Value > 0 ? $"VG-{vig.NumeroViagem.Value}" : "VG";
                var placa = vig != null && veiculos.TryGetValue(vig.VeiculoId ?? "", out var vc) ? vc.Placa.ToUpperInvariant() : "Veículo";
                var trajeto = vig != null && rotas.TryGetValue(vig.RotaId ?? "", out var rt) ? $"{rt.CidadeOrigem} → {rt.CidadeDestino}" : "Rota";

                var qtd = g.Count();

                if (podeVerFinanceiro)
                {
                    var receitas = g.Where(EhEntrada).Sum(x => x.Valor);
                    var despesas = g.Where(x => !EhEntrada(x)).Sum(x => x.Valor);
                    var saldo = receitas - despesas;

                    GruposDespesas.Add(new GrupoDespesaViagemItem
                    {
                        ViagemId = g.Key,
                        CodigoViagem = cod,
                        Trajeto = trajeto,
                        VeiculoTexto = placa,
                        QuantidadeTexto = qtd == 1 ? "1 movimentação" : $"{qtd} movimentações",
                        TotalTexto = saldo >= 0 ? $"+ {saldo.ToString("C2", Pt)}" : saldo.ToString("C2", Pt),
                        CorTotal = saldo >= 0 ? Color.FromArgb("#10B981") : Color.FromArgb("#EF4444"),
                        ResumoStatusTexto = $"Receitas: + {receitas.ToString("C2", Pt)} • Despesas: - {despesas.ToString("C2", Pt)}"
                    });
                }
                else
                {
                    var totalDesp = g.Sum(x => x.Valor);
                    var pagas = g.Where(x => string.Equals(x.Status, "PAGO", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Valor);
                    var pendentes = totalDesp - pagas;

                    GruposDespesas.Add(new GrupoDespesaViagemItem
                    {
                        ViagemId = g.Key,
                        CodigoViagem = cod,
                        Trajeto = trajeto,
                        VeiculoTexto = placa,
                        QuantidadeTexto = qtd == 1 ? "1 despesa lançada" : $"{qtd} despesas lançadas",
                        TotalTexto = totalDesp.ToString("C2", Pt),
                        CorTotal = Color.FromArgb("#EF4444"),
                        ResumoStatusTexto = $"Pago: {pagas.ToString("C2", Pt)} • Pendente: {pendentes.ToString("C2", Pt)}"
                    });
                }
            }

            _exibidasConcluidas = TamanhoPagina;
            _exibidasDespesas = TamanhoPagina;
            AplicarFiltros();
            AtualizarDespesasPaginadas();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível carregar as viagens: {ex.Message}");
        }
        finally
        {
            Carregando = false;
        }
    }

    private void AplicarFiltros()
    {
        var termo = (BuscaViagem ?? string.Empty).Trim();

        bool Corresponde(ViagemItem v) =>
            string.IsNullOrEmpty(termo) ||
            v.RotaNome.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
            v.RotaTrajeto.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
            v.VeiculoTexto.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
            v.MotoristaTexto.Contains(termo, StringComparison.OrdinalIgnoreCase) ||
            v.CodigoTipo.Contains(termo, StringComparison.OrdinalIgnoreCase);

        ViagensEmAndamento.Clear();
        foreach (var item in _todasAndamento.Where(Corresponde))
            ViagensEmAndamento.Add(item);

        var concluidasFiltradas = _todasConcluidas.Where(Corresponde).ToList();
        ViagensConcluidas.Clear();
        foreach (var item in concluidasFiltradas.Take(_exibidasConcluidas))
            ViagensConcluidas.Add(item);

        TemMaisConcluidas = concluidasFiltradas.Count > ViagensConcluidas.Count;
    }

    private void AtualizarDespesasPaginadas()
    {
        DespesasViagem.Clear();
        foreach (var item in _todasDespesas.Take(_exibidasDespesas))
            DespesasViagem.Add(item);

        TemMaisDespesas = _todasDespesas.Count > DespesasViagem.Count;
    }

    [RelayCommand]
    private void CarregarMaisConcluidas()
    {
        _exibidasConcluidas += TamanhoPagina;
        AplicarFiltros();
    }

    [RelayCommand]
    private void CarregarMaisDespesas()
    {
        _exibidasDespesas += TamanhoPagina;
        AtualizarDespesasPaginadas();
    }

    // ==============================================================
    // AÇÕES DA VIAGEM
    // ==============================================================

    [RelayCommand]
    private async Task FinalizarViagemAsync(ViagemItem? item)
    {
        if (item == null) return;

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        var sugestaoFinal = (item.ModelOriginal.HodometroInicial + item.ModelOriginal.DistanciaEstimadaKm).ToString("0", Pt);
        var entrada = await pagina.DisplayPromptAsync(
            "Finalizar Viagem",
            $"Informe o Hodômetro Final (KM) do painel.\nHodômetro inicial: {item.ModelOriginal.HodometroInicial.ToString("N0", Pt)} KM",
            accept: "Finalizar",
            cancel: "Cancelar",
            placeholder: sugestaoFinal,
            keyboard: Keyboard.Numeric,
            initialValue: sugestaoFinal);

        if (string.IsNullOrWhiteSpace(entrada)) return;

        var limpo = entrada.Trim().Replace(".", "").Replace(",", ".");
        if (!decimal.TryParse(limpo, NumberStyles.Any, CultureInfo.InvariantCulture, out var kmFinal) ||
            kmFinal < item.ModelOriginal.HodometroInicial)
        {
            await ExibirAlerta("Hodômetro inválido", "O hodômetro final deve ser maior ou igual ao hodômetro inicial.");
            return;
        }

        try
        {
            bool online = Connectivity.Current.NetworkAccess == NetworkAccess.Internet &&
                          _supabaseClient.Auth.CurrentSession != null;

            var distanciaReal = kmFinal - item.ModelOriginal.HodometroInicial;
            var desvio = distanciaReal - item.ModelOriginal.DistanciaEstimadaKm;

            item.ModelOriginal.HodometroFinal = kmFinal;
            item.ModelOriginal.DistanciaRealKm = distanciaReal;
            item.ModelOriginal.DesvioKm = desvio;
            item.ModelOriginal.DataFim = DateTime.UtcNow;
            item.ModelOriginal.Status = "CONCLUIDA";

            if (item.VeiculoOriginal != null)
            {
                if (kmFinal > (item.VeiculoOriginal.KmAcumulado ?? 0m))
                    item.VeiculoOriginal.KmAcumulado = kmFinal;

                item.VeiculoOriginal.Status = "Disponível";
            }

            if (online)
            {
                item.ModelOriginal.Sincronizado = true;
                item.ModelOriginal.PrecisaAtualizar = false;
                await _supabaseClient.From<Viagem>().Update(item.ModelOriginal);
                await _db.SaveAsync(item.ModelOriginal);

                if (item.VeiculoOriginal != null)
                {
                    item.VeiculoOriginal.Sincronizado = true;
                    item.VeiculoOriginal.PrecisaAtualizar = false;
                    await _supabaseClient.From<Veiculo>().Update(item.VeiculoOriginal);
                    await _db.SaveAsync(item.VeiculoOriginal);
                }

                // Verifica se existe frete pendente vinculado a esta viagem (somente para quem tem acesso financeiro)
                if (SessaoPerfil.TemAcesso(ModuloApp.Financeiro))
                {
                    var categorias = (await _db.GetAllAsync<Categoria>()).ToDictionary(c => c.Id, c => c);
                    var fretePendente = (await _db.GetAllAsync<Movimentacao>())
                        .FirstOrDefault(m =>
                            (m.Ativo ?? true) &&
                            m.ViagemId == item.Id &&
                            !string.Equals(m.Status, "PAGO", StringComparison.OrdinalIgnoreCase) &&
                            categorias.TryGetValue(m.CategoriaId, out var cat) &&
                            string.Equals(cat.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase));

                    if (fretePendente != null)
                    {
                        bool receberAgora = await pagina.DisplayAlertAsync(
                            "Frete Pendente",
                            $"Esta viagem possui um frete a receber de {fretePendente.Valor.ToString("C2", Pt)}. Deseja marcá-lo como RECEBIDO agora?",
                            "Sim, marcar recebido",
                            "Manter pendente");

                        if (receberAgora)
                        {
                            fretePendente.Status = "PAGO";
                            fretePendente.DataPagamento = DateTime.Today;
                            await _supabaseClient.From<Movimentacao>().Update(fretePendente);
                            await _db.SaveAsync(fretePendente);
                        }
                    }
                }

                await ExibirAlerta("Viagem concluída", $"Distância percorrida: {distanciaReal.ToString("N0", Pt)} KM.");
            }
            else
            {
                item.ModelOriginal.PrecisaAtualizar = true;
                await _db.SaveAsync(item.ModelOriginal);

                if (item.VeiculoOriginal != null)
                {
                    item.VeiculoOriginal.PrecisaAtualizar = true;
                    await _db.SaveAsync(item.VeiculoOriginal);
                }

                await ExibirAlerta(
                    "Finalizada Offline",
                    $"Distância percorrida: {distanciaReal.ToString("N0", Pt)} KM.\nOs dados foram salvos no aparelho e serão sincronizados automaticamente quando a internet voltar.");
            }

            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível finalizar a viagem: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task LancarGastoAsync(ViagemItem? item)
    {
        if (item == null)
            await Shell.Current.GoToAsync(nameof(GastoEstradaPage));
        else
            await Shell.Current.GoToAsync($"{nameof(GastoEstradaPage)}?ViagemId={item.Id}");
    }

    [RelayCommand]
    private async Task InspecionarViagemAsync(ViagemItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(NovaViagemPage)}?ViagemId={item.Id}&Modo=inspecionar");
    }

    [RelayCommand]
    private async Task EditarViagemAsync(ViagemItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(NovaViagemPage)}?ViagemId={item.Id}&Modo=editar");
    }

    [RelayCommand]
    private async Task ExcluirViagemAsync(ViagemItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir viagens.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Confirmar Exclusão",
            $"Deseja excluir a viagem {item.CodigoTipo}?",
            "Excluir",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            await _supabaseClient.From<Viagem>().Delete(item.ModelOriginal);
            await _db.DeleteAsync(item.ModelOriginal);

            if (item.EhEmAndamento && item.VeiculoOriginal != null)
            {
                item.VeiculoOriginal.Status = "Disponível";
                await _supabaseClient.From<Veiculo>().Update(item.VeiculoOriginal);
                await _db.SaveAsync(item.VeiculoOriginal);
            }

            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Não foi possível excluir", $"Se esta viagem já possui despesas vinculadas, remova-as antes de excluir. Detalhe: {ex.Message}");
        }
    }

    // ==============================================================
    // AÇÕES DE DESPESAS
    // ==============================================================

    [RelayCommand]
    private async Task InspecionarDespesaAsync(DespesaViagemItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(GastoEstradaPage)}?DespesaId={item.Id}&Modo=inspecionar");
    }

    [RelayCommand]
    private async Task EditarDespesaAsync(DespesaViagemItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"{nameof(GastoEstradaPage)}?DespesaId={item.Id}&Modo=editar");
    }

    [RelayCommand]
    private async Task ExcluirDespesaAsync(DespesaViagemItem? item)
    {
        if (item == null) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para excluir despesas.");
            return;
        }

        var pagina = Application.Current?.Windows[0].Page;
        if (pagina == null) return;

        bool confirmar = await pagina.DisplayAlertAsync(
            "Confirmar Exclusão",
            $"Deseja excluir a despesa \"{item.Descricao}\" ({item.ValorTexto})?",
            "Excluir",
            "Cancelar");

        if (!confirmar) return;

        try
        {
            item.ModelOriginal.Ativo = false;
            await _supabaseClient.From<Movimentacao>().Update(item.ModelOriginal);
            await _db.SaveAsync(item.ModelOriginal);

            _todasDespesas.Remove(item);
            AtualizarDespesasPaginadas();
            await CarregarDadosAsync();
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro", $"Não foi possível excluir a despesa: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task AbrirExtratoViagemAsync(GrupoDespesaViagemItem? grupo)
    {
        if (grupo == null) return;
        await Shell.Current.GoToAsync($"{nameof(ExtratoViagemPage)}?ViagemId={grupo.ViagemId}");
    }

    private static async Task ExibirAlerta(string titulo, string mensagem)
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina != null)
            await pagina.DisplayAlertAsync(titulo, mensagem, "OK");
    }
}