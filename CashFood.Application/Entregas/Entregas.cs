using System.Security.Cryptography;
using CashFood.Application.Cadastros;
using CashFood.Application.Caixas;
using CashFood.Application.Estoque;
using CashFood.Application.Vendas;
using CashFood.Domain.Entregas;

namespace CashFood.Application.Entregas;

public sealed class EntregaDados
{
    public string Destinatario { get; init; } = "";
    public string Telefone { get; init; } = "";
    public string? Cep { get; init; }
    public string Endereco { get; init; } = "";
    public string? Numero { get; init; }
    public string? Complemento { get; init; }
    public string? Bairro { get; init; }
    public string? Cidade { get; init; }
    public string? Uf { get; init; }
    public string? Referencia { get; init; }
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    /// <summary>Nula calcula pela distância.</summary>
    public decimal? TaxaEntrega { get; init; }
    public long? MeioPagamentoId { get; init; }
    public decimal? TrocoPara { get; init; }

    public Ponto? Ponto => Domain.Entregas.Ponto.De(Latitude, Longitude);
}

/// <summary>Situação, horários e valores de uma entrega, para as telas da equipe.</summary>
public sealed class EntregaResumo
{
    public long VendaId { get; init; }
    public StatusEntrega Status { get; init; }
    public string Destinatario { get; init; } = "";
    public string Telefone { get; init; } = "";
    public string Endereco { get; init; } = "";
    public string? Numero { get; init; }
    public string? Complemento { get; init; }
    public string? Bairro { get; init; }
    public string? Referencia { get; init; }
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public decimal? DistanciaKm { get; init; }
    public DateTime CriadaEm { get; init; }
    public DateTime PrometidaPara { get; init; }
    public DateTime? ProntaEm { get; init; }
    public DateTime? SaiuEm { get; init; }
    public DateTime? ConcluidaEm { get; init; }
    public long? EntregadorId { get; init; }
    public string? Entregador { get; init; }
    public int Itens { get; init; }
    public decimal Total { get; init; }
    public decimal Recebido { get; init; }
    public long? MeioPagamentoId { get; init; }
    public string? MeioPagamento { get; init; }
    public decimal? TrocoPara { get; init; }
    public decimal Repasse { get; init; }
    public int Tentativas { get; init; }
    public bool ComCodigo { get; init; }
    public string? Motivo { get; init; }
    public int? Avaliacao { get; init; }
    public string? Comentario { get; init; }

    public decimal Saldo => Total - Recebido;
    public string Local => $"{Endereco}{(Numero is null ? "" : $", {Numero}")}{(Complemento is null ? "" : $", {Complemento}")}";
}

public sealed class EntregaDetalhe
{
    public EntregaDados Dados { get; init; } = new();
    public EntregaResumo Resumo { get; init; } = new();
    public string Codigo { get; init; } = "";
    public Guid Token { get; init; }
}

public sealed class LojaMapa
{
    public string Nome { get; init; } = "";
    public string? Telefone { get; init; }
    public string? Cidade { get; init; }
    public string? Uf { get; init; }
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public Ponto? Ponto => Domain.Entregas.Ponto.De(Latitude, Longitude);
}

public sealed class EntregadorMapa
{
    public long Id { get; init; }
    public string Nome { get; init; } = "";
    public string? Telefone { get; init; }
    public Veiculo Veiculo { get; init; }
    public DateTime TurnoInicio { get; init; }
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public int? PrecisaoM { get; init; }
    public int? Velocidade { get; init; }
    public DateTime? RegistradaEm { get; init; }
    public int EmRota { get; init; }
    public int Entregues { get; init; }
    public int AAcertar { get; init; }
    public decimal? DistanciaKm { get; set; }
    public SituacaoEntregador Situacao { get; set; }
    public bool SemSinal { get; set; }
    public Ponto? Ponto => Domain.Entregas.Ponto.De(Latitude, Longitude);
}

public sealed record MapaEntregas(LojaMapa Loja, IReadOnlyList<FaixaEntrega> Faixas, IReadOnlyList<EntregaResumo> Entregas, IReadOnlyList<EntregadorMapa> Entregadores, DateTime GeradoEm);

public sealed class Destinatario
{
    public string Nome { get; init; } = "";
    public string? Cep { get; init; }
    public string? Endereco { get; init; }
    public string? Numero { get; init; }
    public string? Complemento { get; init; }
    public string? Bairro { get; init; }
    public string? Cidade { get; init; }
    public string? Uf { get; init; }
    public string? Referencia { get; init; }
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    /// <summary>Entregas já concluídas para este telefone.</summary>
    public int Pedidos { get; init; }
}

/// <summary>Ponto aproximado do CEP, normalmente o meio da rua. A pessoa ajusta no mapa.</summary>
public sealed record EnderecoCep(string Cep, string? Endereco, string? Bairro, string? Cidade, string? Uf, decimal? Latitude, decimal? Longitude);
public sealed record Cotacao(decimal? DistanciaKm, decimal? Taxa, int? Minutos, bool ForaDaArea);
public sealed record AreaEntrega(decimal? Latitude, decimal? Longitude, IReadOnlyList<FaixaEntrega> Faixas);

/// <summary>Consulta externa de CEP. Nulo quando não existe ou o serviço está fora do ar: o endereço pode ser digitado.</summary>
public interface IConsultaCep
{
    Task<EnderecoCep?> BuscarAsync(string cep, CancellationToken ct);
}

public sealed record FiltroEntrega(DateOnly De, DateOnly Ate, StatusEntrega? Status = null, long? EntregadorId = null, string? Busca = null);

public interface IEntregaRepository
{
    Task<LojaMapa> LojaAsync(CancellationToken ct);
    Task<IReadOnlyList<FaixaEntrega>> FaixasAsync(CancellationToken ct);
    Task SalvarAreaAsync(AreaEntrega area, CancellationToken ct);
    Task<IReadOnlyList<EntregaResumo>> EmAndamentoAsync(CancellationToken ct);
    Task<Pagina<EntregaResumo>> ListarAsync(FiltroEntrega filtro, Paginacao pagina, CancellationToken ct);
    Task<EntregaDetalhe?> ObterAsync(long vendaId, CancellationToken ct);
    Task<Destinatario?> DestinatarioAsync(string telefone, CancellationToken ct);
    Task<long?> ClientePorTelefoneAsync(string telefone, CancellationToken ct);
    Task<int?> CidadeAsync(string? nome, string? uf, CancellationToken ct);
    Task InserirAsync(long vendaId, EntregaDados d, decimal? distancia, string codigo, DateTime prometidaPara, CancellationToken ct);
    Task AlterarAsync(long vendaId, EntregaDados d, decimal? distancia, decimal taxa, CancellationToken ct);
    /// <summary>Trava a entrega. A venda deve ser travada antes, para que a ordem das travas seja sempre a mesma.</summary>
    Task<Entrega?> TravarAsync(long vendaId, CancellationToken ct);
    Task GravarAsync(Entrega e, CancellationToken ct);
}

public sealed record ObterMapaEntregas : IQuery<MapaEntregas>;
public sealed record ListarEntregas(FiltroEntrega Filtro, Paginacao Pagina) : IQuery<Pagina<EntregaResumo>>;
public sealed record ObterEntrega(long VendaId) : IQuery<EntregaDetalhe>;
public sealed record BuscarDestinatario(string Telefone) : IQuery<Destinatario?>;
public sealed record BuscarCep(string Cep) : IQuery<EnderecoCep?>;
public sealed record CotarEntrega(decimal Latitude, decimal Longitude) : IQuery<Cotacao>;
public sealed record ObterAreaEntrega : IQuery<AreaEntrega>;
public sealed record SalvarAreaEntrega(AreaEntrega Area) : ICommand<Nada>;

public sealed record CriarEntrega(EntregaDados Dados, Guid? ChaveIdempotencia = null) : ICommand<long>, IIdempotente;
public sealed record AlterarEntrega(long VendaId, EntregaDados Dados) : ICommand<Nada>;
public sealed record MarcarPronta(long VendaId, bool Pronta) : ICommand<Nada>;
/// <summary>Um entregador sai com um ou mais pedidos.</summary>
public sealed record DespacharEntregas(long EntregadorId, IReadOnlyList<long> VendaIds) : ICommand<Nada>;
public sealed record DesfazerSaida(long VendaId) : ICommand<Nada>;
public sealed record ConfirmarEntrega(long VendaId, string? Codigo = null) : ICommand<Nada>;
public sealed record RegistrarNaoEntregue(long VendaId, string Motivo) : ICommand<Nada>;
public sealed record ReenviarEntrega(long VendaId) : ICommand<Nada>;
public sealed record CancelarEntrega(long VendaId, string Motivo, bool DevolverEstoque) : ICommand<Nada>;

public sealed class EntregaDadosValidator : AbstractValidator<EntregaDados>
{
    public EntregaDadosValidator()
    {
        RuleFor(d => d.Destinatario).NotEmpty().WithMessage("Informe o nome do cliente.").MaximumLength(150);
        RuleFor(d => d.Telefone).Must(t => Documento.SoDigitos(t) is { Length: 10 or 11 }).WithMessage("Informe o telefone com DDD.");
        RuleFor(d => d.Endereco).NotEmpty().WithMessage("Informe o endereço.").MaximumLength(150);
        RuleFor(d => d.Cep).Must(c => Documento.SoDigitos(c)?.Length == 8).When(d => !string.IsNullOrWhiteSpace(d.Cep)).WithMessage("O CEP deve ter 8 dígitos.");
        RuleFor(d => d.Numero).MaximumLength(10);
        RuleFor(d => d.Complemento).MaximumLength(80);
        RuleFor(d => d.Bairro).MaximumLength(80);
        RuleFor(d => d.Cidade).MaximumLength(80);
        RuleFor(d => d.Uf).MaximumLength(2);
        RuleFor(d => d.Referencia).MaximumLength(200);
        RuleFor(d => d).Must(d => (d.Latitude is null) == (d.Longitude is null) && d.Ponto is not { Valido: false }).WithName("Latitude").WithMessage("A posição no mapa é inválida.");
        RuleFor(d => d.TaxaEntrega).InclusiveBetween(0, 9999).PrecisionScale(14, 2, true).When(d => d.TaxaEntrega is not null);
        RuleFor(d => d.TrocoPara).GreaterThan(0).PrecisionScale(14, 2, true).When(d => d.TrocoPara is not null);
    }
}

public sealed class CriarEntregaValidator : AbstractValidator<CriarEntrega> { public CriarEntregaValidator() => RuleFor(c => c.Dados).SetValidator(new EntregaDadosValidator()); }
public sealed class AlterarEntregaValidator : AbstractValidator<AlterarEntrega> { public AlterarEntregaValidator() => RuleFor(c => c.Dados).SetValidator(new EntregaDadosValidator()); }

public sealed class DespacharEntregasValidator : AbstractValidator<DespacharEntregas>
{
    public DespacharEntregasValidator()
    {
        RuleFor(c => c.EntregadorId).GreaterThan(0).WithMessage("Escolha o entregador.");
        RuleFor(c => c.VendaIds).NotEmpty().WithMessage("Marque ao menos um pedido.");
    }
}

public sealed class RegistrarNaoEntregueValidator : AbstractValidator<RegistrarNaoEntregue>
{
    public RegistrarNaoEntregueValidator() => RuleFor(c => c.Motivo).NotEmpty().WithMessage("Informe o motivo.").MaximumLength(200);
}

public sealed class CancelarEntregaValidator : AbstractValidator<CancelarEntrega>
{
    public CancelarEntregaValidator() => RuleFor(c => c.Motivo).NotEmpty().WithMessage("Informe o motivo.").MaximumLength(200);
}

public sealed class SalvarAreaEntregaValidator : AbstractValidator<SalvarAreaEntrega>
{
    public SalvarAreaEntregaValidator()
    {
        RuleFor(c => c.Area).Must(a => Ponto.De(a.Latitude, a.Longitude) is { Valido: true }).WithName("Latitude").WithMessage("Marque a posição da loja no mapa.");
        RuleFor(c => c.Area.Faixas).Must(f => f.Select(x => x.AteKm).Distinct().Count() == f.Count).WithName("Faixas").WithMessage("Há duas faixas com a mesma distância.");
        RuleForEach(c => c.Area.Faixas).ChildRules(f =>
        {
            f.RuleFor(x => x.AteKm).InclusiveBetween(0.1m, 200).PrecisionScale(5, 1, true).WithName("Distância").WithMessage("A distância da faixa deve ficar entre 0,1 e 200 km.");
            f.RuleFor(x => x.Taxa).InclusiveBetween(0, 9999).PrecisionScale(14, 2, true).WithName("Taxa");
            f.RuleFor(x => x.Minutos).InclusiveBetween(5, 300).WithName("Prazo").WithMessage("O prazo da faixa deve ficar entre 5 e 300 minutos.");
        });
    }
}

public sealed class EntregaHandlers(IEntregaRepository entregas, IEntregadorRepository entregadores, IVendaRepository vendas, ICaixaRepository caixas, IPessoaRepository pessoas,
    EstoqueServico estoque, IConsultaCep ceps, IUsuarioAtual usuario, IRelogio relogio) :
    IRequestHandler<ObterMapaEntregas, Resultado<MapaEntregas>>,
    IRequestHandler<ListarEntregas, Resultado<Pagina<EntregaResumo>>>,
    IRequestHandler<ObterEntrega, Resultado<EntregaDetalhe>>,
    IRequestHandler<BuscarDestinatario, Resultado<Destinatario?>>,
    IRequestHandler<BuscarCep, Resultado<EnderecoCep?>>,
    IRequestHandler<CotarEntrega, Resultado<Cotacao>>,
    IRequestHandler<ObterAreaEntrega, Resultado<AreaEntrega>>,
    IRequestHandler<SalvarAreaEntrega, Resultado<Nada>>,
    IRequestHandler<CriarEntrega, Resultado<long>>,
    IRequestHandler<AlterarEntrega, Resultado<Nada>>,
    IRequestHandler<MarcarPronta, Resultado<Nada>>,
    IRequestHandler<DespacharEntregas, Resultado<Nada>>,
    IRequestHandler<DesfazerSaida, Resultado<Nada>>,
    IRequestHandler<ConfirmarEntrega, Resultado<Nada>>,
    IRequestHandler<RegistrarNaoEntregue, Resultado<Nada>>,
    IRequestHandler<ReenviarEntrega, Resultado<Nada>>,
    IRequestHandler<CancelarEntrega, Resultado<Nada>>
{
    private const int MinutosPadrao = 60;

    private DateTime Agora => relogio.Agora.UtcDateTime;

    public async Task<Resultado<MapaEntregas>> Handle(ObterMapaEntregas q, CancellationToken ct)
    {
        var loja = await entregas.LojaAsync(ct);
        var emTurno = await entregadores.EmTurnoAsync(ct);
        foreach (var e in emTurno)
        {
            e.DistanciaKm = e.Ponto is { } aqui && loja.Ponto is { } casa ? casa.DistanciaKm(aqui) : null;
            e.Situacao = Rastreamento.Situacao(e.EmRota, e.DistanciaKm);
            e.SemSinal = Rastreamento.SemSinal(e.RegistradaEm, Agora);
        }
        return new MapaEntregas(loja, await entregas.FaixasAsync(ct), await entregas.EmAndamentoAsync(ct), emTurno, Agora);
    }

    public async Task<Resultado<Pagina<EntregaResumo>>> Handle(ListarEntregas q, CancellationToken ct) => await entregas.ListarAsync(q.Filtro, q.Pagina, ct);
    public async Task<Resultado<EntregaDetalhe>> Handle(ObterEntrega q, CancellationToken ct) => await entregas.ObterAsync(q.VendaId, ct) is { } e ? e : Erro.NaoEncontrado("Entrega");

    public async Task<Resultado<Destinatario?>> Handle(BuscarDestinatario q, CancellationToken ct) =>
        Documento.SoDigitos(q.Telefone) is { Length: 10 or 11 } telefone ? await entregas.DestinatarioAsync(telefone, ct) : (Destinatario?)null;

    public async Task<Resultado<EnderecoCep?>> Handle(BuscarCep q, CancellationToken ct) =>
        Documento.SoDigitos(q.Cep) is { Length: 8 } cep ? await ceps.BuscarAsync(cep, ct) : (EnderecoCep?)null;

    public async Task<Resultado<Cotacao>> Handle(CotarEntrega q, CancellationToken ct) => await CotarAsync(new Ponto(q.Latitude, q.Longitude), ct);

    public async Task<Resultado<AreaEntrega>> Handle(ObterAreaEntrega q, CancellationToken ct)
    {
        var loja = await entregas.LojaAsync(ct);
        return new AreaEntrega(loja.Latitude, loja.Longitude, await entregas.FaixasAsync(ct));
    }

    public async Task<Resultado<Nada>> Handle(SalvarAreaEntrega c, CancellationToken ct)
    {
        await entregas.SalvarAreaAsync(c.Area, ct);
        return Nada.Valor;
    }

    /// <summary>RF_F22. Abre uma venda sem mesa. Os itens entram pelo mesmo cardápio do salão.</summary>
    public async Task<Resultado<long>> Handle(CriarEntrega c, CancellationToken ct)
    {
        if (await caixas.AbertoAsync(exclusivo: false, ct) is not { } caixa) return CaixaHandlers.SemCaixa;
        var cotacao = await CotarAsync(c.Dados.Ponto, ct);
        var taxa = Taxa(c.Dados, cotacao);
        if (!taxa.Sucesso) return taxa.Erro!;
        var vendaId = await vendas.AbrirEntregaAsync(caixa.Id, taxa.Valor, await ClienteAsync(c.Dados, ct), ct);
        await entregas.InserirAsync(vendaId, c.Dados, cotacao.DistanciaKm, RandomNumberGenerator.GetInt32(10_000).ToString("0000", null), Agora.AddMinutes(cotacao.Minutos ?? MinutosPadrao), ct);
        return vendaId;
    }

    public async Task<Resultado<Nada>> Handle(AlterarEntrega c, CancellationToken ct)
    {
        if (!(await vendas.TravarAsync([c.VendaId], ct)).TryGetValue(c.VendaId, out var venda) || venda.Canal != CanalVenda.ENTREGA) return Erro.NaoEncontrado("Entrega");
        if (venda.ExigirAlteravel() is { } erro) return erro;
        var cotacao = await CotarAsync(c.Dados.Ponto, ct);
        var taxa = Taxa(c.Dados, cotacao);
        if (!taxa.Sucesso) return taxa.Erro!;
        if (venda.Total - venda.TaxaEntrega + taxa.Valor < venda.Recebido)
            return Erro.Regra("abaixo_do_recebido", $"O total ficaria abaixo do valor já recebido (R$ {venda.Recebido:N2}).");
        await entregas.AlterarAsync(c.VendaId, c.Dados, cotacao.DistanciaKm, taxa.Valor, ct);
        return Nada.Valor;
    }

    public Task<Resultado<Nada>> Handle(MarcarPronta c, CancellationToken ct) => MudarAsync(c.VendaId, (e, v) => c.Pronta && v.Itens.All(i => i.Cancelado) ? SemItens : e.MarcarPronta(c.Pronta, Agora), ct);
    public Task<Resultado<Nada>> Handle(DesfazerSaida c, CancellationToken ct) => MudarAsync(c.VendaId, (e, _) => e.DesfazerSaida(), ct);
    public Task<Resultado<Nada>> Handle(RegistrarNaoEntregue c, CancellationToken ct) => MudarAsync(c.VendaId, (e, _) => e.Falhar(c.Motivo.Trim(), Agora), ct);
    public Task<Resultado<Nada>> Handle(ReenviarEntrega c, CancellationToken ct) => MudarAsync(c.VendaId, (e, _) => e.Reenviar(), ct);

    /// <summary>RF_F23.</summary>
    public async Task<Resultado<Nada>> Handle(DespacharEntregas c, CancellationToken ct)
    {
        if (await entregadores.ObterAsync(c.EntregadorId, ct) is not { Ativo: true } entregador) return Erro.NaoEncontrado("Entregador");
        if (await entregadores.TurnoAbertoAsync(c.EntregadorId, ct) is null) return Erro.Regra("fora_do_turno", $"{entregador.Nome} não está em turno. Inicie o turno antes da saída.");
        foreach (var id in c.VendaIds.Distinct().Order())
        {
            var r = await MudarAsync(id, (e, v) => v.Itens.All(i => i.Cancelado) ? SemItens : e.Despachar(c.EntregadorId, entregador.ValorEntrega, Agora), ct);
            if (!r.Sucesso) return r.Erro! with { Mensagem = $"Pedido {id}: {r.Erro.Mensagem}" };
        }
        return Nada.Valor;
    }

    /// <summary>RF_F24. Pedido já pago encerra a venda; o que o entregador recebeu na porta entra no acerto.</summary>
    public Task<Resultado<Nada>> Handle(ConfirmarEntrega c, CancellationToken ct) => MudarAsync(c.VendaId, (e, _) => e.Entregar(c.Codigo, Agora), ct,
        venda => venda.Saldo == 0 ? vendas.EncerrarAsync(venda.Id, StatusVenda.FECHADA, venda.Total, ct) : Task.CompletedTask);

    public async Task<Resultado<Nada>> Handle(CancelarEntrega c, CancellationToken ct)
    {
        if (!(await vendas.TravarAsync([c.VendaId], ct)).TryGetValue(c.VendaId, out var venda)) return Erro.NaoEncontrado("Entrega");
        if (venda.Recebido > 0) return Erro.Regra("venda_com_pagamento", $"O pedido tem R$ {venda.Recebido:N2} já recebidos e não pode ser cancelado.");
        var r = await MudarAsync(c.VendaId, (e, _) => e.Cancelar(c.Motivo.Trim(), Agora), ct);
        if (!r.Sucesso) return r;
        foreach (var item in venda.Itens.Where(i => c.DevolverEstoque && !i.Cancelado))
        {
            var estorno = await estoque.EstornarItemAsync(item.Id, 1, "Entrega cancelada", ct);
            if (!estorno.Sucesso) return estorno;
        }
        await vendas.EncerrarAsync(c.VendaId, StatusVenda.CANCELADA, venda.Total, ct);
        return Nada.Valor;
    }

    private static readonly Erro SemItens = Erro.Regra("pedido_vazio", "O pedido ainda não tem itens.");

    private async Task<Resultado<Nada>> MudarAsync(long vendaId, Func<Entrega, Domain.Vendas.Venda, Resultado<Nada>> mudanca, CancellationToken ct, Func<Domain.Vendas.Venda, Task>? depois = null)
    {
        if (!(await vendas.TravarAsync([vendaId], ct)).TryGetValue(vendaId, out var venda) || await entregas.TravarAsync(vendaId, ct) is not { } entrega) return Erro.NaoEncontrado("Entrega");
        // O entregador só mexe no que está com ele; para os outros pedidos, é como se não existissem.
        if (usuario.Nivel == NivelAcesso.ENTREGADOR && entrega.EntregadorId != await entregadores.DoUsuarioAsync(usuario.Id, ct)) return Erro.NaoEncontrado("Entrega");
        var r = mudanca(entrega, venda);
        if (!r.Sucesso) return r;
        await entregas.GravarAsync(entrega, ct);
        if (depois is not null) await depois(venda);
        return Nada.Valor;
    }

    private async Task<Cotacao> CotarAsync(Ponto? destino, CancellationToken ct)
    {
        if (destino is not { } d || (await entregas.LojaAsync(ct)).Ponto is not { } loja) return new Cotacao(null, null, null, false);
        var km = loja.DistanciaKm(d);
        var faixas = await entregas.FaixasAsync(ct);
        var faixa = FaixaEntrega.Para(faixas, km);
        return new Cotacao(km, faixa?.Taxa, faixa?.Minutos, faixas.Count > 0 && faixa is null);
    }

    private static Resultado<decimal> Taxa(EntregaDados d, Cotacao cotacao) => d.TaxaEntrega is { } informada ? informada
        : cotacao.ForaDaArea ? Erro.Regra("fora_da_area", $"O endereço fica a {cotacao.DistanciaKm:0.0} km, fora da área de entrega. Para atender assim mesmo, informe a taxa.")
        : cotacao.Taxa ?? 0;

    /// <summary>O telefone identifica o cliente. Quem pede pela primeira vez já fica cadastrado.</summary>
    private async Task<long> ClienteAsync(EntregaDados d, CancellationToken ct)
    {
        var telefone = Documento.SoDigitos(d.Telefone)!;
        if (await entregas.ClientePorTelefoneAsync(telefone, ct) is { } existente) return existente;
        var id = await pessoas.SalvarPessoaAsync(null, new PessoaDados
        {
            Nome = d.Destinatario, Endereco = d.Endereco, Numero = d.Numero, Complemento = d.Complemento, Bairro = d.Bairro, Cep = d.Cep,
            CidadeId = await entregas.CidadeAsync(d.Cidade, d.Uf, ct), Telefones = [new TelefoneDto { Ddd = telefone[..2], Numero = telefone[2..] }]
        }, ct);
        await pessoas.SalvarParceiroAsync(Papel.CLIENTE, id, null, ct);
        return id;
    }
}
