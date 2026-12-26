-- Entregas fictícias para a demonstração, no mesmo período das vendas de 0001.
-- Só entra em banco recém-criado: quem já usa o sistema com a demonstração não recebe vendas novas no meio das suas.
do $$
declare centro constant numeric[] := array[-22.1256, -51.3889];
begin
if (select aplicado_em < now() - interval '10 minutes' from schema_migration where nome = 'Sql/seeds/demo/0001_demonstracao.sql') then return; end if;
perform setseed(0.27);

update parametros_sistema set latitude = centro[1], longitude = centro[2];
insert into faixa_entrega (ate_km, taxa, minutos) values (2, 5, 40), (4, 8, 50), (7, 12, 65);

-- A senha é um valor impossível: a gerência define a senha antes do primeiro uso.
create temp table e on commit drop as
select n, nome, login, veiculo, placa, valor, null::bigint as pessoa_id, null::bigint as usuario_id
  from (values (1, 'Diego Nakamura', 'diego.demo', 'MOTO', 'EXE1A11', 7), (2, 'Jaqueline Prates', 'jaqueline.demo', 'MOTO', 'EXE2B22', 7), (3, 'Wesley Amorim', 'wesley.demo', 'BICICLETA', null, 6)) v (n, nome, login, veiculo, placa, valor);
insert into usuario (login, senha_hash, nivel) select login, 'definir', 'ENTREGADOR' from e;
update e set usuario_id = u.id from usuario u where u.login = e.login;
insert into pessoa (natureza, nome) select 'F', nome from e order by n;
update e set pessoa_id = p.id from pessoa p where p.nome = e.nome;
insert into telefone (pessoa_id, ddd, numero) select pessoa_id, '18', '90000000' || n from e;
insert into entregador (pessoa_id, usuario_id, veiculo, placa, valor_entrega) select pessoa_id, usuario_id, veiculo, placa, valor from e;

-- Dois entregadores por dia, no jantar.
insert into entregador_turno (entregador_id, inicio, fim)
select e.pessoa_id, date_trunc('day', c.aberto_em) + time '18:00' + random() * interval '20 minutes', date_trunc('day', c.aberto_em) + time '22:45' + random() * interval '10 minutes'
  from caixa c join e on (extract(day from c.aberto_em)::int + e.n) % 3 <> 0 where c.status = 'CONCILIADO';

-- Um plano por pedido: horários e lugar são sorteados uma vez e usados em todas as tabelas.
create temp table plano on commit drop as
select nextval(pg_get_serial_sequence('venda', 'id')) as id, p.*, p.inicio + p.preparo + p.espera as saida, p.inicio + p.preparo + p.espera + p.rota as chegada
  from (select c.id as caixa_id, c.usuario_id, t.entregador_id, n, date_trunc('day', c.aberto_em) + time '18:20' + random() * interval '3 hours' as inicio,
               (11 + random() * 12) * interval '1 minute' as preparo, (1 + random() * 7) * interval '1 minute' as espera, (6 + random() * 15) * interval '1 minute' as rota,
               random() as sorte, random() as nota, floor(random() * 6)::int as cliente, floor(random() * 5)::int as rua,
               round((centro[1] + (random() - .5) * .062)::numeric, 6) as latitude, round((centro[2] + (random() - .5) * .066)::numeric, 6) as longitude
          from caixa c join entregador_turno t on t.inicio::date = c.aberto_em::date
         cross join lateral generate_series(1, case when extract(isodow from c.aberto_em) in (5, 6, 7) then 6 else 3 end) n
         where c.status = 'CONCILIADO') p;
alter table plano add column km numeric, add column taxa numeric, add column prazo int;
update plano set km = round((6371 * 2 * asin(sqrt(power(sin(radians(latitude - centro[1]) / 2), 2) + cos(radians(latitude)) * cos(radians(centro[1])) * power(sin(radians(longitude - centro[2]) / 2), 2))))::numeric, 2);
update plano set taxa = f.taxa, prazo = f.minutos from faixa_entrega f where f.ate_km = (select min(ate_km) from faixa_entrega where ate_km >= plano.km);

insert into venda (id, caixa_id, cliente_id, usuario_id, numero_pax, status, aberta_em, fechada_em, canal, taxa_entrega) overriding system value
select id, caixa_id, (select pessoa_id from cliente order by pessoa_id offset plano.cliente limit 1), usuario_id, 0, case when sorte < .03 then 'CANCELADA' else 'FECHADA' end, inicio, chegada + interval '40 minutes', 'ENTREGA', taxa from plano;
insert into venda_item (venda_id, produto_id, quantidade, quantidade_paga, preco_unitario, custo_unitario, usuario_id, lancado_em)
select v.id, p.id, x.qtd, x.qtd, p.preco_venda, x.custo, v.usuario_id, v.inicio
  from plano v join (values ('F001', 5.23, 0, 1), ('F002', 9.70, 1, 2), ('F003', 11.10, 2, 1), ('F004', 5.40, 1, 1), ('M001', 2.85, 0, 2), ('M001', 2.85, 2, 1)) as x (codigo, custo, resto, qtd) on v.id % 3 = x.resto
  join produto p on p.codigo_referencia = x.codigo where v.sorte >= .03;
update venda v set valor_total = v.taxa_entrega + (select sum(i.quantidade * i.preco_unitario) from venda_item i where i.venda_id = v.id) from plano p where p.id = v.id and p.sorte >= .03;

insert into titulo (tipo, favorecido, descricao, data_emissao, data_vencimento, data_pagamento, valor_bruto, taxa_cartao, valor_pago, meio_pagamento_id, conta_corrente_id, caixa_id, venda_id, status)
select 'RECEBER', m.descricao, 'Venda ' || v.id, v.fechada_em::date, v.fechada_em::date + m.prazo_recebimento, case when v.fechada_em::date + m.prazo_recebimento <= current_date then v.fechada_em::date + m.prazo_recebimento end,
       v.valor_total, round(v.valor_total * m.taxa / 100, 2), case when v.fechada_em::date + m.prazo_recebimento <= current_date then v.valor_total end, m.id, m.conta_corrente_id, v.caixa_id, v.id,
       case when v.fechada_em::date + m.prazo_recebimento <= current_date then 'QUITADO' else 'ABERTO' end
  from venda v join plano p on p.id = v.id and p.sorte >= .03 join meio_pagamento m on m.descricao = case when v.id % 3 = 0 then 'Visa crédito' else 'Pix' end;

-- Repasse do dia, por Pix.
insert into titulo (tipo, favorecido, descricao, data_emissao, data_vencimento, data_pagamento, valor_bruto, valor_pago, meio_pagamento_id, conta_corrente_id, status)
select 'PAGAR', e.nome, 'Entregas ' || to_char(p.inicio::date, 'DD/MM'), p.inicio::date, p.inicio::date, p.inicio::date, count(*) * e.valor, count(*) * e.valor, m.id, m.conta_corrente_id, 'QUITADO'
  from plano p join e on e.pessoa_id = p.entregador_id join meio_pagamento m on m.descricao = 'Pix' where p.sorte >= .03 group by e.nome, e.valor, p.inicio::date, m.id, m.conta_corrente_id;
insert into acerto_entrega (entregador_id, caixa_id, recebido, repasse, titulo_id, usuario_id, criado_em)
select p.entregador_id, p.caixa_id, 0, t.valor_bruto, t.id, p.usuario_id, max(p.chegada) + interval '10 minutes'
  from plano p join e on e.pessoa_id = p.entregador_id join titulo t on t.tipo = 'PAGAR' and t.favorecido = e.nome and t.data_emissao = p.inicio::date where p.sorte >= .03 group by p.entregador_id, p.caixa_id, t.valor_bruto, t.id, p.usuario_id;

insert into entrega (venda_id, status, destinatario, telefone, endereco, numero, bairro, cidade, uf, latitude, longitude, distancia_km, prometida_para, pronta_em, saiu_em, concluida_em, entregador_id, repasse, tentativas,
                     codigo, com_codigo, motivo, avaliacao, comentario, acerto_id)
select p.id, case when p.sorte < .03 then 'CANCELADA' else 'ENTREGUE' end, c.nome, '1890000100' || p.cliente, 'Rua Fictícia ' || (p.rua + 1), (100 + p.id % 900)::text,
       (array['Centro', 'Vila Formosa', 'Jardim Paulista', 'Parque do Povo', 'Jardim Aviação'])[p.rua + 1], 'Presidente Prudente', 'SP', p.latitude, p.longitude, p.km,
       p.inicio + p.prazo * interval '1 minute', p.inicio + p.preparo, p.saida, p.chegada, p.entregador_id, case when p.sorte < .03 then 0 else e.valor end, case when p.sorte > .96 then 2 else 1 end,
       lpad((p.id * 7919 % 10000)::text, 4, '0'), p.sorte > .15, case when p.sorte < .03 then 'Ninguém atendeu' end,
       case when p.sorte >= .03 and p.nota < .35 then case when p.nota < .02 then 2 when p.nota < .05 then 3 when p.nota < .13 then 4 else 5 end end, null, a.id
  from plano p join e on e.pessoa_id = p.entregador_id join venda v on v.id = p.id join pessoa c on c.id = v.cliente_id
  left join acerto_entrega a on a.entregador_id = p.entregador_id and a.caixa_id = p.caixa_id and p.sorte >= .03;
end $$;
