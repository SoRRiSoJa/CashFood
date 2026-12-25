using CashFood.Application.Cadastros;
using CashFood.Domain.Financeiro;

namespace CashFood.Application.Financeiro;

/// <summary>Conteúdo de um arquivo OFX, já sem as linhas de saldo que alguns bancos misturam aos lançamentos.</summary>
public sealed record ExtratoLido(string? Conta, DateOnly De, DateOnly Ate, decimal? Saldo, DateOnly? SaldoEm, IReadOnlyList<ExtratoLinhaLida> Linhas);
public sealed record ExtratoLinhaLida(DateOnly Data, decimal Valor, string Descricao, string? Fitid);

public interface IExtratoLeitor
{
    Resultado<ExtratoLido> Ler(byte[] arquivo);
}

public sealed class ExtratoLancamento
{
    public long Id { get; init; }
    public long ContaCorrenteId { get; init; }
    public DateOnly Data { get; init; }
    public decimal Valor { get; init; }
    public string Descricao { get; init; } = "";
    public string? Fitid { get; init; }
    public StatusExtrato Status { get; init; }
}

public sealed class TituloConciliavel
{
    public long TituloId { get; init; }
    public TipoTitulo Tipo { get; init; }
    public string Favorecido { get; init; } = "";
    public string Descricao { get; init; } = "";
    public long MeioId { get; init; }
    public TipoMeioPagamento Meio { get; init; }
    public string MeioPagamento { get; init; } = "";
    public DateOnly DataEmissao { get; init; }
    public DateOnly DataPrevista { get; init; }
    public decimal Liquido { get; init; }
    public StatusTitulo Status { get; init; }
    /// <summary>Linha do extrato a que o título já está ligado.</summary>
    public long? LancamentoId { get; init; }
}

public sealed class VinculoExtrato
{
    public long TituloId { get; init; }
    public string Origem { get; init; } = "";
    public decimal DescontoAnterior { get; init; }
    public decimal AcrescimoAnterior { get; init; }
}

public sealed class ImportacaoExtrato
{
    public string Arquivo { get; init; } = "";
    public DateOnly DataInicio { get; init; }
    public DateOnly DataFim { get; init; }
    public decimal? Saldo { get; init; }
    public DateOnly? SaldoEm { get; init; }
    /// <summary>Saldo da conta no CashFood na mesma data do saldo do banco.</summary>
    public decimal? SaldoSistema { get; init; }
    public DateTime CriadoEm { get; init; }
}

/// <summary>Linha com os títulos sugeridos (pendente) ou ligados (conciliada).</summary>
public sealed record LinhaConciliacao(ExtratoLancamento Linha, IReadOnlyList<TituloConciliavel> Titulos);
public sealed record PainelConciliacao(ImportacaoExtrato? Ultima, int Pendentes, int Conciliados, int Ignorados, IReadOnlyList<LinhaConciliacao> Linhas);
public sealed record DetalheConciliacao(ExtratoLancamento Linha, IReadOnlyList<long> Sugeridos, IReadOnlyList<TituloConciliavel> Candidatos);
public sealed record ResultadoImportacao(int Novos, int Repetidos, DateOnly De, DateOnly Ate);

public interface IConciliacaoRepository
{
    /// <summary>Bloqueia a conta para que duas importações não gravem as mesmas linhas.</summary>
    Task<ContaCorrenteDto?> TravarContaAsync(long id, CancellationToken ct);
    Task<IReadOnlyList<ExtratoLancamento>> LancamentosAsync(long contaId, DateOnly de, DateOnly ate, CancellationToken ct);
    Task<long> InserirImportacaoAsync(long contaId, string arquivo, ExtratoLido extrato, int novos, int repetidos, CancellationToken ct);
    Task InserirLinhasAsync(long importacaoId, long contaId, IReadOnlyList<ExtratoLinhaLida> linhas, CancellationToken ct);

    Task<ImportacaoExtrato?> UltimaImportacaoAsync(long contaId, CancellationToken ct);
    Task<IReadOnlyDictionary<StatusExtrato, int>> ContagemAsync(long contaId, CancellationToken ct);
    Task<IReadOnlyList<ExtratoLancamento>> PorStatusAsync(long contaId, StatusExtrato status, int limite, CancellationToken ct);
    Task<ExtratoLancamento?> LancamentoAsync(long id, bool travar, CancellationToken ct);
    /// <summary>Títulos da conta ainda sem linha do extrato, com data prevista no intervalo.</summary>
    Task<IReadOnlyList<TituloConciliavel>> CandidatosAsync(long contaId, TipoTitulo? tipo, DateOnly de, DateOnly ate, string? busca, CancellationToken ct);
    Task<IReadOnlyList<TituloConciliavel>> TitulosDasLinhasAsync(IReadOnlyCollection<long> lancamentos, CancellationToken ct);

    Task<IReadOnlyList<VinculoExtrato>> VinculosAsync(long lancamentoId, CancellationToken ct);
    Task<bool> JaConciliadoAsync(IReadOnlyCollection<long> titulos, CancellationToken ct);
    Task VincularAsync(long lancamentoId, VinculoExtrato vinculo, CancellationToken ct);
    Task DesvincularAsync(long lancamentoId, CancellationToken ct);
    Task AlterarStatusAsync(long lancamentoId, StatusExtrato status, CancellationToken ct);
}

/// <summary>RF_F27. Reimportar o mesmo período só acrescenta o que ainda não existe.</summary>
public sealed record ImportarExtrato(long ContaCorrenteId, string Arquivo, byte[] Conteudo) : ICommand<ResultadoImportacao>
{
    public override string ToString() => $"ImportarExtrato {{ Conta = {ContaCorrenteId}, {Conteudo?.Length ?? 0} bytes }}";
}

public sealed record ObterConciliacao(long ContaCorrenteId, StatusExtrato Status) : IQuery<PainelConciliacao>;
public sealed record ObterLinhaExtrato(long Id, string? Busca) : IQuery<DetalheConciliacao>;

public sealed record ItemConciliacao(long LancamentoId, IReadOnlyList<long> Titulos);
/// <summary>Liga linhas do extrato a títulos e quita os que estavam em aberto. A diferença, quando aceita, vira desconto ou acréscimo.</summary>
public sealed record Conciliar(IReadOnlyList<ItemConciliacao> Itens, bool AceitarDiferenca = false) : ICommand<int>;
/// <summary>Cria um título já quitado para uma linha sem lançamento no sistema, como uma tarifa.</summary>
public sealed record LancarDoExtrato(long LancamentoId, long MeioPagamentoId, string Favorecido, string Descricao) : ICommand<Nada>;
public sealed record IgnorarExtrato(long LancamentoId) : ICommand<Nada>;
public sealed record DesfazerConciliacao(long LancamentoId) : ICommand<Nada>;

public sealed class ImportarExtratoValidator : AbstractValidator<ImportarExtrato>
{
    public const int TamanhoMaximo = 5_000_000;

    public ImportarExtratoValidator()
    {
        RuleFor(c => c.ContaCorrenteId).GreaterThan(0).WithMessage("Selecione a conta do extrato.");
        RuleFor(c => c.Conteudo).NotEmpty().WithMessage("O arquivo está vazio.").Must(c => c is null || c.Length <= TamanhoMaximo).WithMessage("O arquivo passa de 5 MB.");
    }
}

public sealed class ConciliarValidator : AbstractValidator<Conciliar>
{
    public ConciliarValidator()
    {
        RuleFor(c => c.Itens).NotEmpty().WithMessage("Escolha o que conciliar.");
        RuleForEach(c => c.Itens).Must(i => i.Titulos is { Count: > 0 }).WithMessage("Escolha ao menos um lançamento.");
    }
}

public sealed class LancarDoExtratoValidator : AbstractValidator<LancarDoExtrato>
{
    public LancarDoExtratoValidator()
    {
        RuleFor(c => c.MeioPagamentoId).GreaterThan(0).WithMessage("Selecione a forma de pagamento.");
        RuleFor(c => c.Favorecido).NotEmpty().Length(2, 150);
        RuleFor(c => c.Descricao).NotEmpty().Length(3, 200);
    }
}

public sealed class ConciliacaoHandlers(IConciliacaoRepository repo, ITituloRepository titulos, IExtratoLeitor leitor) :
    IRequestHandler<ImportarExtrato, Resultado<ResultadoImportacao>>,
    IRequestHandler<ObterConciliacao, Resultado<PainelConciliacao>>,
    IRequestHandler<ObterLinhaExtrato, Resultado<DetalheConciliacao>>,
    IRequestHandler<Conciliar, Resultado<int>>,
    IRequestHandler<LancarDoExtrato, Resultado<Nada>>,
    IRequestHandler<IgnorarExtrato, Resultado<Nada>>,
    IRequestHandler<DesfazerConciliacao, Resultado<Nada>>
{
    private const int LinhasPorTela = 200;

    public async Task<Resultado<ResultadoImportacao>> Handle(ImportarExtrato c, CancellationToken ct)
    {
        var lido = leitor.Ler(c.Conteudo);
        if (!lido.Sucesso) return lido.Erro!;
        var extrato = lido.Valor;
        if (await repo.TravarContaAsync(c.ContaCorrenteId, ct) is not { } conta) return Erro.NaoEncontrado("Conta corrente");
        if (conta.ContaCaixa) return Erro.Regra("conta_caixa", "A conta caixa é conferida no fechamento do turno. Escolha uma conta bancária.");
        if (!MesmaConta(conta.Conta, extrato.Conta))
            return Erro.Regra("conta_divergente", $"O extrato é da conta {extrato.Conta}, e {conta.Descricao} está cadastrada com o número {conta.Conta}. Escolha outra conta ou corrija o cadastro.");

        var novas = SoNovas(extrato.Linhas, await repo.LancamentosAsync(c.ContaCorrenteId, extrato.De, extrato.Ate, ct));
        var arquivo = string.IsNullOrWhiteSpace(c.Arquivo) ? "extrato.ofx" : c.Arquivo[..Math.Min(c.Arquivo.Length, 150)];
        var id = await repo.InserirImportacaoAsync(c.ContaCorrenteId, arquivo, extrato, novas.Count, extrato.Linhas.Count - novas.Count, ct);
        await repo.InserirLinhasAsync(id, c.ContaCorrenteId, novas, ct);
        return new ResultadoImportacao(novas.Count, extrato.Linhas.Count - novas.Count, extrato.De, extrato.Ate);
    }

    /// <summary>
    /// O FITID deveria identificar o lançamento, mas há bancos que o repetem, omitem ou trocam a cada exportação.
    /// Cada linha gravada "consome" uma do arquivo: primeiro pelo FITID, quando ele é único no arquivo, depois por data, valor e descrição.
    /// Assim, duas vendas iguais no mesmo dia continuam sendo duas.
    /// </summary>
    internal static IReadOnlyList<ExtratoLinhaLida> SoNovas(IReadOnlyList<ExtratoLinhaLida> arquivo, IReadOnlyList<ExtratoLancamento> gravadas)
    {
        var restantes = gravadas.ToList();
        var fitidUnicos = arquivo.Where(l => l.Fitid is not null).GroupBy(l => l.Fitid!).Where(g => g.Count() == 1).Select(g => g.Key).ToHashSet();
        bool Consumir(Predicate<ExtratoLancamento> igual)
        {
            var i = restantes.FindIndex(igual);
            if (i < 0) return false;
            restantes.RemoveAt(i);
            return true;
        }
        var semFitid = arquivo.Where(l => l.Fitid is null || !fitidUnicos.Contains(l.Fitid) || !Consumir(g => g.Fitid == l.Fitid && g.Data == l.Data && g.Valor == l.Valor)).ToList();
        return [.. semFitid.Where(l => !Consumir(g => g.Data == l.Data && g.Valor == l.Valor && g.Descricao == l.Descricao))];
    }

    /// <summary>Os bancos escrevem o número com zeros, dígito ou agência junto; basta um conter o outro.</summary>
    internal static bool MesmaConta(string? cadastrada, string? doArquivo)
    {
        static string? Limpar(string? t) => Documento.SoDigitos(t)?.TrimStart('0') is { Length: > 0 } d ? d : null;
        return Limpar(cadastrada) is not { } a || Limpar(doArquivo) is not { } b || a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal);
    }

    public async Task<Resultado<PainelConciliacao>> Handle(ObterConciliacao q, CancellationToken ct)
    {
        var linhas = await repo.PorStatusAsync(q.ContaCorrenteId, q.Status, LinhasPorTela, ct);
        var contagem = await repo.ContagemAsync(q.ContaCorrenteId, ct);
        var porLinha = q.Status switch
        {
            StatusExtrato.PENDENTE => await SugerirAsync(q.ContaCorrenteId, linhas, ct),
            StatusExtrato.CONCILIADO => (await repo.TitulosDasLinhasAsync([.. linhas.Select(l => l.Id)], ct)).ToLookup(t => t.LancamentoId!.Value),
            _ => Array.Empty<TituloConciliavel>().ToLookup(_ => 0L)
        };
        return new PainelConciliacao(await repo.UltimaImportacaoAsync(q.ContaCorrenteId, ct), contagem.GetValueOrDefault(StatusExtrato.PENDENTE),
            contagem.GetValueOrDefault(StatusExtrato.CONCILIADO), contagem.GetValueOrDefault(StatusExtrato.IGNORADO),
            [.. linhas.Select(l => new LinhaConciliacao(l, [.. porLinha[l.Id]]))]);
    }

    private async Task<ILookup<long, TituloConciliavel>> SugerirAsync(long contaId, IReadOnlyList<ExtratoLancamento> linhas, CancellationToken ct)
    {
        if (linhas.Count == 0) return Array.Empty<TituloConciliavel>().ToLookup(_ => 0L);
        var candidatos = await repo.CandidatosAsync(contaId, null, linhas.Min(l => l.Data).AddDays(-15), linhas.Max(l => l.Data).AddDays(15), null, ct);
        var porId = candidatos.ToDictionary(c => c.TituloId);
        var sugestoes = Conciliador.Sugerir([.. linhas.Select(l => new LinhaExtrato(l.Id, l.Data, l.Valor, l.Descricao))],
            [.. candidatos.Select(c => new CandidatoConciliacao(c.TituloId, c.Tipo, c.MeioId, c.Meio, c.DataPrevista, c.Liquido, c.Favorecido, c.Status == StatusTitulo.ABERTO, c.DataEmissao))]);
        return sugestoes.SelectMany(s => s.Value, (s, id) => (Linha: s.Key, Titulo: porId[id])).ToLookup(x => x.Linha, x => x.Titulo);
    }

    public async Task<Resultado<DetalheConciliacao>> Handle(ObterLinhaExtrato q, CancellationToken ct)
    {
        if (await repo.LancamentoAsync(q.Id, travar: false, ct) is not { } linha) return Erro.NaoEncontrado("Linha do extrato");
        if (linha.Status != StatusExtrato.PENDENTE) return Erro.Conflito("linha_resolvida", "Esta linha do extrato já foi resolvida.");
        // As sugestões são calculadas com as outras linhas pendentes, como na lista, para não oferecer o mesmo título duas vezes.
        var pendentes = await repo.PorStatusAsync(linha.ContaCorrenteId, StatusExtrato.PENDENTE, LinhasPorTela, ct);
        if (pendentes.All(p => p.Id != linha.Id)) pendentes = [.. pendentes, linha];
        var sugeridos = (await SugerirAsync(linha.ContaCorrenteId, pendentes, ct))[linha.Id].ToList();
        var valor = Math.Abs(linha.Valor);
        var outros = await repo.CandidatosAsync(linha.ContaCorrenteId, Conciliador.TipoDe(linha.Valor), linha.Data.AddDays(-120), linha.Data.AddDays(60), q.Busca, ct);
        var candidatos = sugeridos.Concat(outros.Where(o => sugeridos.All(s => s.TituloId != o.TituloId))
            .OrderBy(o => Math.Abs(o.Liquido - valor)).ThenBy(o => Math.Abs(o.DataPrevista.DayNumber - linha.Data.DayNumber)).Take(60)).ToList();
        return new DetalheConciliacao(linha, [.. sugeridos.Select(s => s.TituloId)], candidatos);
    }

    public async Task<Resultado<int>> Handle(Conciliar c, CancellationToken ct)
    {
        foreach (var item in c.Itens.OrderBy(i => i.LancamentoId))
        {
            var resultado = await ConciliarUmaAsync(item, c.AceitarDiferenca, ct);
            if (!resultado.Sucesso) return resultado.Erro!;
        }
        return c.Itens.Count;
    }

    private async Task<Resultado<Nada>> ConciliarUmaAsync(ItemConciliacao item, bool aceitarDiferenca, CancellationToken ct)
    {
        var pendente = await PendenteAsync(item.LancamentoId, ct);
        if (!pendente.Sucesso) return pendente.Erro!;
        var linha = pendente.Valor;
        var ids = item.Titulos.Distinct().Order().ToList();
        var escolhidos = new List<Titulo>();
        foreach (var id in ids)
        {
            if (await titulos.TravarAsync(id, ct) is not { } t) return Erro.NaoEncontrado("Título");
            if (t.Status == StatusTitulo.CANCELADO) return Erro.Regra("titulo_cancelado", $"{t.Favorecido}: o lançamento está cancelado.");
            if (t.ContaCorrenteId != linha.ContaCorrenteId) return Erro.Regra("conta_divergente", $"{t.Favorecido}: o lançamento é de outra conta.");
            if (t.Tipo != Conciliador.TipoDe(linha.Valor))
                return Erro.Regra("tipo_divergente", linha.Valor > 0 ? "Uma entrada no banco só combina com contas a receber." : "Uma saída do banco só combina com contas a pagar.");
            escolhidos.Add(t);
        }
        if (await repo.JaConciliadoAsync(ids, ct)) return Erro.Conflito("titulo_conciliado", "Um dos lançamentos já está ligado a outra linha do extrato.");

        var diferenca = Math.Abs(linha.Valor) - escolhidos.Sum(t => t.ValorLiquido);
        // A diferença entra no maior título em aberto: juros e multa, desconto, ou centavos da taxa do cartão.
        var ajustado = diferenca == 0 ? null : escolhidos.Where(t => t.Status == StatusTitulo.ABERTO).MaxBy(t => t.ValorDevido);
        if (diferenca != 0 && (ajustado is null || (!aceitarDiferenca && Math.Abs(diferenca) > 0.01m * escolhidos.Count)))
        {
            return Erro.Regra("valor_divergente", $"{linha.Descricao}: os lançamentos escolhidos somam R$ {escolhidos.Sum(t => t.ValorLiquido):N2}, e o banco mostra R$ {Math.Abs(linha.Valor):N2}."
                + (ajustado is null ? " Todos já estão quitados, então o valor não pode mudar." : ""));
        }

        foreach (var t in escolhidos)
        {
            var vinculo = new VinculoExtrato { TituloId = t.Id, Origem = t.Status == StatusTitulo.QUITADO ? "VINCULADO" : "QUITADO", DescontoAnterior = t.Desconto, AcrescimoAnterior = t.Acrescimo };
            if (t.Status == StatusTitulo.ABERTO)
            {
                var ajuste = t == ajustado ? diferenca : 0;
                var (desconto, acrescimo) = (t.Desconto + Math.Max(-ajuste, 0), t.Acrescimo + Math.Max(ajuste, 0));
                var quitado = t.Quitar(linha.Data, t.ValorBruto + t.Encargos + acrescimo - desconto, desconto, acrescimo, null);
                if (!quitado.Sucesso) return quitado.Erro! with { Mensagem = $"{t.Favorecido}: {quitado.Erro!.Mensagem}" };
                await titulos.AtualizarAsync(t, ct);
            }
            await repo.VincularAsync(linha.Id, vinculo, ct);
        }
        await repo.AlterarStatusAsync(linha.Id, StatusExtrato.CONCILIADO, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(LancarDoExtrato c, CancellationToken ct)
    {
        var pendente = await PendenteAsync(c.LancamentoId, ct);
        if (!pendente.Sucesso) return pendente.Erro!;
        var linha = pendente.Valor;
        if (await titulos.MeioAsync(c.MeioPagamentoId, ct) is not { } meio) return Erro.NaoEncontrado("Forma de pagamento");
        if (meio.ContaCorrenteId != linha.ContaCorrenteId) return Erro.Regra("conta_divergente", $"{meio.Descricao} é de outra conta.");

        var valor = Math.Abs(linha.Valor);
        var titulo = Titulo.Lancar(Conciliador.TipoDe(linha.Valor), c.Favorecido.Trim(), c.Descricao.Trim(), $"Extrato: {linha.Descricao}", linha.Data, linha.Data, valor, 0, 0, meio);
        if (!titulo.Sucesso) return titulo.Erro!;
        var quitado = titulo.Valor.Quitar(linha.Data, valor, 0, 0, null);
        if (!quitado.Sucesso) return quitado;
        var id = await titulos.InserirAsync(titulo.Valor, ct);
        await repo.VincularAsync(linha.Id, new VinculoExtrato { TituloId = id, Origem = "CRIADO" }, ct);
        await repo.AlterarStatusAsync(linha.Id, StatusExtrato.CONCILIADO, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(IgnorarExtrato c, CancellationToken ct)
    {
        var pendente = await PendenteAsync(c.LancamentoId, ct);
        if (!pendente.Sucesso) return pendente.Erro!;
        await repo.AlterarStatusAsync(c.LancamentoId, StatusExtrato.IGNORADO, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(DesfazerConciliacao c, CancellationToken ct)
    {
        if (await repo.LancamentoAsync(c.LancamentoId, travar: true, ct) is not { } linha) return Erro.NaoEncontrado("Linha do extrato");
        if (linha.Status == StatusExtrato.PENDENTE) return Erro.Regra("linha_pendente", "Esta linha do extrato ainda não foi resolvida.");
        var vinculos = await repo.VinculosAsync(linha.Id, ct);
        await repo.DesvincularAsync(linha.Id, ct);
        foreach (var v in vinculos.OrderBy(v => v.TituloId))
        {
            if (v.Origem == "CRIADO") await titulos.ExcluirAsync(v.TituloId, ct);
            else if (v.Origem == "QUITADO" && await titulos.TravarAsync(v.TituloId, ct) is { } t)
            {
                var reaberto = t.DesfazerQuitacao(v.DescontoAnterior, v.AcrescimoAnterior);
                if (!reaberto.Sucesso) return reaberto;
                await titulos.AtualizarAsync(t, ct);
            }
        }
        await repo.AlterarStatusAsync(linha.Id, StatusExtrato.PENDENTE, ct);
        return Nada.Valor;
    }

    private async Task<Resultado<ExtratoLancamento>> PendenteAsync(long id, CancellationToken ct) => await repo.LancamentoAsync(id, travar: true, ct) switch
    {
        null => Erro.NaoEncontrado("Linha do extrato"),
        { Status: StatusExtrato.PENDENTE } linha => linha,
        _ => Erro.Conflito("linha_resolvida", "Esta linha do extrato já foi resolvida.")
    };
}
