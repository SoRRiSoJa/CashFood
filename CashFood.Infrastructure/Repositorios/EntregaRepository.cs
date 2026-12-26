using CashFood.Application.Entregas;
using CashFood.Domain.Entregas;

namespace CashFood.Infrastructure.Repositorios;

public sealed class EntregaRepository(SessaoDb db) : IEntregaRepository
{
    internal const string Colunas = """
        e.venda_id, e.status, e.destinatario, e.telefone, e.endereco, e.numero, e.complemento, e.bairro, e.referencia, e.latitude, e.longitude, e.distancia_km, v.aberta_em as criada_em,
        e.prometida_para, e.pronta_em, e.saiu_em, e.concluida_em, e.entregador_id, pe.nome as entregador, e.meio_pagamento_id, m.descricao as meio_pagamento, e.troco_para, e.repasse,
        e.tentativas, e.com_codigo, e.motivo, e.avaliacao, e.comentario,
        (select coalesce(sum(i.quantidade), 0)::int from venda_item i where i.venda_id = v.id and not i.cancelado) as itens,
        v.taxa_entrega + (select coalesce(sum(round(i.quantidade * i.preco_unitario, 2)), 0) from venda_item i where i.venda_id = v.id and not i.cancelado) as total,
        (select coalesce(sum(t.valor_bruto), 0) from titulo t where t.venda_id = v.id and t.status <> 'CANCELADO') as recebido
        """;
    internal const string Origem = "from entrega e join venda v on v.id = e.venda_id left join pessoa pe on pe.id = e.entregador_id left join meio_pagamento m on m.id = e.meio_pagamento_id";

    public async Task<LojaMapa> LojaAsync(CancellationToken ct) => (await db.ObterAsync<LojaMapa>("""
        select p.nome_fantasia as nome, p.telefone, c.nome as cidade, c.uf, p.latitude, p.longitude from parametros_sistema p left join cidade c on c.id = p.cidade_id
        """, null, ct))!;

    public Task<IReadOnlyList<FaixaEntrega>> FaixasAsync(CancellationToken ct) => db.ListarAsync<FaixaEntrega>("select ate_km, taxa, minutos from faixa_entrega order by ate_km", null, ct);

    public async Task SalvarAreaAsync(AreaEntrega area, CancellationToken ct)
    {
        await db.ExecutarAsync("update parametros_sistema set latitude = @Latitude, longitude = @Longitude", new { area.Latitude, area.Longitude }, ct);
        await db.ExecutarAsync("delete from faixa_entrega", null, ct);
        foreach (var f in area.Faixas) await db.ExecutarAsync("insert into faixa_entrega (ate_km, taxa, minutos) values (@AteKm, @Taxa, @Minutos)", f, ct);
    }

    public Task<IReadOnlyList<EntregaResumo>> EmAndamentoAsync(CancellationToken ct) =>
        db.ListarAsync<EntregaResumo>($"select {Colunas} {Origem} where e.status in ('PREPARO', 'PRONTA', 'EM_ROTA', 'NAO_ENTREGUE') order by e.prometida_para, e.venda_id", null, ct);

    public Task<Pagina<EntregaResumo>> ListarAsync(FiltroEntrega f, Paginacao pagina, CancellationToken ct)
    {
        var p = new DynamicParameters(new { f.De, f.Ate, status = f.Status?.ToString(), f.EntregadorId, busca = Sql.Contem(f.Busca), telefone = Sql.Contem(Documento.SoDigitos(f.Busca)) });
        return db.PaginarAsync<EntregaResumo>(Colunas, $"""
            {Origem}
             where v.aberta_em >= @De::date and v.aberta_em < @Ate::date + 1 and (@status::text is null or e.status = @status) and (@EntregadorId::bigint is null or e.entregador_id = @EntregadorId)
               and (@busca::text is null or normalizar(e.destinatario) like normalizar(@busca) or normalizar(e.bairro) like normalizar(@busca) or e.telefone like @telefone)
            """, "v.aberta_em desc, e.venda_id desc", p, pagina, ct);
    }

    public async Task<EntregaDetalhe?> ObterAsync(long vendaId, CancellationToken ct)
    {
        var resumo = await db.ObterAsync<EntregaResumo>($"select {Colunas} {Origem} where e.venda_id = @vendaId", new { vendaId }, ct);
        if (resumo is null) return null;
        var chave = await db.ObterAsync<Chave>("select codigo, token from entrega where venda_id = @vendaId", new { vendaId }, ct);
        return new EntregaDetalhe
        {
            Resumo = resumo, Codigo = chave!.Codigo, Token = chave.Token,
            Dados = (await db.ObterAsync<EntregaDados>("select e.*, v.taxa_entrega from entrega e join venda v on v.id = e.venda_id where e.venda_id = @vendaId", new { vendaId }, ct))!
        };
    }

    // O último endereço usado vale mais que o do cadastro, porque já traz o ponto ajustado no mapa.
    public Task<Destinatario?> DestinatarioAsync(string telefone, CancellationToken ct) => db.ObterAsync<Destinatario>("""
        select * from (
            select 1 as ordem, e.destinatario as nome, e.cep, e.endereco, e.numero, e.complemento, e.bairro, e.cidade, e.uf, e.referencia, e.latitude, e.longitude, e.venda_id,
                   (select count(*)::int from entrega x where x.telefone = @telefone and x.status = 'ENTREGUE') as pedidos
              from entrega e where e.anonimizada_em is null and e.telefone = @telefone
            union all
            select 2, p.nome, p.cep, p.endereco, p.numero, p.complemento, p.bairro, c.nome, c.uf, null, null, null, 0, 0
              from telefone t join cliente cl on cl.pessoa_id = t.pessoa_id join pessoa p on p.id = t.pessoa_id left join cidade c on c.id = p.cidade_id
             where t.ddd = left(@telefone, 2) and t.numero = substr(@telefone, 3)) d
         order by ordem, venda_id desc limit 1
        """, new { telefone }, ct);

    public Task<long?> ClientePorTelefoneAsync(string telefone, CancellationToken ct) => db.ObterAsync<long?>("""
        select c.pessoa_id from telefone t join cliente c on c.pessoa_id = t.pessoa_id and c.ativo where t.ddd = left(@telefone, 2) and t.numero = substr(@telefone, 3) order by c.pessoa_id limit 1
        """, new { telefone }, ct);

    /// <summary>Sem cidade informada ou reconhecida, vale a da loja.</summary>
    public Task<int?> CidadeAsync(string? nome, string? uf, CancellationToken ct) => db.ObterAsync<int?>("""
        select coalesce((select id from cidade where normalizar(nome) = normalizar(@nome) and (@uf::text is null or uf = upper(@uf)) order by id limit 1), (select cidade_id from parametros_sistema))
        """, new { nome = Sql.Nulo(nome) ?? "", uf = Sql.Nulo(uf) }, ct);

    public Task InserirAsync(long vendaId, EntregaDados d, decimal? distancia, string codigo, DateTime prometidaPara, CancellationToken ct) => db.ExecutarAsync("""
        insert into entrega (venda_id, destinatario, telefone, cep, endereco, numero, complemento, bairro, cidade, uf, referencia, latitude, longitude, distancia_km, meio_pagamento_id, troco_para,
                             codigo, prometida_para)
        values (@vendaId, @destinatario, @telefone, @cep, @endereco, @numero, @complemento, @bairro, @cidade, @uf, @referencia, @Latitude, @Longitude, @distancia, @MeioPagamentoId, @TrocoPara,
                @codigo, @prometidaPara)
        """, Parametros(vendaId, d, distancia, new { codigo, prometidaPara }), ct);

    public async Task AlterarAsync(long vendaId, EntregaDados d, decimal? distancia, decimal taxa, CancellationToken ct)
    {
        await db.ExecutarAsync("""
            update entrega set destinatario = @destinatario, telefone = @telefone, cep = @cep, endereco = @endereco, numero = @numero, complemento = @complemento, bairro = @bairro, cidade = @cidade,
                   uf = @uf, referencia = @referencia, latitude = @Latitude, longitude = @Longitude, distancia_km = @distancia, meio_pagamento_id = @MeioPagamentoId, troco_para = @TrocoPara
             where venda_id = @vendaId
            """, Parametros(vendaId, d, distancia, null), ct);
        await db.ExecutarAsync("update venda set taxa_entrega = @taxa where id = @vendaId", new { vendaId, taxa }, ct);
    }

    private static DynamicParameters Parametros(long vendaId, EntregaDados d, decimal? distancia, object? extras)
    {
        var p = new DynamicParameters(new
        {
            vendaId, destinatario = d.Destinatario.Trim(), telefone = Documento.SoDigitos(d.Telefone), cep = Documento.SoDigitos(d.Cep), endereco = d.Endereco.Trim(), numero = Sql.Nulo(d.Numero),
            complemento = Sql.Nulo(d.Complemento), bairro = Sql.Nulo(d.Bairro), cidade = Sql.Nulo(d.Cidade), uf = Sql.Nulo(d.Uf)?.ToUpperInvariant(), referencia = Sql.Nulo(d.Referencia),
            d.Latitude, d.Longitude, distancia, d.MeioPagamentoId, d.TrocoPara
        });
        if (extras is not null) p.AddDynamicParams(extras);
        return p;
    }

    public Task<Entrega?> TravarAsync(long vendaId, CancellationToken ct) => db.ObterAsync<Entrega>("""
        select venda_id, status, codigo, prometida_para, pronta_em, saiu_em, concluida_em, entregador_id, repasse, tentativas, com_codigo, motivo from entrega where venda_id = @vendaId for update
        """, new { vendaId }, ct);

    public Task GravarAsync(Entrega e, CancellationToken ct) => db.ExecutarAsync("""
        update entrega set status = @status, pronta_em = @ProntaEm, saiu_em = @SaiuEm, concluida_em = @ConcluidaEm, entregador_id = @EntregadorId, repasse = @Repasse, tentativas = @Tentativas,
               com_codigo = @ComCodigo, motivo = @Motivo where venda_id = @VendaId
        """, new { status = e.Status.ToString(), ProntaEm = Utc(e.ProntaEm), SaiuEm = Utc(e.SaiuEm), ConcluidaEm = Utc(e.ConcluidaEm), e.EntregadorId, e.Repasse, e.Tentativas, e.ComCodigo, e.Motivo, e.VendaId }, ct);

    private static DateTime? Utc(DateTime? data) => data?.ToUniversalTime();

    private sealed class Chave { public string Codigo { get; init; } = ""; public Guid Token { get; init; } }
}

public sealed class EntregadorRepository(SessaoDb db, IUsuarioAtual usuario) : IEntregadorRepository
{
    private const string Consulta = """
        select e.pessoa_id as id, e.usuario_id, p.nome, (select t.ddd || t.numero from telefone t where t.pessoa_id = p.id order by t.id limit 1) as telefone, e.veiculo, e.placa, e.valor_entrega,
               u.login, e.ativo, t.inicio as turno_inicio, e.aviso_em, e.rastreador_hash is not null as rastreador,
               (select count(*)::int from entrega x where x.entregador_id = e.pessoa_id and x.status = 'EM_ROTA') as em_rota,
               (select count(*)::int from entrega x where x.entregador_id = e.pessoa_id and x.status = 'ENTREGUE' and x.acerto_id is null) as a_acertar
          from entregador e join pessoa p on p.id = e.pessoa_id join usuario u on u.id = e.usuario_id left join entregador_turno t on t.entregador_id = e.pessoa_id and t.fim is null
        """;

    public Task<IReadOnlyList<EntregadorDto>> ListarAsync(CancellationToken ct) => db.ListarAsync<EntregadorDto>($"{Consulta} order by e.ativo desc, p.nome", null, ct);
    public Task<EntregadorDto?> ObterAsync(long id, CancellationToken ct) => db.ObterAsync<EntregadorDto>($"{Consulta} where e.pessoa_id = @id", new { id }, ct);
    public Task<long?> DoUsuarioAsync(long usuarioId, CancellationToken ct) => db.ObterAsync<long?>("select pessoa_id from entregador where usuario_id = @usuarioId and ativo", new { usuarioId }, ct);

    public Task InserirAsync(long pessoaId, long usuarioId, SalvarEntregador c, CancellationToken ct) => db.ExecutarAsync("""
        insert into entregador (pessoa_id, usuario_id, veiculo, placa, valor_entrega) values (@pessoaId, @usuarioId, @veiculo, @placa, @ValorEntrega)
        """, new { pessoaId, usuarioId, veiculo = c.Veiculo.ToString(), placa = Sql.Nulo(c.Placa)?.ToUpperInvariant(), c.ValorEntrega }, ct);

    public async Task AtualizarAsync(long pessoaId, string? senhaHash, SalvarEntregador c, CancellationToken ct)
    {
        var telefone = Documento.SoDigitos(c.Telefone)!;
        await db.ExecutarAsync("""
            update pessoa set nome = @nome, atualizado_em = now() where id = @pessoaId;
            delete from telefone where pessoa_id = @pessoaId;
            insert into telefone (pessoa_id, ddd, numero) values (@pessoaId, @ddd, @numero);
            update usuario set login = @Login, senha_hash = coalesce(@senhaHash, senha_hash), ativo = @Ativo where id = (select usuario_id from entregador where pessoa_id = @pessoaId);
            update entregador set veiculo = @veiculo, placa = @placa, valor_entrega = @ValorEntrega, ativo = @Ativo, rastreador_hash = case when @Ativo then rastreador_hash end where pessoa_id = @pessoaId;
            """, new
        {
            pessoaId, nome = c.Nome.Trim(), ddd = telefone[..2], numero = telefone[2..], c.Login, senhaHash, c.Ativo, veiculo = c.Veiculo.ToString(),
            placa = Sql.Nulo(c.Placa)?.ToUpperInvariant(), c.ValorEntrega
        }, ct);
    }

    public Task<IReadOnlyList<EntregadorMapa>> EmTurnoAsync(CancellationToken ct) => db.ListarAsync<EntregadorMapa>("""
        select e.pessoa_id as id, p.nome, (select f.ddd || f.numero from telefone f where f.pessoa_id = p.id order by f.id limit 1) as telefone, e.veiculo, t.inicio as turno_inicio,
               g.latitude, g.longitude, g.precisao_m, g.velocidade, g.registrada_em,
               (select count(*)::int from entrega x where x.entregador_id = e.pessoa_id and x.status = 'EM_ROTA') as em_rota,
               (select count(*)::int from entrega x where x.entregador_id = e.pessoa_id and x.status = 'ENTREGUE' and x.concluida_em >= t.inicio) as entregues,
               (select count(*)::int from entrega x where x.entregador_id = e.pessoa_id and x.status = 'ENTREGUE' and x.acerto_id is null) as a_acertar
          from entregador_turno t join entregador e on e.pessoa_id = t.entregador_id join pessoa p on p.id = e.pessoa_id
          left join lateral (select * from entregador_posicao x where x.turno_id = t.id order by x.registrada_em desc limit 1) g on true
         where t.fim is null order by p.nome
        """, null, ct);

    public Task<Turno?> TurnoAbertoAsync(long entregadorId, CancellationToken ct) =>
        db.ObterAsync<Turno>("select id, inicio from entregador_turno where entregador_id = @entregadorId and fim is null", new { entregadorId }, ct);

    public Task IniciarTurnoAsync(long entregadorId, CancellationToken ct) =>
        db.ExecutarAsync("insert into entregador_turno (entregador_id) values (@entregadorId) on conflict do nothing", new { entregadorId }, ct);

    /// <summary>Fim do turno: a última posição já não serve para nada e é apagada.</summary>
    public Task EncerrarTurnoAsync(long entregadorId, CancellationToken ct) => db.ExecutarAsync("""
        update entregador_turno set fim = now() where entregador_id = @entregadorId and fim is null;
        delete from entregador_posicao x using entregador_turno t where t.id = x.turno_id and t.entregador_id = @entregadorId and t.fim is not null;
        """, new { entregadorId }, ct);

    public Task ConfirmarAvisoAsync(long entregadorId, CancellationToken ct) =>
        db.ExecutarAsync("update entregador set aviso_em = coalesce(aviso_em, now()) where pessoa_id = @entregadorId", new { entregadorId }, ct);

    /// <summary>Guarda só a mais nova: o mapa mostra onde o entregador está, não por onde passou.</summary>
    public Task GravarPosicaoAsync(long turnoId, LeituraGps l, CancellationToken ct) => db.ExecutarAsync("""
        insert into entregador_posicao (turno_id, registrada_em, latitude, longitude, precisao_m, velocidade)
        values (@turnoId, @RegistradaEm, @Latitude, @Longitude, @PrecisaoM, @Velocidade) on conflict do nothing;
        delete from entregador_posicao where turno_id = @turnoId and registrada_em < (select max(registrada_em) from entregador_posicao where turno_id = @turnoId);
        """, new { turnoId, RegistradaEm = l.RegistradaEm.ToUniversalTime(), l.Latitude, l.Longitude, l.PrecisaoM, l.Velocidade }, ct);

    public Task GravarRastreadorAsync(long entregadorId, string? hash, CancellationToken ct) =>
        db.ExecutarAsync("update entregador set rastreador_hash = @hash where pessoa_id = @entregadorId", new { entregadorId, hash }, ct);

    public Task<string?> RastreadorAsync(long entregadorId, CancellationToken ct) =>
        db.ObterAsync<string>("select rastreador_hash from entregador where pessoa_id = @entregadorId and ativo", new { entregadorId }, ct);

    public Task<IReadOnlyList<EntregaResumo>> EmRotaAsync(long entregadorId, CancellationToken ct) => db.ListarAsync<EntregaResumo>(
        $"select {EntregaRepository.Colunas} {EntregaRepository.Origem} where e.entregador_id = @entregadorId and e.status = 'EM_ROTA' order by e.prometida_para, e.venda_id", new { entregadorId }, ct);

    public Task<(int Entregues, decimal Repasse)> DesdeAsync(long entregadorId, DateTime inicio, CancellationToken ct) => db.ObterAsync<(int, decimal)>("""
        select count(*)::int, coalesce(sum(repasse), 0) from entrega where entregador_id = @entregadorId and status = 'ENTREGUE' and concluida_em >= @inicio
        """, new { entregadorId, inicio = inicio.ToUniversalTime() }, ct);

    public Task<IReadOnlyList<EntregaAAcertar>> AAcertarAsync(long entregadorId, CancellationToken ct) => db.ListarAsync<EntregaAAcertar>($"""
        select {EntregaRepository.Colunas} {EntregaRepository.Origem} where e.entregador_id = @entregadorId and e.status = 'ENTREGUE' and e.acerto_id is null order by e.concluida_em
        """, new { entregadorId }, ct);

    public async Task AcertarAsync(long entregadorId, long caixaId, long[] vendaIds, decimal recebido, decimal repasse, decimal adicional, long? tituloId, CancellationToken ct)
    {
        var id = await db.ValorAsync<long>("""
            insert into acerto_entrega (entregador_id, caixa_id, recebido, repasse, adicional, titulo_id, usuario_id)
            values (@entregadorId, @caixaId, @recebido, @repasse, @adicional, @tituloId, @usuarioId) returning id
            """, new { entregadorId, caixaId, recebido, repasse, adicional, tituloId, usuarioId = usuario.Id }, ct);
        await db.ExecutarAsync("update entrega set acerto_id = @id where venda_id = any(@vendaIds)", new { id, vendaIds }, ct);
    }

    public Task<RastreioLinha?> RastreioAsync(Guid token, CancellationToken ct) => db.ObterAsync<RastreioLinha>("""
        select e.venda_id, e.status, s.nome_fantasia as loja, s.telefone as telefone_loja, s.latitude as loja_latitude, s.longitude as loja_longitude, e.latitude, e.longitude, e.prometida_para,
               e.concluida_em, e.codigo, p.nome as entregador, g.latitude as entregador_latitude, g.longitude as entregador_longitude, g.registrada_em, e.avaliacao
          from entrega e cross join parametros_sistema s left join pessoa p on p.id = e.entregador_id
          left join entregador_turno t on t.entregador_id = e.entregador_id and t.fim is null
          left join lateral (select * from entregador_posicao x where x.turno_id = t.id order by x.registrada_em desc limit 1) g on true
         where e.token = @token
        """, new { token }, ct);

    public async Task<bool> AvaliarAsync(Guid token, int nota, string? comentario, CancellationToken ct) => await db.ExecutarAsync("""
        update entrega set avaliacao = @nota, comentario = @comentario where token = @token and status = 'ENTREGUE' and avaliacao is null and concluida_em > now() - interval '24 hours'
        """, new { token, nota, comentario = Sql.Nulo(comentario) }, ct) == 1;

    public async Task<int> EncerrarEsquecidosAsync(int horasDeTurno, CancellationToken ct)
    {
        var turnos = await db.ExecutarAsync("""
            update entregador_turno t set fim = greatest(t.inicio, coalesce((select max(x.registrada_em) from entregador_posicao x where x.turno_id = t.id and x.registrada_em <= now()), t.inicio))
             where t.fim is null and t.inicio < now() - make_interval(hours => @horasDeTurno)
               and not exists (select 1 from entrega e where e.entregador_id = t.entregador_id and e.status = 'EM_ROTA')
            """, new { horasDeTurno }, ct);
        await db.ExecutarAsync("delete from entregador_posicao x using entregador_turno t where t.id = x.turno_id and t.fim is not null", null, ct);
        return turnos;
    }
}
