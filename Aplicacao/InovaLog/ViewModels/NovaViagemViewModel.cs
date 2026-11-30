using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InovaLog.Models;
using InovaLog.Services;

namespace InovaLog.ViewModels;

public class RotaOpcao
{
    public string Id { get; init; } = string.Empty;
    public string Descricao { get; init; } = string.Empty;
    public decimal DistanciaKm { get; init; }
}

public class ViagemIdaOpcao
{
    public string? Id { get; init; }
    public string Descricao { get; init; } = string.Empty;
}

[QueryProperty(nameof(ViagemId), "ViagemId")]
[QueryProperty(nameof(Modo), "Modo")]
public partial class NovaViagemViewModel : ObservableObject
{
    private static readonly CultureInfo Pt = new("pt-BR");

    private readonly Supabase.Client _supabaseClient;
    private readonly DatabaseService _db;
    private Viagem? _viagemEmEdicao;
    private Movimentacao? _freteEmEdicao;
    private List<Motorista> _listaMotoristas = new();

    public ObservableCollection<VeiculoOpcao> Veiculos { get; } = new();
    public ObservableCollection<RotaOpcao> Rotas { get; } = new();
    public ObservableCollection<MotoristaOpcao> Motoristas { get; } = new();
    public ObservableCollection<ViagemIdaOpcao> ViagensIda { get; } = new();

    [ObservableProperty] private string? viagemId;
    [ObservableProperty] private string modo = "criar";

    // 0 = Ida com Carga | 1 = Retorno Vazio
    [ObservableProperty] private int tipoViagemIndex = 0;

    [ObservableProperty] private VeiculoOpcao? veiculoSelecionado;
    [ObservableProperty] private RotaOpcao? rotaSelecionada;
    [ObservableProperty] private MotoristaOpcao? motoristaSelecionado;
    [ObservableProperty] private ViagemIdaOpcao? viagemIdaSelecionada;
    [ObservableProperty] private string hodometroInicialTexto = string.Empty;
    [ObservableProperty] private string valorFreteTexto = string.Empty;

    // 0 = Já Recebido (PAGO) | 1 = A Receber (PENDENTE)
    [ObservableProperty] private int statusFreteIndex = 1;

    [ObservableProperty] private string alertaCnh = string.Empty;
    [ObservableProperty] private bool estaSalvando;

    public bool EhCriacao => string.Equals(Modo, "criar", StringComparison.OrdinalIgnoreCase);
    public bool EhInspecao => string.Equals(Modo, "inspecionar", StringComparison.OrdinalIgnoreCase);
    public bool PodeVerFinanceiro => SessaoPerfil.TemAcesso(ModuloApp.Financeiro);
    public bool MostrarSecaoFrete => EhIdaComCarga && PodeVerFinanceiro;
    public bool PodeEditar => !EhInspecao;
    public bool MostrarBotaoSalvar => !EhInspecao;
    public bool PodeSalvar => !EstaSalvando && !EhInspecao;
    public bool EhRetornoVazio => TipoViagemIndex == 1;
    public bool EhIdaComCarga => !EhRetornoVazio;
    public bool TemAlertaCnh => !string.IsNullOrWhiteSpace(AlertaCnh);

    public string TituloPagina => Modo?.ToLowerInvariant() switch
    {
        "editar" => "Editar Viagem",
        "inspecionar" => "Inspecionar Viagem",
        _ => "Nova Viagem"
    };

    public string TextoBotaoSalvar => EhCriacao ? "INICIAR VIAGEM" : "ATUALIZAR";
    public string TextoBotaoCancelar => EhInspecao ? "FECHAR" : "CANCELAR";

    public NovaViagemViewModel(Supabase.Client supabaseClient, DatabaseService db)
    {
        _supabaseClient = supabaseClient;
        _db = db;
    }

    partial void OnEstaSalvandoChanged(bool value) => OnPropertyChanged(nameof(PodeSalvar));

    partial void OnTipoViagemIndexChanged(int value)
    {
        OnPropertyChanged(nameof(EhRetornoVazio));
        OnPropertyChanged(nameof(EhIdaComCarga));
        OnPropertyChanged(nameof(MostrarSecaoFrete));
    }

    partial void OnAlertaCnhChanged(string value) => OnPropertyChanged(nameof(TemAlertaCnh));

    partial void OnModoChanged(string value)
    {
        OnPropertyChanged(nameof(EhCriacao));
        OnPropertyChanged(nameof(EhInspecao));
        OnPropertyChanged(nameof(PodeEditar));
        OnPropertyChanged(nameof(MostrarBotaoSalvar));
        OnPropertyChanged(nameof(PodeSalvar));
        OnPropertyChanged(nameof(TituloPagina));
        OnPropertyChanged(nameof(TextoBotaoSalvar));
        OnPropertyChanged(nameof(TextoBotaoCancelar));
    }

    partial void OnVeiculoSelecionadoChanged(VeiculoOpcao? value)
    {
        if (value == null || !EhCriacao) return;

        HodometroInicialTexto = value.KmAtual.ToString("0", Pt);

        if (!string.IsNullOrWhiteSpace(value.Model.MotoristaResponsavelId))
        {
            var respId = value.Model.MotoristaResponsavelId;
            var usuarioIdTitular = _listaMotoristas
                .FirstOrDefault(m => m.Id == respId || m.UsuarioId == respId)?.UsuarioId ?? respId;

            var titular = Motoristas.FirstOrDefault(m => m.Id == usuarioIdTitular);
            if (titular != null)
                MotoristaSelecionado = titular;
        }
    }

    partial void OnMotoristaSelecionadoChanged(MotoristaOpcao? value)
    {
        if (value?.CnhValidade == null)
        {
            AlertaCnh = string.Empty;
            return;
        }

        var dias = (value.CnhValidade.Value.Date - DateTime.Today).Days;
        if (dias < 0)
            AlertaCnh = $"Atenção: CNH vencida há {Math.Abs(dias)} dia(s) ({value.CnhValidade.Value:dd/MM/yyyy}).";
        else if (dias <= 30)
            AlertaCnh = $"Aviso: CNH vence em {dias} dia(s) ({value.CnhValidade.Value:dd/MM/yyyy}).";
        else
            AlertaCnh = string.Empty;
    }

    public async Task InicializarAsync()
    {
        await PopularListasDoCacheAsync();
        OnPropertyChanged(nameof(PodeVerFinanceiro));
        OnPropertyChanged(nameof(MostrarSecaoFrete));

        try
        {
            if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet &&
                _supabaseClient.Auth.CurrentSession != null)
            {
                var respVeic = await _supabaseClient.From<Veiculo>().Get();
                var respRotas = await _supabaseClient.From<Rota>().Get();
                var respMot = await _supabaseClient.From<Motorista>().Get();
                var respUsu = await _supabaseClient.From<Usuario>().Get();
                var respVig = await _supabaseClient.From<Viagem>().Get();

                if (respVeic.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respVeic.Models);
                if (respRotas.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respRotas.Models);
                if (respMot.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respMot.Models);
                if (respUsu.Models.Count > 0) await _db.ReplaceAllSyncedAsync(respUsu.Models);
                await _db.ReplaceAllSyncedAsync(respVig.Models);

                await PopularListasDoCacheAsync();
            }
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Aviso", $"Usando dados locais. Falha ao sincronizar: {ex.Message}");
        }
    }

    private async Task PopularListasDoCacheAsync()
    {
        var veiculos = await _db.GetAllAsync<Veiculo>();
        var rotas = await _db.GetAllAsync<Rota>();
        _listaMotoristas = await _db.GetAllAsync<Motorista>();
        var usuarios = (await _db.GetAllAsync<Usuario>()).ToDictionary(u => u.Id, u => u);
        var viagens = await _db.GetAllAsync<Viagem>();

        var veicSelId = VeiculoSelecionado?.Id;
        var rotaSelId = RotaSelecionada?.Id;
        var motSelId = MotoristaSelecionado?.Id;

        // 1. Motoristas
        Motoristas.Clear();
        foreach (var m in _listaMotoristas)
        {
            if (string.IsNullOrWhiteSpace(m.UsuarioId)) continue;
            if (!usuarios.TryGetValue(m.UsuarioId, out var u) || u.Ativo == false) continue;

            var cnh = string.IsNullOrWhiteSpace(m.CnhCategoria) ? "" : $" (CNH {m.CnhCategoria})";
            Motoristas.Add(new MotoristaOpcao
            {
                Id = m.UsuarioId,
                NomeExibicao = $"{u.Nome}{cnh}",
                CnhValidade = m.CnhValidade
            });
        }

        // 2. Veículos
        Veiculos.Clear();
        var listaVeic = EhCriacao
            ? veiculos.Where(v => (v.Ativo ?? true) &&
                                  !string.Equals(v.Status, "Manutenção", StringComparison.OrdinalIgnoreCase) &&
                                  !string.Equals(v.Status, "Em viagem", StringComparison.OrdinalIgnoreCase))
            : veiculos.Where(v => v.Ativo ?? true);

        foreach (var v in listaVeic.OrderBy(x => x.Placa))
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

        // 3. Rotas ativas
        Rotas.Clear();
        var listaRotas = EhCriacao ? rotas.Where(r => r.Ativo ?? true) : rotas;
        var mapaRotas = rotas.ToDictionary(r => r.Id, r => r);

        foreach (var r in listaRotas.OrderBy(x => x.Nome ?? x.CidadeOrigem))
        {
            var prefixo = string.IsNullOrWhiteSpace(r.Nome) ? "" : $"{r.Nome} • ";
            Rotas.Add(new RotaOpcao
            {
                Id = r.Id,
                Descricao = $"{prefixo}{r.CidadeOrigem} → {r.CidadeDestino} ({r.DistanciaEstimadaKm.ToString("N0", Pt)} KM)",
                DistanciaKm = r.DistanciaEstimadaKm
            });
        }

        // 4. Viagens de Ida recentes
        ViagensIda.Clear();
        ViagensIda.Add(new ViagemIdaOpcao { Id = null, Descricao = "Sem vínculo com viagem de ida" });
        foreach (var vg in viagens.Where(x => !(x.TipoViagem ?? "").Contains("RETORNO", StringComparison.OrdinalIgnoreCase))
                                  .OrderByDescending(x => x.DataInicio ?? x.CriadoEm)
                                  .Take(20))
        {
            mapaRotas.TryGetValue(vg.RotaId ?? "", out var rt);
            var cod = vg.NumeroViagem.HasValue && vg.NumeroViagem.Value > 0 ? $"VG-{vg.NumeroViagem.Value}" : "VG";
            var trajeto = rt != null ? $"{rt.CidadeOrigem} → {rt.CidadeDestino}" : "Rota";
            ViagensIda.Add(new ViagemIdaOpcao { Id = vg.Id, Descricao = $"{cod} • {trajeto}" });
        }

        if (!string.IsNullOrWhiteSpace(ViagemId))
        {
            await CarregarViagemExistenteAsync(ViagemId);
        }
        else
        {
            ViagemIdaSelecionada ??= ViagensIda.FirstOrDefault();
            VeiculoSelecionado = Veiculos.FirstOrDefault(v => v.Id == veicSelId) ?? Veiculos.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(rotaSelId))
                RotaSelecionada = Rotas.FirstOrDefault(r => r.Id == rotaSelId);
            if (!string.IsNullOrWhiteSpace(motSelId))
                MotoristaSelecionado = Motoristas.FirstOrDefault(m => m.Id == motSelId);
        }
    }

    private async Task CarregarViagemExistenteAsync(string id)
    {
        _viagemEmEdicao = await _db.GetByIdAsync<Viagem>(id);
        if (_viagemEmEdicao == null) return;

        VeiculoSelecionado = Veiculos.FirstOrDefault(v => v.Id == _viagemEmEdicao.VeiculoId);
        RotaSelecionada = Rotas.FirstOrDefault(r => r.Id == _viagemEmEdicao.RotaId);
        MotoristaSelecionado = Motoristas.FirstOrDefault(m => m.Id == _viagemEmEdicao.MotoristaId);
        TipoViagemIndex = (_viagemEmEdicao.TipoViagem ?? "").Contains("RETORNO", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        ViagemIdaSelecionada = ViagensIda.FirstOrDefault(v => v.Id == _viagemEmEdicao.ViagemOrigemId) ?? ViagensIda.FirstOrDefault();
        HodometroInicialTexto = _viagemEmEdicao.HodometroInicial.ToString("0.##", Pt);

        if (PodeVerFinanceiro)
        {
            var categorias = (await _db.GetAllAsync<Categoria>()).ToDictionary(c => c.Id, c => c);
            var movsViagem = (await _db.GetAllAsync<Movimentacao>()).Where(m => (m.Ativo ?? true) && m.ViagemId == id);

            _freteEmEdicao = movsViagem.FirstOrDefault(m =>
                categorias.TryGetValue(m.CategoriaId, out var c) &&
                string.Equals(c.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase));

            if (_freteEmEdicao != null)
            {
                ValorFreteTexto = _freteEmEdicao.Valor.ToString("0.00", Pt);
                StatusFreteIndex = string.Equals(_freteEmEdicao.Status, "PAGO", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
            }
        }
    }

    [RelayCommand]
    private async Task SalvarAsync()
    {
        if (EstaSalvando || EhInspecao) return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await ExibirAlerta("Sem conexão", "Conecte-se à internet para iniciar ou atualizar viagens.");
            return;
        }

        if (VeiculoSelecionado == null || RotaSelecionada == null || MotoristaSelecionado == null)
        {
            await ExibirAlerta("Campos obrigatórios", "Selecione o Veículo, a Rota Padrão e o Motorista.");
            return;
        }

        var limpo = (HodometroInicialTexto ?? string.Empty).Trim().Replace(".", "").Replace(",", ".");
        if (!decimal.TryParse(limpo, NumberStyles.Any, CultureInfo.InvariantCulture, out var hodometro) || hodometro < 0)
        {
            await ExibirAlerta("Hodômetro inválido", "Informe um hodômetro inicial válido.");
            return;
        }

        EstaSalvando = true;
        try
        {
            var tipo = EhRetornoVazio ? "RETORNO_VAZIO" : "IDA";
            var origemId = EhRetornoVazio ? ViagemIdaSelecionada?.Id : null;

            if (EhCriacao)
            {
                var nova = new Viagem
                {
                    Id = Guid.NewGuid().ToString(),
                    VeiculoId = VeiculoSelecionado.Id,
                    RotaId = RotaSelecionada.Id,
                    MotoristaId = MotoristaSelecionado.Id!,
                    ViagemOrigemId = origemId,
                    DistanciaEstimadaKm = RotaSelecionada.DistanciaKm,
                    HodometroInicial = hodometro,
                    DataInicio = DateTime.UtcNow,
                    Status = "EM_ANDAMENTO",
                    TipoViagem = tipo,
                    CriadoEm = DateTime.UtcNow,
                    Sincronizado = true,
                    PrecisaAtualizar = false
                };

                var resp = await _supabaseClient.From<Viagem>().Insert(nova);
                var viagemSalva = resp.Models.FirstOrDefault() ?? nova;
                await _db.SaveAsync(viagemSalva);

                await SalvarFreteViagemAsync(viagemSalva);

                var veic = VeiculoSelecionado.Model;
                veic.Status = "Em viagem";
                if (hodometro > (veic.KmAcumulado ?? 0m))
                    veic.KmAcumulado = hodometro;

                await _supabaseClient.From<Veiculo>().Update(veic);
                await _db.SaveAsync(veic);

                await ExibirAlerta("Sucesso", "Viagem iniciada com sucesso!");
            }
            else if (_viagemEmEdicao != null)
            {
                _viagemEmEdicao.VeiculoId = VeiculoSelecionado.Id;
                _viagemEmEdicao.RotaId = RotaSelecionada.Id;
                _viagemEmEdicao.MotoristaId = MotoristaSelecionado.Id!;
                _viagemEmEdicao.ViagemOrigemId = origemId;
                _viagemEmEdicao.DistanciaEstimadaKm = RotaSelecionada.DistanciaKm;
                _viagemEmEdicao.HodometroInicial = hodometro;
                _viagemEmEdicao.TipoViagem = tipo;

                await _supabaseClient.From<Viagem>().Update(_viagemEmEdicao);
                await _db.SaveAsync(_viagemEmEdicao);

                await SalvarFreteViagemAsync(_viagemEmEdicao);

                await ExibirAlerta("Sucesso", "Viagem atualizada com sucesso!");
            }

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await ExibirAlerta("Erro ao salvar", $"Não foi possível salvar a viagem: {ex.Message}");
        }
        finally
        {
            EstaSalvando = false;
        }
    }

    private async Task SalvarFreteViagemAsync(Viagem viagem)
    {
        if (!PodeVerFinanceiro || !EhIdaComCarga || string.IsNullOrWhiteSpace(ValorFreteTexto))
            return;

        var limpo = ValorFreteTexto.Trim().Replace("R$", "").Replace(".", "").Replace(",", ".").Trim();
        if (!decimal.TryParse(limpo, NumberStyles.Any, CultureInfo.InvariantCulture, out var valorFrete) || valorFrete <= 0)
            return;

        var categorias = await _db.GetAllAsync<Categoria>();
        var catEntrada = categorias.FirstOrDefault(c =>
            string.Equals(c.Tipo, "ENTRADA", StringComparison.OrdinalIgnoreCase));

        if (catEntrada == null) return;

        var formas = await _db.GetAllAsync<FormaPagamento>();
        var formaPadrao = formas.FirstOrDefault();
        if (formaPadrao == null) return;

        var pago = StatusFreteIndex == 0;
        var cod = viagem.NumeroViagem.HasValue && viagem.NumeroViagem.Value > 0 ? $"VG-{viagem.NumeroViagem.Value}" : "VG";
        var desc = $"Frete {cod} • {RotaSelecionada?.Descricao ?? "Viagem"}";

        if (_freteEmEdicao == null)
        {
            string? usuarioId = null;
            var emailLogado = _supabaseClient.Auth.CurrentUser?.Email;
            if (!string.IsNullOrWhiteSpace(emailLogado))
            {
                var usuarios = await _db.GetAllAsync<Usuario>();
                usuarioId = usuarios.FirstOrDefault(u =>
                    string.Equals(u.Email, emailLogado, StringComparison.OrdinalIgnoreCase))?.Id;
            }

            var movFrete = new Movimentacao
            {
                Id = Guid.NewGuid().ToString(),
                CategoriaId = catEntrada.Id,
                FormaPagamentoId = formaPadrao.Id,
                UsuarioLancamentoId = usuarioId,
                ViagemId = viagem.Id,
                Descricao = desc,
                Valor = valorFrete,
                Status = pago ? "PAGO" : "PENDENTE",
                DataVencimento = DateTime.Today,
                DataPagamento = pago ? DateTime.Today : null,
                Ativo = true,
                CriadoEm = DateTime.UtcNow,
                Sincronizado = true,
                PrecisaAtualizar = false
            };

            var resp = await _supabaseClient.From<Movimentacao>().Insert(movFrete);
            await _db.SaveAsync(resp.Models.FirstOrDefault() ?? movFrete);
        }
        else
        {
            _freteEmEdicao.Valor = valorFrete;
            _freteEmEdicao.Status = pago ? "PAGO" : "PENDENTE";
            _freteEmEdicao.DataPagamento = pago ? (_freteEmEdicao.DataPagamento ?? DateTime.Today) : null;

            await _supabaseClient.From<Movimentacao>().Update(_freteEmEdicao);
            await _db.SaveAsync(_freteEmEdicao);
        }
    }

    [RelayCommand]
    private async Task CancelarAsync() => await Shell.Current.GoToAsync("..");

    private static async Task ExibirAlerta(string titulo, string mensagem)
    {
        var pagina = Application.Current?.Windows[0].Page;
        if (pagina != null)
            await pagina.DisplayAlertAsync(titulo, mensagem, "OK");
    }
}