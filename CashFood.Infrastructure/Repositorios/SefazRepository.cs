using CashFood.Application.Notas;

namespace CashFood.Infrastructure.Repositorios;

public sealed class SefazRepository(SessaoDb db, IServiceProvider servicos) : ISefazRepository
{
    private const string Colunas = """
        d.chave_acesso, d.emitente_documento, d.emitente, d.numero_nota, d.serie, d.data_emissao, d.valor_total, d.situacao, d.ciencia_em, d.xml is not null as tem_xml,
        case when i.status = 'PENDENTE' then i.id end as importacao_id, n.id as nota_fiscal_id
        """;
    private const string Origem = "from nfe_destinada d left join nfe_importacao i on i.chave_acesso = d.chave_acesso left join nota_fiscal n on n.chave_acesso = d.chave_acesso";

    public Task<CertificadoGuardado?> CertificadoAsync(CancellationToken ct) =>
        db.ObterAsync<CertificadoGuardado>("select titular, documento, valido_ate, enviado_em, conteudo from certificado_digital", null, ct);

    // O serviço de hora em hora usa este repositório sem usuário; só o envio do certificado precisa de um.
    public Task SalvarCertificadoAsync(DadosCertificado d, byte[] conteudo, CancellationToken ct) => db.ExecutarAsync("""
        insert into certificado_digital (titular, documento, valido_ate, conteudo, usuario_id) values (@Titular, @Documento, @ValidoAte, @conteudo, @usuarioId)
        on conflict (id) do update set titular = excluded.titular, documento = excluded.documento, valido_ate = excluded.valido_ate, conteudo = excluded.conteudo,
               usuario_id = excluded.usuario_id, enviado_em = now()
        """, new { d.Titular, d.Documento, ValidoAte = d.ValidoAte.UtcDateTime, conteudo, usuarioId = ((IUsuarioAtual)servicos.GetService(typeof(IUsuarioAtual))!).Id }, ct);

    public async Task<bool> RemoverCertificadoAsync(CancellationToken ct) => await db.ExecutarAsync("delete from certificado_digital", null, ct) == 1;

    public async Task<SincroniaSefaz> SincroniaAsync(CancellationToken ct) =>
        (await db.ObterAsync<SincroniaSefaz>("select ultima_consulta, proxima_consulta, bloqueado_ate, situacao from sefaz_sincronia", null, ct))!;

    public Task<long?> ReservarConsultaAsync(string documento, AmbienteSefaz ambiente, CancellationToken ct) => db.ObterAsync<long?>("""
        update sefaz_sincronia
           set ult_nsu = case when documento = @documento and ambiente = @ambiente then ult_nsu else 0 end,
               documento = @documento, ambiente = @ambiente, ultima_consulta = now(), proxima_consulta = now() + interval '61 minutes'
         where proxima_consulta <= now() or documento is distinct from @documento or ambiente is distinct from @ambiente
        returning ult_nsu
        """, new { documento, ambiente = ambiente.ToString() }, ct);

    public Task RegistrarConsultaAsync(long ultNsu, TimeSpan proxima, string situacao, CancellationToken ct) => db.ExecutarAsync(
        "update sefaz_sincronia set ult_nsu = @ultNsu, proxima_consulta = now() + make_interval(secs => @segundos), situacao = left(@situacao, 300)",
        new { ultNsu, segundos = proxima.TotalSeconds, situacao }, ct);

    public Task BloquearAsync(TimeSpan tempo, CancellationToken ct) => db.ExecutarAsync("""
        update sefaz_sincronia set bloqueado_ate = now() + make_interval(secs => @segundos),
               proxima_consulta = greatest(proxima_consulta, now() + make_interval(secs => @segundos))
        """, new { segundos = tempo.TotalSeconds }, ct);

    public async Task<bool> ReservarChaveAsync(int limite, CancellationToken ct)
    {
        await db.ExecutarAsync("delete from sefaz_consulta_chave where feita_em < now() - interval '1 day'", null, ct);
        return await db.ExecutarAsync("""
            insert into sefaz_consulta_chave select where (select count(*) from sefaz_consulta_chave where feita_em > now() - interval '1 hour') < @limite
            """, new { limite }, ct) == 1;
    }

    public Task GuardarResumoAsync(ResumoNfe r, CancellationToken ct) => db.ExecutarAsync("""
        insert into nfe_destinada (chave_acesso, emitente_documento, emitente, numero_nota, serie, data_emissao, valor_total, situacao)
        values (@Chave, @EmitenteDocumento, @Emitente, @Numero, @Serie, @DataEmissao, @Valor, @situacao)
        on conflict (chave_acesso) do update set situacao = case when nfe_destinada.situacao = 'CANCELADA' then 'CANCELADA' else excluded.situacao end
        """, new { r.Chave, r.EmitenteDocumento, r.Emitente, r.Numero, r.Serie, r.DataEmissao, r.Valor, situacao = r.Situacao.ToString() }, ct);

    // Receber o XML completo prova que há manifestação registrada, mesmo que feita fora do CashFood.
    public Task GuardarNotaAsync(NfeDocumento n, string xml, CancellationToken ct) => db.ExecutarAsync("""
        insert into nfe_destinada (chave_acesso, emitente_documento, emitente, numero_nota, serie, data_emissao, valor_total, xml, ciencia_em)
        values (@Chave, @documento, @emitente, @Numero, @Serie, @DataEmissao, @ValorNota, @xml, now())
        on conflict (chave_acesso) do update set xml = excluded.xml, ciencia_em = coalesce(nfe_destinada.ciencia_em, now())
        """, new { n.Chave, documento = n.Emitente.Documento, emitente = n.Emitente.RazaoSocial, n.Numero, n.Serie, n.DataEmissao, n.ValorNota, xml }, ct);

    public Task MarcarCanceladaAsync(string chave, CancellationToken ct) => db.ExecutarAsync("update nfe_destinada set situacao = 'CANCELADA' where chave_acesso = @chave", new { chave }, ct);

    public Task MarcarCienciaAsync(string chave, CancellationToken ct) => db.ExecutarAsync("update nfe_destinada set ciencia_em = now() where chave_acesso = @chave", new { chave }, ct);

    public Task<bool> CanceladaAsync(string chave, CancellationToken ct) => db.ValorAsync<bool>(
        "select exists (select 1 from nfe_destinada where chave_acesso = @chave and situacao = 'CANCELADA')", new { chave }, ct);

    public Task<NotaDestinada?> NotaAsync(string chave, CancellationToken ct) => db.ObterAsync<NotaDestinada>($"select {Colunas} {Origem} where d.chave_acesso = @chave", new { chave }, ct);

    public Task<string?> XmlAsync(string chave, CancellationToken ct) => db.ObterAsync<string>("select xml from nfe_destinada where chave_acesso = @chave", new { chave }, ct);

    public Task<Pagina<NotaDestinada>> ListarAsync(string? busca, bool todas, Paginacao pagina, CancellationToken ct) => db.PaginarAsync<NotaDestinada>(Colunas, $"""
        {Origem}
        where (@todas or (n.id is null and d.situacao = 'AUTORIZADA'))
          and (@busca::text is null or normalizar(d.emitente) like normalizar(@busca) or d.emitente_documento like @busca or d.chave_acesso = @exato or d.numero_nota = ltrim(@exato, '0'))
        """, "d.data_emissao desc, d.chave_acesso", new DynamicParameters(new { todas, busca = Sql.Contem(busca), exato = busca?.Replace(".", "").Replace(" ", "") ?? "" }), pagina, ct);
}
