using CashFood.Application.Cadastros;

namespace CashFood.Infrastructure.Repositorios;

public sealed class PessoaRepository(SessaoDb db) : IPessoaRepository
{
    private const string ColunasResumo = """
        p.id, p.nome, p.nome_fantasia, case when length(p.documento) = 11 then '***' || substr(p.documento, 4, 6) || '**' else p.documento end as documento, p.email, r.ativo, c.nome || '/' || c.uf as cidade,
        (select '(' || t.ddd || ') ' || t.numero from telefone t where t.pessoa_id = p.id order by t.id limit 1) as telefone
        """;

    private static string Tabela(Papel papel) => papel switch
    {
        Papel.CLIENTE => "cliente",
        Papel.FORNECEDOR => "fornecedor",
        _ => throw new ArgumentOutOfRangeException(nameof(papel))
    };

    public Task<Pagina<PessoaResumo>> ListarParceirosAsync(Papel papel, string? busca, bool incluirInativos, Paginacao pagina, CancellationToken ct) =>
        ListarAsync(Tabela(papel), busca, incluirInativos, pagina, ct);

    public Task<Pagina<PessoaResumo>> ListarFuncionariosAsync(string? busca, bool incluirInativos, Paginacao pagina, CancellationToken ct) =>
        ListarAsync("funcionario", busca, incluirInativos, pagina, ct);

    private Task<Pagina<PessoaResumo>> ListarAsync(string tabela, string? busca, bool incluirInativos, Paginacao pagina, CancellationToken ct)
    {
        var p = new DynamicParameters(new { busca = Sql.Contem(busca), documento = Sql.Contem(Documento.Normalizar(busca)), incluirInativos });
        var origem = $"""
            from {tabela} r join pessoa p on p.id = r.pessoa_id left join cidade c on c.id = p.cidade_id
            where (r.ativo or @incluirInativos) and p.anonimizada_em is null
              and (@busca::text is null or normalizar(p.nome) like normalizar(@busca) or normalizar(p.nome_fantasia) like normalizar(@busca)
                   or p.documento like @documento or exists (select 1 from telefone t where t.pessoa_id = p.id and t.ddd || t.numero like @documento))
            """;
        return db.PaginarAsync<PessoaResumo>(ColunasResumo, origem, "p.nome, p.id", p, pagina, ct);
    }

    public async Task<ParceiroDto?> ObterParceiroAsync(Papel papel, long id, CancellationToken ct)
    {
        var papelDados = await db.ObterAsync<PapelLinha>($"select observacao, ativo from {Tabela(papel)} where pessoa_id = @id", new { id }, ct);
        if (papelDados is null) return null;
        var pessoa = await PessoaAsync(id, ct);
        // Se a pessoa também é funcionária, isso fica só na ficha trabalhista.
        (pessoa.Rg, pessoa.Sexo, pessoa.DataNascimento) = (null, null, null);
        return new ParceiroDto(id, pessoa, papelDados.Observacao, papelDados.Ativo);
    }

    public async Task<FuncionarioDto?> ObterFuncionarioAsync(long id, CancellationToken ct)
    {
        var contrato = await db.ObterAsync<ContratoLinha>("""
            select ctps, salario_inicial, salario_atual, vale_refeicao_dia, vale_transporte_dia, data_admissao, data_demissao, ativo
              from funcionario where pessoa_id = @id
            """, new { id }, ct);
        return contrato is null ? null : new FuncionarioDto(id, await PessoaAsync(id, ct), new DadosTrabalhistas
        {
            Ctps = contrato.Ctps, SalarioInicial = contrato.SalarioInicial, SalarioAtual = contrato.SalarioAtual, ValeRefeicaoDia = contrato.ValeRefeicaoDia,
            ValeTransporteDia = contrato.ValeTransporteDia, DataAdmissao = contrato.DataAdmissao, DataDemissao = contrato.DataDemissao
        }, contrato.Ativo);
    }

    private async Task<PessoaDados> PessoaAsync(long id, CancellationToken ct)
    {
        var pessoa = await db.ObterAsync<PessoaDados>("select p.*, c.uf from pessoa p left join cidade c on c.id = p.cidade_id where p.id = @id", new { id }, ct);
        pessoa!.Telefones = await db.ListarAsync<TelefoneDto>("select ddd, numero, operadora from telefone where pessoa_id = @id order by id", new { id }, ct);
        return pessoa;
    }

    public Task<long?> IdPorDocumentoAsync(string documento, CancellationToken ct) =>
        db.ObterAsync<long?>("select id from pessoa where documento = @documento", new { documento }, ct);

    public Task<bool> TemPapelAsync(Papel papel, long id, CancellationToken ct) =>
        db.ValorAsync<bool>($"select exists (select 1 from {Tabela(papel)} where pessoa_id = @id)", new { id }, ct);

    public Task<bool> EhFuncionarioAsync(long id, CancellationToken ct) =>
        db.ValorAsync<bool>("select exists (select 1 from funcionario where pessoa_id = @id)", new { id }, ct);

    public async Task<long> SalvarPessoaAsync(long? id, PessoaDados d, CancellationToken ct, bool trabalhista = false)
    {
        var documento = Documento.Normalizar(d.Documento);
        var p = new
        {
            id, trabalhista, natureza = documento?.Length == 14 ? "J" : "F", nome = d.Nome.Trim(), nomeFantasia = Sql.Nulo(d.NomeFantasia), documento, rg = trabalhista ? Sql.Nulo(d.Rg) : null,
            ie = Sql.Nulo(d.InscricaoEstadual), sexo = trabalhista ? d.Sexo?.ToString() : null, DataNascimento = trabalhista ? d.DataNascimento : null, endereco = Sql.Nulo(d.Endereco), numero = Sql.Nulo(d.Numero),
            complemento = Sql.Nulo(d.Complemento), bairro = Sql.Nulo(d.Bairro), cep = Documento.SoDigitos(d.Cep), d.CidadeId, email = Sql.Nulo(d.Email)
        };
        var pessoaId = await db.ValorAsync<long>(id is null
            ? """
              insert into pessoa (natureza, nome, nome_fantasia, documento, rg, inscricao_estadual, sexo, data_nascimento, endereco, numero, complemento, bairro, cep, cidade_id, email)
              values (@natureza, @nome, @nomeFantasia, @documento, @rg, @ie, @sexo, @DataNascimento, @endereco, @numero, @complemento, @bairro, @cep, @CidadeId, @email)
              returning id
              """
            : """
              update pessoa set natureza = @natureza, nome = @nome, nome_fantasia = @nomeFantasia, documento = @documento, rg = case when @trabalhista then @rg else rg end, inscricao_estadual = @ie,
                     sexo = case when @trabalhista then @sexo else sexo end, data_nascimento = case when @trabalhista then @DataNascimento else data_nascimento end, endereco = @endereco, numero = @numero, complemento = @complemento, bairro = @bairro,
                     cep = @cep, cidade_id = @CidadeId, email = @email, atualizado_em = now()
               where id = @id returning id
              """, p, ct);
        await db.ExecutarAsync("delete from telefone where pessoa_id = @pessoaId", new { pessoaId }, ct);
        foreach (var t in d.Telefones)
            await db.ExecutarAsync("insert into telefone (pessoa_id, ddd, numero, operadora) values (@pessoaId, @ddd, @numero, @operadora)",
                new { pessoaId, ddd = t.Ddd, numero = Documento.SoDigitos(t.Numero), operadora = Sql.Nulo(t.Operadora) }, ct);
        return pessoaId;
    }

    public Task SalvarParceiroAsync(Papel papel, long pessoaId, string? observacao, CancellationToken ct) => db.ExecutarAsync($"""
        insert into {Tabela(papel)} (pessoa_id, observacao) values (@pessoaId, @observacao)
        on conflict (pessoa_id) do update set observacao = excluded.observacao
        """, new { pessoaId, observacao = Sql.Nulo(observacao) }, ct);

    public Task SalvarFuncionarioAsync(long pessoaId, DadosTrabalhistas c, CancellationToken ct) => db.ExecutarAsync("""
        insert into funcionario (pessoa_id, ctps, salario_inicial, salario_atual, vale_refeicao_dia, vale_transporte_dia, data_admissao, data_demissao)
        values (@pessoaId, @ctps, @SalarioInicial, @SalarioAtual, @ValeRefeicaoDia, @ValeTransporteDia, @DataAdmissao, @DataDemissao)
        on conflict (pessoa_id) do update set ctps = excluded.ctps, salario_inicial = excluded.salario_inicial, salario_atual = excluded.salario_atual,
            vale_refeicao_dia = excluded.vale_refeicao_dia, vale_transporte_dia = excluded.vale_transporte_dia,
            data_admissao = excluded.data_admissao, data_demissao = excluded.data_demissao
        """, new { pessoaId, ctps = Sql.Nulo(c.Ctps), c.SalarioInicial, c.SalarioAtual, c.ValeRefeicaoDia, c.ValeTransporteDia, c.DataAdmissao, c.DataDemissao }, ct);

    private sealed class PapelLinha { public string? Observacao { get; init; } public bool Ativo { get; init; } }

    private sealed class ContratoLinha
    {
        public string? Ctps { get; init; }
        public decimal SalarioInicial { get; init; }
        public decimal SalarioAtual { get; init; }
        public decimal ValeRefeicaoDia { get; init; }
        public decimal ValeTransporteDia { get; init; }
        public DateOnly DataAdmissao { get; init; }
        public DateOnly? DataDemissao { get; init; }
        public bool Ativo { get; init; }
    }
}
