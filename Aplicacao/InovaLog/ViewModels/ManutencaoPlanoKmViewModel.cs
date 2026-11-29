using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;

namespace InovaLog.ViewModels;

public class VeiculoOpcao
{
    public string Id { get; init; } = string.Empty;
    public string Descricao { get; init; } = string.Empty;
    public decimal KmAtual { get; init; }
    public Veiculo Model { get; init; } = null!;
}

public class PlanoOpcao
{
    public string? Id { get; init; }
    public string Titulo { get; init; } = string.Empty;
    public string TituloPuro { get; init; } = string.Empty;
}

[QueryProperty(nameof(ItemId), "ItemId")]
[QueryProperty(nameof(TipoCadastro), "TipoCadastro")] // "servico" ou "plano"
[QueryProperty(nameof(Modo), "Modo")] // "criar", "editar", "inspecionar"
[QueryProperty(nameof(VeiculoIdParam), "VeiculoId")]
[QueryProperty(nameof(PlanoIdParam), "PlanoId")]
public partial class ManutencaoPlanoKmViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");

    private readonly Supabase.Client _supabaseClient;
    private readonly DatabaseService _db;

    private List<PlanoManutencao> _todosPlanos = new();
    private PlanoManutencao? _planoEmEdicao;
    private HistoricoManutencao? _historicoEmEdicao;

    public ObservableCollection<VeiculoOpcao> Veiculos { get; } = new();
    public ObservableCollection<PlanoOpcao> PlanosDoVeiculo { get; } = new();
    public List<string> OpcoesTipoManutencao { get; } = new() { "Preventiva", "Corretiva" };

    [ObservableProperty] private string? itemId;
    [ObservableProperty] private string tipoCadastro = "servico";
    [ObservableProperty] private string modo = "criar";
    [ObservableProperty] private string? veiculoIdParam;
    [ObservableProperty] private string? planoIdParam;

    // 0 = Serviço Realizado (Histórico) | 1 = Plano Preventivo (Gatilho por KM)
    [ObservableProperty] private int tipoRegistroIndex = 0;

    [ObservableProperty] private VeiculoOpcao? veiculoSelecionado;
    [ObservableProperty] private PlanoOpcao? planoSelecionado;
    [ObservableProperty] private string tipoManutencaoSelecionado = "Preventiva";

    // Campos compartilhados / Serviço
    [ObservableProperty] private string tituloOuDescricao = string.Empty;
    [ObservableProperty] private string kmTexto = string.Empty;
    [ObservableProperty] private string custoTexto = string.Empty;
    [ObservableProperty] private string oficina = string.Empty;
    [ObservableProperty] private DateTime dataRealizada = DateTime.Today;

    // Campos exclusivos do Plano Preventivo
    [ObservableProperty] private string kmBaseInicialTexto = string.Empty;
    [ObservableProperty] private string alertaAntecipadoKmTexto = "1000";
    [ObservableProperty] private string intervaloDiasTexto = string.Empty;

    [ObservableProperty] private bool estaSalvando;

    public bool EhCriacao => string.Equals(Modo, "criar", StringComparison.OrdinalIgnoreCase);
    public bool EhInspecao => string.Equals(Modo, "inspecionar", StringComparison.OrdinalIgnoreCase);
    public bool PodeEditar => !EhInspecao;
    public bool PodeTrocarTipoRegistro => EhCriacao && string.IsNullOrWhiteSpace(PlanoIdParam);
    public bool MostrarBotaoSalvar => !EhInspecao;
    public bool PodeSalvar => !EstaSalvando && !EhInspecao;

    public bool EhModoServico => TipoRegistroIndex == 0;
    public bool EhModoPlano => TipoRegistroIndex == 1;
    public bool MostrarVinculoPlano => EhModoServico && string.Equals(TipoManutencaoSelecionado, "Preventiva", StringComparison.OrdinalIgnoreCase);

    public string RotuloDescricao => EhModoPlano ? "Título do Plano Preventivo" : "Descrição do Serviço";
    public string PlaceholderDescricao => EhModoPlano ? "Ex.: Troca de óleo e filtros" : "Ex.: Troca de óleo, filtros, revisão 60 mil KM";
    public string RotuloKm => EhModoPlano ? "Intervalo do Gatilho (a cada X KM)" : "Quilometragem Realizada (KM)";

    public string TituloPagina => Modo?.ToLowerInvariant() switch
    {
        "editar" => EhModoPlano ? "Editar Plano Preventivo" : "Editar Serviço",
        "inspecionar" => EhModoPlano ? "Inspecionar Plano" : "Inspecionar Serviço",
        _ => EhModoPlano ? "Novo Plano Preventivo" : "Registrar Serviço"
    };

    public string TextoBotaoSalvar => EhCriacao ? "SALVAR" : "ATUALIZAR";
    public string TextoBotaoCancelar => EhInspecao ? "FECHAR" : "CANCELAR";

    public ManutencaoPlanoKmViewModel(Supabase.Client supabaseClient, DatabaseService db)
    {
        _supabaseClient = supabaseClient;
        _db = db;
    }

    partial void OnEstaSalvandoChanged(bool value) => OnPropertyChanged(nameof(PodeSalvar));

    partial void OnTipoCadastroChanged(string value)
    {
        TipoRegistroIndex = string.Equals(value, "plano", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
    }

    partial void OnPlanoIdParamChanged(string? value) => OnPropertyChanged(nameof(PodeTrocarTipoRegistro));

    partial void OnTipoRegistroIndexChanged(int value)
    {
        OnPropertyChanged(nameof(EhModoServico));
        OnPropertyChanged(nameof(EhModoPlano));
        OnPropertyChanged(nameof(MostrarVinculoPlano));
        OnPropertyChanged(nameof(RotuloDescricao));
        OnPropertyChanged(nameof(PlaceholderDescricao));
        OnPropertyChanged(nameof(RotuloKm));
        OnPropertyChanged(nameof(TituloPagina));

        if (EhCriacao && VeiculoSelecionado != null)
        {
            if (EhModoPlano && string.IsNullOrWhiteSpace(KmBaseInicialTexto))
                KmBaseInicialTexto = VeiculoSelecionado.KmAtual.ToString("0", Pt);
            else if (EhModoServico && string.IsNullOrWhiteSpace(KmTexto))
                KmTexto = VeiculoSelecionado.KmAtual.ToString("0", Pt);
        }
    }

    partial void OnTipoManutencaoSelecionadoChanged(string value)
    {
        OnPropertyChanged(nameof(MostrarVinculoPlano));
    }

    partial void OnModoChanged(string value)
    {
        OnPropertyChanged(nameof(EhCriacao));
        OnPropertyChanged(nameof(EhInspecao));
        OnPropertyChanged(nameof(PodeEditar));
        OnPropertyChanged(nameof(PodeTrocarTipoRegistro));
        OnPropertyChanged(nameof(MostrarBotaoSalvar));
        OnPropertyChanged(nameof(PodeSalvar));
        OnPropertyChanged(nameof(TituloPagina));
        OnPropertyChanged(nameof(TextoBotaoSalvar));
        OnPropertyChanged(nameof(TextoBotaoCancelar));
    }

    partial void OnVeiculoSelecionadoChanged(VeiculoOpcao? value)
    {
        AtualizarPlanosDoVeiculo(value?.Id);

        if (EhCriacao && value != null)
        {
            if (EhModoServico && string.IsNullOrWhiteSpace(KmTexto))
                KmTexto = value.KmAtual.ToString("0", Pt);

            if (EhModoPlano && string.IsNullOrWhiteSpace(KmBaseInicialTexto))
                KmBaseInicialTexto = value.KmAtual.ToString("0", Pt);
        }
    }

    public async Task InicializarAsync()
    {
        if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet)
        {
            var respVeiculos = await _supabaseClient.From<Veiculo>().Get();
            var respPlanos = await _supabaseClient.From<PlanoManutencao>().Get();
            await _db.ReplaceAllSyncedAsync(respVeiculos.Models);
            await _db.ReplaceAllSyncedAsync(respPlanos.Models);
        }

        var veiculos = await _db.GetAllAsync<Veiculo>();
        _todosPlanos = (await _db.GetAllAsync<PlanoManutencao>()).Where(p => p.Ativo ?? true).ToList();

        Veiculos.Clear();
        foreach (var v in veiculos.Where(x => x.Ativo ?? true).OrderBy(x => x.Placa))
        {
            var km = v.KmAcumulado ?? 0m;
            Veiculos.Add(new VeiculoOpcao
            {
                Id = v.Id,
                Descricao = $"{v.Placa.ToUpperInvariant()} • {v.Marca} {v.Modelo} ({km.ToString("N0", Pt)} KM)",
                KmAtual = km,
                Model = v
            });
        }

        if (!string.IsNullOrWhiteSpace(ItemId))
        {
            if (EhModoPlano)
                await CarregarPlanoExistenteAsync(ItemId);
            else
                await CarregarHistoricoExistenteAsync(ItemId);
            return;
        }

        // Pré-seleção vinda do botão rápido "Registrar execução" no card do Plano
        if (!string.IsNullOrWhiteSpace(VeiculoIdParam))
        {
            VeiculoSelecionado = Veiculos.FirstOrDefault(v => v.Id == VeiculoIdParam) ?? Veiculos.FirstOrDefault();
            TipoManutencaoSelecionado = "Preventiva";

            if (!string.IsNullOrWhiteSpace(PlanoIdParam))
            {
                var planoAlvo = PlanosDoVeiculo.FirstOrDefault(p => p.Id == PlanoIdParam);
                if (planoAlvo != null)
                {
                    PlanoSelecionado = planoAlvo;
                    if (string.IsNullOrWhiteSpace(TituloOuDescricao))
                        TituloOuDescricao = planoAlvo.TituloPuro;
                }
            }
            return;
        }

        if (VeiculoSelecionado == null)
            VeiculoSelecionado = Veiculos.FirstOrDefault();
    }

    private void AtualizarPlanosDoVeiculo(string? veiculoId)
    {
        PlanosDoVeiculo.Clear();
        PlanosDoVeiculo.Add(new PlanoOpcao { Id = null, Titulo = "Nenhum plano específico (avulso)", TituloPuro = string.Empty });

        if (string.IsNullOrWhiteSpace(veiculoId)) return;

        foreach (var p in _todosPlanos.Where(x => x.VeiculoId == veiculoId).OrderBy(x => x.Titulo))
        {
            PlanosDoVeiculo.Add(new PlanoOpcao
            {
                Id = p.Id,
                Titulo = $"{p.Titulo} ({(p.IntervaloKm ?? 0).ToString("N0", Pt)} KM)",
                TituloPuro = p.Titulo ?? string.Empty
            });
        }

        PlanoSelecionado = PlanosDoVeiculo.FirstOrDefault();
    }

    private async Task CarregarPlanoExistenteAsync(string id)
    {
        _planoEmEdicao = await _db.GetByIdAsync<PlanoManutencao>(id);
        if (_planoEmEdicao == null) return;

        VeiculoSelecionado = Veiculos.FirstOrDefault(v => v.Id == _planoEmEdicao.VeiculoId);
        TituloOuDescricao = _planoEmEdicao.Titulo ?? string.Empty;
        KmTexto = (_planoEmEdicao.IntervaloKm ?? 0m).ToString("0.##", Pt);
        KmBaseInicialTexto = (_planoEmEdicao.KmBaseInicial ?? 0m).ToString("0.##", Pt);
        AlertaAntecipadoKmTexto = (_planoEmEdicao.AlertaAntecipadoKm ?? 1000m).ToString("0.##", Pt);
        IntervaloDiasTexto = _planoEmEdicao.IntervaloDias?.ToString() ?? string.Empty;
    }

    private async Task CarregarHistoricoExistenteAsync(string id)
    {
        _historicoEmEdicao = await _db.GetByIdAsync<HistoricoManutencao>(id);
        if (_historicoEmEdicao == null) return;

        VeiculoSelecionado = Veiculos.FirstOrDefault(v => v.Id == _historicoEmEdicao.VeiculoId);
        TipoManutencaoSelecionado = OpcoesTipoManutencao.FirstOrDefault(
            o => string.Equals(o, _historicoEmEdicao.TipoManutencao, StringComparison.OrdinalIgnoreCase))
            ?? "Preventiva";

        PlanoSelecionado = PlanosDoVeiculo.FirstOrDefault(p => p.Id == _historicoEmEdicao.PlanoManutencaoId)
                           ?? PlanosDoVeiculo.FirstOrDefault();

        TituloOuDescricao = _historicoEmEdicao.DescricaoServico ?? string.Empty;
        KmTexto = _historicoEmEdicao.KmRealizado.ToString("0.##", Pt);
        CustoTexto = _historicoEmEdicao.CustoTotal.ToString("0.00", Pt);
        Oficina = _historicoEmEdicao.OficinaFornecedor ?? string.Empty;
        DataRealizada = _historicoEmEdicao.DataRealizada == default ? DateTime.Today : _historicoEmEdicao.DataRealizada;
    }

    [RelayCommand]
    private async Task SalvarAsync()
    {
        if (EstaSalvando || EhInspecao) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para salvar manutenções.");
            return;
        }

        if (VeiculoSelecionado == null)
        {
            await ExibirAlerta("Campo obrigatório", "Selecione um veículo cadastrado.");
            return;
        }

        if (string.IsNullOrWhiteSpace(TituloOuDescricao))
        {
            await ExibirAlerta("Campo obrigatório", $"Preencha o campo {RotuloDescricao}.");
            return;
        }

        if (!TryParseDecimal(KmTexto, out var kmValor) || kmValor <= 0)
        {
            await ExibirAlerta("KM inválida", "Informe uma quilometragem válida maior que zero.");
            return;
        }

        EstaSalvando = true;
        try
        {
            if (EhModoPlano)
                await SalvarPlanoAsync(kmValor);
            else
                await SalvarHistoricoAsync(kmValor);

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro ao salvar", $"Não foi possível salvar: {ex.Message}");
        }
        finally
        {
            EstaSalvando = false;
        }
    }

    private async Task SalvarPlanoAsync(decimal intervaloKm)
    {
        TryParseDecimal(AlertaAntecipadoKmTexto, out var alertaKm);
        int.TryParse((IntervaloDiasTexto ?? string.Empty).Trim(), out var dias);

        // Se o usuário não informar a KM base, assume o hodômetro atual do veículo
        decimal kmBase = TryParseDecimal(KmBaseInicialTexto, out var baseInformada) && baseInformada >= 0
            ? baseInformada
            : VeiculoSelecionado!.KmAtual;

        if (EhCriacao)
        {
            var novo = new PlanoManutencao
            {
                Id = Guid.NewGuid().ToString(),
                VeiculoId = VeiculoSelecionado!.Id,
                Titulo = TituloOuDescricao.Trim(),
                IntervaloKm = intervaloKm,
                KmBaseInicial = kmBase,
                IntervaloDias = dias > 0 ? dias : null,
                AlertaAntecipadoKm = alertaKm > 0 ? alertaKm : 1000m,
                Ativo = true,
                CriadoEm = DateTime.UtcNow,
                Sincronizado = true,
                PrecisaAtualizar = false
            };

            var resp = await _supabaseClient.From<PlanoManutencao>().Insert(novo);
            await _db.SaveAsync(resp.Models.FirstOrDefault() ?? novo);
            await ExibirAlerta("Sucesso", "Plano preventivo cadastrado!");
        }
        else if (_planoEmEdicao != null)
        {
            _planoEmEdicao.VeiculoId = VeiculoSelecionado!.Id;
            _planoEmEdicao.Titulo = TituloOuDescricao.Trim();
            _planoEmEdicao.IntervaloKm = intervaloKm;
            _planoEmEdicao.KmBaseInicial = kmBase;
            _planoEmEdicao.IntervaloDias = dias > 0 ? dias : null;
            _planoEmEdicao.AlertaAntecipadoKm = alertaKm > 0 ? alertaKm : 1000m;

            await _supabaseClient.From<PlanoManutencao>().Update(_planoEmEdicao);
            await _db.SaveAsync(_planoEmEdicao);
            await ExibirAlerta("Sucesso", "Plano preventivo atualizado!");
        }
    }

    private async Task SalvarHistoricoAsync(decimal kmRealizado)
    {
        if (!TryParseDecimal(CustoTexto, out var custo) || custo < 0)
        {
            await ExibirAlerta("Custo inválido", "Informe um valor de custo válido (ou 0).");
            return;
        }

        if (string.IsNullOrWhiteSpace(Oficina))
        {
            await ExibirAlerta("Campo obrigatório", "Informe a oficina ou fornecedor.");
            return;
        }

        var planoId = MostrarVinculoPlano ? PlanoSelecionado?.Id : null;
        var tipoNormalizado = (TipoManutencaoSelecionado ?? "PREVENTIVA").Trim().ToUpperInvariant();
        HistoricoManutencao? servicoSalvo = null;

        if (EhCriacao)
        {
            var novo = new HistoricoManutencao
            {
                Id = Guid.NewGuid().ToString(),
                VeiculoId = VeiculoSelecionado!.Id,
                PlanoManutencaoId = planoId,
                TipoManutencao = tipoNormalizado,
                DescricaoServico = TituloOuDescricao.Trim(),
                KmRealizado = kmRealizado,
                DataRealizada = DataRealizada,
                OficinaFornecedor = Oficina.Trim(),
                CustoTotal = custo,
                CriadoEm = DateTime.UtcNow,
                Sincronizado = true,
                PrecisaAtualizar = false
            };

            var resp = await _supabaseClient.From<HistoricoManutencao>().Insert(novo);
            servicoSalvo = resp.Models.FirstOrDefault() ?? novo;
            await _db.SaveAsync(servicoSalvo);
        }
        else if (_historicoEmEdicao != null)
        {
            _historicoEmEdicao.VeiculoId = VeiculoSelecionado!.Id;
            _historicoEmEdicao.PlanoManutencaoId = planoId;
            _historicoEmEdicao.TipoManutencao = tipoNormalizado;
            _historicoEmEdicao.DescricaoServico = TituloOuDescricao.Trim();
            _historicoEmEdicao.KmRealizado = kmRealizado;
            _historicoEmEdicao.DataRealizada = DataRealizada;
            _historicoEmEdicao.OficinaFornecedor = Oficina.Trim();
            _historicoEmEdicao.CustoTotal = custo;

            await _supabaseClient.From<HistoricoManutencao>().Update(_historicoEmEdicao);
            await _db.SaveAsync(_historicoEmEdicao);
            servicoSalvo = _historicoEmEdicao;
        }

        var veic = VeiculoSelecionado!.Model;
        if (servicoSalvo != null)
        {
            var placa = veic.Placa?.ToUpperInvariant() ?? "Veículo";
            await SincronizarDespesaManutencaoAsync(servicoSalvo, placa);
        }

        if (kmRealizado > (veic.KmAcumulado ?? 0m))
        {
            veic.KmAcumulado = kmRealizado;
            await _supabaseClient.From<Veiculo>().Update(veic);
            await _db.SaveAsync(veic);
        }

        await ExibirAlerta("Sucesso", EhCriacao ? "Serviço registrado com sucesso!" : "Serviço atualizado com sucesso!");
    }

    [RelayCommand]
    private async Task CancelarAsync() => await Shell.Current.GoToAsync("..");

    private static bool TryParseDecimal(string? texto, out decimal valor)
    {
        var limpo = (texto ?? string.Empty).Trim().Replace(".", "").Replace(",", ".");
        return decimal.TryParse(limpo, NumberStyles.Any, CultureInfo.InvariantCulture, out valor);
    }

    private static async Task ExibirAlerta(string titulo, string mensagem)
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina != null)
            await pagina.DisplayAlertAsync(titulo, mensagem, "OK");
    }

    private async Task SincronizarDespesaManutencaoAsync(HistoricoManutencao servico, string placa)
    {
        var movs = await _db.GetAllAsync<Movimentacao>();
        var existente = movs.FirstOrDefault(m =>
            (m.Ativo ?? true) && m.HistoricoManutencaoId == servico.Id);

        // Se o custo foi zerado na edição, inativa a despesa existente
        if (servico.CustoTotal <= 0)
        {
            if (existente != null)
            {
                existente.Ativo = false;
                await _supabaseClient.From<Movimentacao>().Update(existente);
                await _db.SaveAsync(existente);
            }
            return;
        }

        if (existente != null)
        {
            existente.VeiculoId = servico.VeiculoId;
            existente.Descricao = $"Manutenção {placa}: {servico.DescricaoServico}";
            existente.Valor = servico.CustoTotal;
            existente.DataVencimento = servico.DataRealizada.Date;
            existente.DataPagamento = servico.DataRealizada.Date;

            await _supabaseClient.From<Movimentacao>().Update(existente);
            await _db.SaveAsync(existente);
            return;
        }

        var categorias = await _db.GetAllAsync<Categoria>();
        var catManut = categorias.FirstOrDefault(c =>
            c.Nome.Contains("manut", StringComparison.OrdinalIgnoreCase))
            ?? categorias.FirstOrDefault(c => !string.Equals(c.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase));

        var formas = await _db.GetAllAsync<FormaPagamento>();
        var formaPadrao = formas.FirstOrDefault();
        if (catManut == null || formaPadrao == null) return;

        string? usuarioId = null;
        var emailLogado = _supabaseClient.Auth.CurrentUser?.Email;
        if (!string.IsNullOrWhiteSpace(emailLogado))
        {
            var usuarios = await _db.GetAllAsync<Usuario>();
            usuarioId = usuarios.FirstOrDefault(u =>
                string.Equals(u.Email, emailLogado, StringComparison.OrdinalIgnoreCase))?.Id;
        }

        var mov = new Movimentacao
        {
            Id = Guid.NewGuid().ToString(),
            CategoriaId = catManut.Id,
            FormaPagamentoId = formaPadrao.Id,
            UsuarioLancamentoId = usuarioId,
            VeiculoId = servico.VeiculoId,
            HistoricoManutencaoId = servico.Id,
            Descricao = $"Manutenção {placa}: {servico.DescricaoServico}",
            Valor = servico.CustoTotal,
            Status = "PAGO",
            DataVencimento = servico.DataRealizada.Date,
            DataPagamento = servico.DataRealizada.Date,
            Ativo = true,
            CriadoEm = DateTime.UtcNow,
            Sincronizado = true,
            PrecisaAtualizar = false
        };

        var resp = await _supabaseClient.From<Movimentacao>().Insert(mov);
        await _db.SaveAsync(resp.Models.FirstOrDefault() ?? mov);
    }
}