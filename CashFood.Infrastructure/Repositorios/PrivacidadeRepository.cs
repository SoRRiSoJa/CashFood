using CashFood.Application.Privacidade;
using CashFood.Infrastructure.Entregas;
using Microsoft.Extensions.Options;

namespace CashFood.Infrastructure.Repositorios;

public sealed class PrivacidadeRepository(SessaoDb db, IUsuarioAtual usuario, IOptions<EntregaOpcoes> opcoes) : IPrivacidadeRepository
{
    // Bairro, cidade e distância continuam: servem aos relatórios e, sozinhos, não apontam uma pessoa.
    private const string LimparEntrega = """
        update entrega set destinatario = 'Cliente anonimizado', telefone = '0000000000', cep = null, endereco = 'Removido', numero = null, complemento = null, referencia = null,
               latitude = null, longitude = null, motivo = null, comentario = null, token = gen_random_uuid(), anonimizada_em = now()
        """;

    private const string OutroPapel = """
        (exists (select 1 from funcionario x where x.pessoa_id = p.id) or exists (select 1 from fornecedor x where x.pessoa_id = p.id) or exists (select 1 from entregador x where x.pessoa_id = p.id))
        """;

    public async Task<AvisoPrivacidade> AvisoAsync(CancellationToken ct) => (await db.ObterAsync<AvisoPrivacidade>(
        "select nome_fantasia as loja, razao_social, cnpj, email, telefone, @dias as dias_de_endereco from parametros_sistema", new { dias = opcoes.Value.DiasDeEndereco }, ct))!;

    public Task<SituacaoTitular?> SituacaoAsync(long pessoaId, CancellationToken ct) => db.ObterAsync<SituacaoTitular>($"""
        select p.nome, p.anonimizada_em is not null as anonimizada, {OutroPapel} as contrato,
               exists (select 1 from venda v left join entrega e on e.venda_id = v.id where v.cliente_id = p.id and (v.status = 'ABERTA' or e.status in ('PREPARO', 'PRONTA', 'EM_ROTA', 'NAO_ENTREGUE'))) as em_atendimento
          from pessoa p where p.id = @pessoaId for update of p
        """, new { pessoaId }, ct);

    public Task<string> ExportarAsync(long pessoaId, CancellationToken ct) => db.ValorAsync<string>("""
        select jsonb_pretty(jsonb_strip_nulls(jsonb_build_object(
            'cadastro', to_jsonb(p) - 'id' - 'cidade_id' - 'anonimizada_em' || jsonb_build_object('cidade', (select c.nome || '/' || c.uf from cidade c where c.id = p.cidade_id)),
            'telefones', (select jsonb_agg(t.ddd || t.numero) from telefone t where t.pessoa_id = p.id),
            'cliente', (select to_jsonb(c) - 'pessoa_id' from cliente c where c.pessoa_id = p.id),
            'fornecedor', (select to_jsonb(f) - 'pessoa_id' from fornecedor f where f.pessoa_id = p.id),
            'contrato_de_trabalho', (select to_jsonb(f) - 'pessoa_id' from funcionario f where f.pessoa_id = p.id),
            'entregador', (select jsonb_build_object('veiculo', e.veiculo, 'placa', e.placa, 'valor_por_entrega', e.valor_entrega, 'usuario', u.login, 'leu_o_aviso_em', e.aviso_em,
                    'turnos', (select jsonb_agg(jsonb_build_object('inicio', t.inicio, 'fim', t.fim) order by t.inicio) from entregador_turno t where t.entregador_id = p.id),
                    'ultima_posicao', (select jsonb_build_object('latitude', x.latitude, 'longitude', x.longitude, 'em', x.registrada_em)
                        from entregador_posicao x join entregador_turno t on t.id = x.turno_id where t.entregador_id = p.id order by x.registrada_em desc limit 1),
                    'acertos', (select jsonb_agg(jsonb_build_object('em', a.criado_em, 'recebido', a.recebido, 'repasse', a.repasse, 'adicional', a.adicional) order by a.id) from acerto_entrega a where a.entregador_id = p.id))
                from entregador e join usuario u on u.id = e.usuario_id where e.pessoa_id = p.id),
            'compras', (select jsonb_agg(jsonb_build_object('numero', v.id, 'em', v.aberta_em, 'canal', v.canal, 'situacao', v.status, 'total', v.valor_total,
                    'itens', (select jsonb_agg(jsonb_strip_nulls(jsonb_build_object('produto', d.descricao, 'quantidade', i.quantidade, 'observacao', i.observacao)) order by i.id)
                        from venda_item i join produto d on d.id = i.produto_id where i.venda_id = v.id),
                    'entrega', (select jsonb_build_object('destinatario', e.destinatario, 'telefone', e.telefone, 'cep', e.cep, 'endereco', e.endereco, 'numero', e.numero, 'complemento', e.complemento,
                        'bairro', e.bairro, 'cidade', e.cidade, 'uf', e.uf, 'referencia', e.referencia, 'latitude', e.latitude, 'longitude', e.longitude, 'motivo', e.motivo, 'avaliacao', e.avaliacao, 'comentario', e.comentario)
                        from entrega e where e.venda_id = v.id)) order by v.id)
                from venda v where v.cliente_id = p.id)
        ))) from pessoa p where p.id = @pessoaId
        """, new { pessoaId }, ct)!;

    public async Task<long[]> ClientesInativosAsync(int meses, CancellationToken ct) => [.. await db.ListarAsync<long>($"""
        select p.id from cliente c join pessoa p on p.id = c.pessoa_id
         where p.anonimizada_em is null and p.criado_em < now() - make_interval(months => @meses) and not {OutroPapel}
           and not exists (select 1 from venda v where v.cliente_id = p.id and (v.aberta_em > now() - make_interval(months => @meses) or v.status = 'ABERTA'))
         order by p.id
        """, new { meses }, ct)];

    public Task AnonimizarAsync(long[] pessoaIds, CancellationToken ct) => db.ExecutarAsync($"""
        update pessoa set natureza = 'F', nome = 'Cliente anonimizado', nome_fantasia = null, documento = null, rg = null, inscricao_estadual = null, sexo = null, data_nascimento = null, endereco = null,
               numero = null, complemento = null, cep = null, email = null, atualizado_em = now(), anonimizada_em = now() where id = any(@pessoaIds);
        delete from telefone where pessoa_id = any(@pessoaIds);
        update cliente set observacao = null, ativo = false where pessoa_id = any(@pessoaIds);
        update venda_item set observacao = null where observacao is not null and venda_id in (select id from venda where cliente_id = any(@pessoaIds));
        {LimparEntrega} where anonimizada_em is null and venda_id in (select id from venda where cliente_id = any(@pessoaIds));
        """, new { pessoaIds }, ct);

    public Task<int> AnonimizarEntregasAntigasAsync(CancellationToken ct) => db.ExecutarAsync($"""
        {LimparEntrega} where anonimizada_em is null and status in ('ENTREGUE', 'CANCELADA') and concluida_em < now() - make_interval(days => @dias)
        """, new { dias = opcoes.Value.DiasDeEndereco }, ct);

    public Task RegistrarAsync(OperacaoPrivacidade operacao, long? pessoaId, int quantidade, CancellationToken ct) => db.ExecutarAsync(
        "insert into privacidade_registro (operacao, pessoa_id, usuario_id, quantidade) values (@operacao, @pessoaId, @usuarioId, @quantidade)",
        new { operacao = operacao.ToString(), pessoaId, usuarioId = operacao == OperacaoPrivacidade.PRAZO_VENCIDO ? (long?)null : usuario.Id, quantidade }, ct);

    public Task<IReadOnlyList<RegistroPrivacidade>> RegistrosAsync(CancellationToken ct) => db.ListarAsync<RegistroPrivacidade>("""
        select r.operacao, r.pessoa_id, u.login as usuario, r.quantidade, r.criado_em from privacidade_registro r left join usuario u on u.id = r.usuario_id order by r.criado_em desc, r.id desc limit 50
        """, null, ct);
}
