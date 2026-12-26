using System.Security.Cryptography;
using System.Text;
using CashFood.Application.Cadastros;
using CashFood.Application.Caixas;
using CashFood.Application.Financeiro;
using CashFood.Application.Seguranca;
using CashFood.Application.Vendas;
using CashFood.Domain.Entregas;
using CashFood.Domain.Financeiro;

namespace CashFood.Application.Entregas;

public sealed class EntregadorDto
{
    public long Id { get; init; }
    public long UsuarioId { get; init; }
    public string Nome { get; init; } = "";
    public string? Telefone { get; init; }
    public Veiculo Veiculo { get; init; }
    public string? Placa { get; init; }
    public decimal ValorEntrega { get; init; }
    public string Login { get; init; } = "";
    public bool Ativo { get; init; }
    public DateTime? TurnoInicio { get; init; }
    public int EmRota { get; init; }
    public int AAcertar { get; init; }
    /// <summary>Usa um aplicativo de localização além da tela do celular.</summary>
    public bool Rastreador { get; init; }
    /// <summary>Quando leu o aviso sobre a localização. Antes disso, nenhuma posição é aceita.</summary>
    public DateTime? AvisoEm { get; init; }
}

public sealed class Turno
{
    public long Id { get; init; }
    public DateTime Inicio { get; init; }
}

/// <summary>Leitura do GPS. <paramref name="Velocidade"/> em km/h.</summary>
public sealed record LeituraGps(decimal Latitude, decimal Longitude, int PrecisaoM, int? Velocidade, DateTime RegistradaEm);

/// <summary>Uma entrega concluída que ainda não foi acertada com a loja.</summary>
public sealed class EntregaAAcertar
{
    public long VendaId { get; init; }
    public string Destinatario { get; init; } = "";
    public DateTime ConcluidaEm { get; init; }
    public decimal Total { get; init; }
    public decimal Recebido { get; init; }
    public decimal Repasse { get; init; }
    public long? MeioPagamentoId { get; init; }
    public decimal Saldo => Total - Recebido;
}

public sealed record AcertoPendente(EntregadorDto Entregador, IReadOnlyList<EntregaAAcertar> Entregas);

/// <summary>O que o celular do entregador mostra. Não traz o código: quem informa é o cliente.</summary>
public sealed record PainelEntregador(string Nome, string Loja, string? TelefoneLoja, decimal? LojaLatitude, decimal? LojaLongitude, DateTime? TurnoInicio, bool Rastreador, bool AvisoLido,
    IReadOnlyList<EntregaResumo> Entregas, int EntreguesNoTurno, decimal RepasseNoTurno);

public sealed class RastreioLinha
{
    public long VendaId { get; init; }
    public StatusEntrega Status { get; init; }
    public string Loja { get; init; } = "";
    public string? TelefoneLoja { get; init; }
    public decimal? LojaLatitude { get; init; }
    public decimal? LojaLongitude { get; init; }
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public DateTime PrometidaPara { get; init; }
    public DateTime? ConcluidaEm { get; init; }
    public string Codigo { get; init; } = "";
    public string? Entregador { get; init; }
    public decimal? EntregadorLatitude { get; init; }
    public decimal? EntregadorLongitude { get; init; }
    public DateTime? RegistradaEm { get; init; }
    public int? Avaliacao { get; init; }
}

/// <summary>Página pública do pedido. A posição do entregador só aparece enquanto o pedido está com ele.</summary>
public sealed record Rastreio(long Pedido, StatusEntrega Status, string Loja, string? TelefoneLoja, decimal? LojaLatitude, decimal? LojaLongitude, decimal? Latitude, decimal? Longitude,
    DateTime PrometidaPara, DateTime? ConcluidaEm, string? Codigo, string? Entregador, decimal? EntregadorLatitude, decimal? EntregadorLongitude, bool SemSinal, int? Avaliacao);

public interface IEntregadorRepository
{
    Task<IReadOnlyList<EntregadorDto>> ListarAsync(CancellationToken ct);
    Task<EntregadorDto?> ObterAsync(long id, CancellationToken ct);
    Task<long?> DoUsuarioAsync(long usuarioId, CancellationToken ct);
    Task InserirAsync(long pessoaId, long usuarioId, SalvarEntregador c, CancellationToken ct);
    Task AtualizarAsync(long pessoaId, string? senhaHash, SalvarEntregador c, CancellationToken ct);
    Task<IReadOnlyList<EntregadorMapa>> EmTurnoAsync(CancellationToken ct);
    Task<Turno?> TurnoAbertoAsync(long entregadorId, CancellationToken ct);
    Task IniciarTurnoAsync(long entregadorId, CancellationToken ct);
    Task EncerrarTurnoAsync(long entregadorId, CancellationToken ct);
    Task GravarPosicaoAsync(long turnoId, LeituraGps leitura, CancellationToken ct);
    Task ConfirmarAvisoAsync(long entregadorId, CancellationToken ct);
    Task GravarRastreadorAsync(long entregadorId, string? hash, CancellationToken ct);
    Task<string?> RastreadorAsync(long entregadorId, CancellationToken ct);
    Task<IReadOnlyList<EntregaResumo>> EmRotaAsync(long entregadorId, CancellationToken ct);
    Task<(int Entregues, decimal Repasse)> DesdeAsync(long entregadorId, DateTime inicio, CancellationToken ct);
    /// <summary>Trava as entregas listadas quando dentro de uma transação de acerto.</summary>
    Task<IReadOnlyList<EntregaAAcertar>> AAcertarAsync(long entregadorId, CancellationToken ct);
    Task AcertarAsync(long entregadorId, long caixaId, long[] vendaIds, decimal recebido, decimal repasse, decimal adicional, long? tituloId, CancellationToken ct);
    Task<RastreioLinha?> RastreioAsync(Guid token, CancellationToken ct);
    Task<bool> AvaliarAsync(Guid token, int nota, string? comentario, CancellationToken ct);
    /// <summary>Encerra turnos esquecidos abertos e apaga a posição de quem já saiu.</summary>
    Task<int> EncerrarEsquecidosAsync(int horasDeTurno, CancellationToken ct);
}

public sealed record ListarEntregadores : IQuery<IReadOnlyList<EntregadorDto>>;
/// <summary>Cadastro com login próprio. Na alteração, senha vazia mantém a atual.</summary>
public sealed record SalvarEntregador(long? Id, string Nome, string Telefone, Veiculo Veiculo, string? Placa, decimal ValorEntrega, string Login, string? Senha, bool Ativo = true) : ICommand<long>
{
    public override string ToString() => $"SalvarEntregador {{ Id = {Id}, Login = {Login} }}";
}
/// <summary>O entregador leu o que é feito com a localização dele (LGPD, art. 9º). É ciência, não consentimento.</summary>
public sealed record ConfirmarAvisoLocalizacao : ICommand<Nada>;
public sealed record IniciarTurno(long? EntregadorId = null) : ICommand<Nada>;
public sealed record EncerrarTurno(long? EntregadorId = null) : ICommand<Nada>;
public sealed record ObterPainelEntregador : IQuery<PainelEntregador>;
/// <summary>Devolve se o turno está aberto: fora dele, o celular para de enviar.</summary>
public sealed record RegistrarPosicoes(IReadOnlyList<LeituraGps> Leituras) : ICommand<bool>;
/// <summary>Posição enviada pelo aplicativo OwnTracks, com a chave do entregador no lugar do login.</summary>
public sealed record RegistrarRastreador(long EntregadorId, string Chave, LeituraGps? Leitura) : ICommand<bool>;
/// <summary>Nova chave do aplicativo de localização. A anterior deixa de valer; só esta resposta mostra a chave.</summary>
public sealed record GerarRastreador(long? EntregadorId = null) : ICommand<ChaveRastreador>;
public sealed record ChaveRastreador(long EntregadorId, string Chave);
public sealed record ObterAcerto(long EntregadorId) : IQuery<AcertoPendente>;
public sealed record PagamentoAcerto(long VendaId, long MeioPagamentoId);
/// <summary>
/// Registra o que o entregador recebeu na porta, fecha as vendas e gera o repasse:
/// pago agora em dinheiro do caixa, ou lançado em contas a pagar para <paramref name="Vencimento"/>.
/// </summary>
public sealed record FecharAcerto(long EntregadorId, IReadOnlyList<long> VendaIds, IReadOnlyList<PagamentoAcerto> Pagamentos, decimal Adicional = 0, bool PagarDoCaixa = true,
    DateOnly? Vencimento = null, long? MeioRepasseId = null, Guid? ChaveIdempotencia = null) : ICommand<AcertoFeito>, IIdempotente;
public sealed record AcertoFeito(int Entregas, decimal Recebido, decimal Repasse);
public sealed record ObterRastreio(Guid Token) : IQuery<Rastreio>;
public sealed record AvaliarEntrega(Guid Token, int Nota, string? Comentario = null) : ICommand<Nada>;

public sealed class SalvarEntregadorValidator : AbstractValidator<SalvarEntregador>
{
    public SalvarEntregadorValidator()
    {
        RuleFor(c => c.Nome).NotEmpty().Length(2, 150);
        RuleFor(c => c.Telefone).Must(t => Documento.SoDigitos(t) is { Length: 10 or 11 }).WithMessage("Informe o telefone com DDD.");
        RuleFor(c => c.Veiculo).IsInEnum();
        RuleFor(c => c.Placa).MaximumLength(8);
        RuleFor(c => c.ValorEntrega).InclusiveBetween(0, 999).PrecisionScale(14, 2, true).WithName("Valor por entrega");
        RuleFor(c => c.Login).NotEmpty().Length(3, 50).Matches("^[a-zA-Z0-9._-]+$").WithMessage("Use só letras, números, ponto, hífen e sublinhado no login.");
        RuleFor(c => c.Senha).NotEmpty().When(c => c.Id is null);
        RuleFor(c => c.Senha).Length(8, 200).When(c => !string.IsNullOrEmpty(c.Senha));
    }
}

public sealed class RegistrarPosicoesValidator : AbstractValidator<RegistrarPosicoes>
{
    public RegistrarPosicoesValidator() => RuleFor(c => c.Leituras).NotNull().Must(l => l is { Count: <= 500 }).WithMessage("Envie até 500 leituras por vez.");
}

public sealed class FecharAcertoValidator : AbstractValidator<FecharAcerto>
{
    public FecharAcertoValidator()
    {
        RuleFor(c => c.VendaIds).NotEmpty().WithMessage("Não há entregas para acertar.");
        RuleFor(c => c.Pagamentos).NotNull();
        RuleFor(c => c.Adicional).InclusiveBetween(0, 99999).PrecisionScale(14, 2, true);
        RuleFor(c => c.Vencimento).NotNull().When(c => !c.PagarDoCaixa).WithMessage("Informe quando o repasse será pago.");
        RuleFor(c => c.MeioRepasseId).NotNull().When(c => !c.PagarDoCaixa).WithMessage("Informe como o repasse será pago.");
    }
}

public sealed class AvaliarEntregaValidator : AbstractValidator<AvaliarEntrega>
{
    public AvaliarEntregaValidator()
    {
        RuleFor(c => c.Nota).InclusiveBetween(1, 5).WithMessage("Escolha uma nota de 1 a 5.");
        RuleFor(c => c.Comentario).MaximumLength(300);
    }
}

public sealed class EntregadorHandlers(IEntregadorRepository entregadores, IEntregaRepository entregas, IPessoaRepository pessoas, IUsuarioRepository usuarios, ISenhaServico senhas,
    IVendaRepository vendas, ICaixaRepository caixas, ITituloRepository titulos, IUsuarioAtual usuario, IRelogio relogio) :
    IRequestHandler<ListarEntregadores, Resultado<IReadOnlyList<EntregadorDto>>>,
    IRequestHandler<SalvarEntregador, Resultado<long>>,
    IRequestHandler<ConfirmarAvisoLocalizacao, Resultado<Nada>>,
    IRequestHandler<IniciarTurno, Resultado<Nada>>,
    IRequestHandler<EncerrarTurno, Resultado<Nada>>,
    IRequestHandler<ObterPainelEntregador, Resultado<PainelEntregador>>,
    IRequestHandler<RegistrarPosicoes, Resultado<bool>>,
    IRequestHandler<RegistrarRastreador, Resultado<bool>>,
    IRequestHandler<GerarRastreador, Resultado<ChaveRastreador>>,
    IRequestHandler<ObterAcerto, Resultado<AcertoPendente>>,
    IRequestHandler<FecharAcerto, Resultado<AcertoFeito>>,
    IRequestHandler<ObterRastreio, Resultado<Rastreio>>,
    IRequestHandler<AvaliarEntrega, Resultado<Nada>>
{
    private static readonly TimeSpan ValidadeDoRastreio = TimeSpan.FromHours(24);
    private static readonly Erro Desconhecido = Erro.NaoEncontrado("Entregador");

    private DateTime Agora => relogio.Agora.UtcDateTime;

    public async Task<Resultado<IReadOnlyList<EntregadorDto>>> Handle(ListarEntregadores q, CancellationToken ct) => Resultado.De(await entregadores.ListarAsync(ct));

    public async Task<Resultado<long>> Handle(SalvarEntregador c, CancellationToken ct)
    {
        var atual = c.Id is { } id ? await entregadores.ObterAsync(id, ct) : null;
        if (c.Id is not null && atual is null) return Desconhecido;
        if (await usuarios.LoginEmUsoAsync(c.Login, atual?.UsuarioId, ct)) return Erro.Conflito("login_em_uso", "Este login já está em uso.");
        if (!c.Ativo && atual?.TurnoInicio is not null) return Erro.Regra("em_turno", "Encerre o turno antes de inativar.");
        var hash = string.IsNullOrEmpty(c.Senha) ? null : senhas.Gerar(c.Senha);
        if (atual is not null)
        {
            await entregadores.AtualizarAsync(atual.Id, hash, c, ct);
            return atual.Id;
        }
        var telefone = Documento.SoDigitos(c.Telefone)!;
        var pessoaId = await pessoas.SalvarPessoaAsync(null, new PessoaDados { Nome = c.Nome, Telefones = [new TelefoneDto { Ddd = telefone[..2], Numero = telefone[2..] }] }, ct);
        await entregadores.InserirAsync(pessoaId, await usuarios.InserirAsync(c.Login, hash!, NivelAcesso.ENTREGADOR, null, ct), c, ct);
        return pessoaId;
    }

    public async Task<Resultado<Nada>> Handle(ConfirmarAvisoLocalizacao c, CancellationToken ct)
    {
        if (await QuemAsync(null, ct) is not { } e) return Desconhecido;
        await entregadores.ConfirmarAvisoAsync(e.Id, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(IniciarTurno c, CancellationToken ct)
    {
        if (await QuemAsync(c.EntregadorId, ct) is not { Ativo: true } e) return Desconhecido;
        if (e.AvisoEm is null && usuario.Nivel == NivelAcesso.ENTREGADOR) return Erro.Regra("aviso_pendente", "Leia o aviso sobre a localização antes de iniciar o turno.");
        if (e.TurnoInicio is null) await entregadores.IniciarTurnoAsync(e.Id, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(EncerrarTurno c, CancellationToken ct)
    {
        if (await QuemAsync(c.EntregadorId, ct) is not { } e) return Desconhecido;
        if (e.EmRota > 0) return Erro.Regra("entregas_em_rota", $"Há {e.EmRota} entrega(s) em rota. Conclua antes de encerrar o turno.");
        await entregadores.EncerrarTurnoAsync(e.Id, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<PainelEntregador>> Handle(ObterPainelEntregador q, CancellationToken ct)
    {
        if (await QuemAsync(null, ct) is not { } e) return Desconhecido;
        var loja = await entregas.LojaAsync(ct);
        var (entregues, repasse) = e.TurnoInicio is { } inicio ? await entregadores.DesdeAsync(e.Id, inicio, ct) : (0, 0);
        return new PainelEntregador(e.Nome, loja.Nome, loja.Telefone, loja.Latitude, loja.Longitude, e.TurnoInicio, e.Rastreador, e.AvisoEm is not null, await entregadores.EmRotaAsync(e.Id, ct), entregues, repasse);
    }

    public async Task<Resultado<bool>> Handle(RegistrarPosicoes c, CancellationToken ct) =>
        await entregadores.DoUsuarioAsync(usuario.Id, ct) is { } id ? await GravarAsync(id, c.Leituras, ct) : Desconhecido;

    public async Task<Resultado<bool>> Handle(RegistrarRastreador c, CancellationToken ct)
    {
        var hash = await entregadores.RastreadorAsync(c.EntregadorId, ct);
        if (hash is null || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(hash), Encoding.ASCII.GetBytes(Hash(c.Chave))))
            return new Erro("credenciais_invalidas", "Chave do rastreador inválida.", TipoErro.NaoAutorizado);
        return c.Leitura is { } leitura && await GravarAsync(c.EntregadorId, [leitura], ct);
    }

    public async Task<Resultado<ChaveRastreador>> Handle(GerarRastreador c, CancellationToken ct)
    {
        if (await QuemAsync(c.EntregadorId, ct) is not { Ativo: true } e) return Desconhecido;
        var chave = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        await entregadores.GravarRastreadorAsync(e.Id, Hash(chave), ct);
        return new ChaveRastreador(e.Id, chave);
    }

    public async Task<Resultado<AcertoPendente>> Handle(ObterAcerto q, CancellationToken ct) =>
        await entregadores.ObterAsync(q.EntregadorId, ct) is { } e ? new AcertoPendente(e, await entregadores.AAcertarAsync(e.Id, ct)) : Desconhecido;

    public async Task<Resultado<AcertoFeito>> Handle(FecharAcerto c, CancellationToken ct)
    {
        if (await caixas.AbertoAsync(exclusivo: true, ct) is not { } caixa) return CaixaHandlers.SemCaixa;
        if (await entregadores.ObterAsync(c.EntregadorId, ct) is not { } entregador) return Desconhecido;
        var ids = c.VendaIds.Distinct().Order().ToArray();
        var travadas = await vendas.TravarAsync(ids, ct);
        var pendentes = (await entregadores.AAcertarAsync(entregador.Id, ct)).ToDictionary(e => e.VendaId);
        if (ids.Any(id => !pendentes.ContainsKey(id))) return Erro.Conflito("acerto_mudou", "Uma das entregas já foi acertada. Confira a lista de novo.");

        decimal recebido = 0;
        foreach (var id in ids)
        {
            var venda = travadas[id];
            // Já fechada: o cliente pagou antes ou o caixa recebeu direto.
            if (venda.Status != StatusVenda.ABERTA) continue;
            if (venda.Saldo > 0)
            {
                if (c.Pagamentos.FirstOrDefault(p => p.VendaId == id) is not { } pagamento) return Erro.Regra("falta_pagamento", $"Informe como o pedido {id} foi pago.");
                if (await titulos.MeioAsync(pagamento.MeioPagamentoId, ct) is not { } meio) return Erro.NaoEncontrado("Forma de pagamento");
                var gerados = Titulo.DeVenda(meio, venda.Saldo, 1, relogio.Hoje, meio.Descricao, $"Venda {id}", caixa.Id, id);
                if (!gerados.Sucesso) return gerados.Erro!;
                foreach (var titulo in gerados.Valor) await titulos.InserirAsync(titulo, ct);
                recebido += venda.Saldo;
            }
            await vendas.EncerrarAsync(id, StatusVenda.FECHADA, venda.Total, ct);
        }

        var repasse = ids.Sum(id => pendentes[id].Repasse);
        long? tituloId = null;
        if (repasse + c.Adicional is > 0 and var devido)
        {
            var pago = await PagarAsync(entregador, devido, $"Repasse de {ids.Length} entrega(s)", c, caixa, ct);
            if (!pago.Sucesso) return pago.Erro!;
            tituloId = pago.Valor;
        }
        await entregadores.AcertarAsync(entregador.Id, caixa.Id, ids, recebido, repasse, c.Adicional, tituloId, ct);
        return new AcertoFeito(ids.Length, recebido, repasse + c.Adicional);
    }

    private async Task<Resultado<long>> PagarAsync(EntregadorDto entregador, decimal valor, string descricao, FecharAcerto c, CaixaAberto caixa, CancellationToken ct)
    {
        if (!c.PagarDoCaixa)
        {
            if (await titulos.MeioAsync(c.MeioRepasseId!.Value, ct) is not { } meio) return Erro.NaoEncontrado("Forma de pagamento");
            var hoje = relogio.Hoje;
            if (c.Vencimento < hoje) return Erro.Regra("data_invalida", "O vencimento do repasse já passou.");
            var titulo = Titulo.Lancar(TipoTitulo.PAGAR, entregador.Nome, descricao, null, hoje, c.Vencimento!.Value, valor, 0, 0, meio);
            return titulo.Sucesso ? await titulos.InserirAsync(titulo.Valor, ct) : titulo.Erro!;
        }
        if (await caixas.ContaCaixaAsync(ct) is not { } conta) return Erro.Regra("sem_conta_caixa", "Não há meio de pagamento em dinheiro ativo.");
        var resumo = await caixas.ObterAsync(caixa.Id, ct);
        if (valor > resumo!.DinheiroEsperado)
            return Erro.Regra("saldo_insuficiente", $"O repasse é de R$ {valor:N2} e o caixa tem R$ {resumo.DinheiroEsperado:N2} em dinheiro. Lance o repasse em contas a pagar.");
        var motivo = $"{descricao}, {entregador.Nome}";
        var id = await titulos.InserirAsync(Titulo.DeCaixa(TipoMovimentoCaixa.SANGRIA, valor, motivo, relogio.Hoje, conta.MeioDinheiroId, caixa.ContaCorrenteId, caixa.Id), ct);
        await caixas.RegistrarMovimentoAsync(caixa.Id, TipoMovimentoCaixa.SANGRIA, valor, motivo, id, ct);
        return id;
    }

    public async Task<Resultado<Rastreio>> Handle(ObterRastreio q, CancellationToken ct)
    {
        if (await entregadores.RastreioAsync(q.Token, ct) is not { } r || r.ConcluidaEm?.ToUniversalTime() + ValidadeDoRastreio < Agora) return Erro.NaoEncontrado("Pedido");
        var emRota = r.Status == StatusEntrega.EM_ROTA;
        return new Rastreio(r.VendaId, r.Status, r.Loja, r.TelefoneLoja, r.LojaLatitude, r.LojaLongitude, r.Latitude, r.Longitude, r.PrometidaPara, r.ConcluidaEm,
            r.ConcluidaEm is null ? r.Codigo : null, r.Entregador?.Split(' ')[0], emRota ? r.EntregadorLatitude : null, emRota ? r.EntregadorLongitude : null,
            emRota && Rastreamento.SemSinal(r.RegistradaEm?.ToUniversalTime(), Agora), r.Avaliacao);
    }

    public async Task<Resultado<Nada>> Handle(AvaliarEntrega c, CancellationToken ct) => await entregadores.AvaliarAsync(c.Token, c.Nota, c.Comentario, ct)
        ? Nada.Valor : Erro.Regra("avaliacao_indisponivel", "Este pedido não pode ser avaliado agora.");

    /// <summary>A equipe informa o entregador; o próprio entregador é reconhecido pelo login, e nunca age por outro.</summary>
    private async Task<EntregadorDto?> QuemAsync(long? id, CancellationToken ct)
    {
        if (usuario.Nivel == NivelAcesso.ENTREGADOR) id = await entregadores.DoUsuarioAsync(usuario.Id, ct);
        return id is { } i ? await entregadores.ObterAsync(i, ct) : null;
    }

    private async Task<bool> GravarAsync(long entregadorId, IReadOnlyList<LeituraGps> leituras, CancellationToken ct)
    {
        if (await entregadores.TurnoAbertoAsync(entregadorId, ct) is not { } turno || await entregadores.ObterAsync(entregadorId, ct) is not { AvisoEm: not null }) return false;
        var ultima = leituras.Where(l => Rastreamento.Aceitar(new Ponto(l.Latitude, l.Longitude), l.PrecisaoM, l.RegistradaEm.ToUniversalTime(), turno.Inicio.ToUniversalTime(), Agora)).MaxBy(l => l.RegistradaEm);
        if (ultima is not null) await entregadores.GravarPosicaoAsync(turno.Id, ultima, ct);
        return true;
    }

    private static string Hash(string chave) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(chave)));
}
