-- Dados fictícios de demonstração. Só entram com Seed__Demo=true.
-- O histórico de vendas é sintético e não tem movimento de estoque: o saldo inicial entra como ajuste.

select setseed(0.42);

update parametros_sistema set razao_social = 'Cantina Demonstração Ltda.', nome_fantasia = 'Cantina Demonstração',
       cidade_id = (select id from cidade where nome = 'Presidente Prudente' and uf = 'SP');

-- ------------------------------------------------------------ produtos
create temp table d (codigo text, descricao text, tipo text, un text, custo numeric, venda numeric, saldo numeric, minimo numeric, grupo text) on commit drop;
insert into d values
 ('I001','Patinho em cubos',        'INSUMO','G',  0.0389,0,  8200, 5000,'Carnes'),
 ('I002','Acém moído',              'INSUMO','G',  0.0329,0,  6400, 4000,'Carnes'),
 ('I003','Bacon fatiado',           'INSUMO','G',  0.0420,0,  1100, 1500,'Carnes'),
 ('I004','Cebola',                  'INSUMO','G',  0.0049,0,  7300, 3000,'Hortifrúti'),
 ('I005','Alho',                    'INSUMO','G',  0.0280,0,   640,  300,'Hortifrúti'),
 ('I006','Alface americana',        'INSUMO','G',  0.0180,0,  1500, 1000,'Hortifrúti'),
 ('I007','Tomate',                  'INSUMO','G',  0.0079,0,  4200, 2000,'Hortifrúti'),
 ('I008','Creme de leite',          'INSUMO','ML', 0.0165,0,  5000, 3000,'Laticínios'),
 ('I009','Queijo cheddar fatiado',  'INSUMO','G',  0.0460,0,  1800, 2000,'Laticínios'),
 ('I010','Molho de tomate',         'INSUMO','G',  0.0110,0,  6000, 2000,'Mercearia'),
 ('I011','Champignon em conserva',  'INSUMO','G',  0.0420,0,  2400, 1000,'Mercearia'),
 ('I012','Mostarda',                'INSUMO','G',  0.0190,0,  1300,  500,'Mercearia'),
 ('I013','Maionese',                'INSUMO','G',  0.0135,0,  4500, 1500,'Mercearia'),
 ('I014','Óleo de soja',            'INSUMO','ML', 0.0080,0, 12600, 4000,'Mercearia'),
 ('I015','Sal refinado',            'INSUMO','G',  0.0025,0,  5000, 1000,'Mercearia'),
 ('I016','Arroz agulhinha tipo 1',  'INSUMO','G',  0.0058,0, 18000, 8000,'Mercearia'),
 ('I017','Batata palha',            'INSUMO','G',  0.0340,0,  3600, 1500,'Mercearia'),
 ('I018','Batata congelada palito', 'INSUMO','G',  0.0169,0, 14000, 6000,'Mercearia'),
 ('I019','Pão de hambúrguer brioche','INSUMO','UN',1.8500,0,    64,   40,'Mercearia'),
 ('M001','Coca-Cola lata 350 ml',   'MERCADORIA','UN',2.85,7.00, 96, 48,'Refrigerantes'),
 ('M002','Guaraná Antarctica lata 350 ml','MERCADORIA','UN',2.60,6.50, 41, 48,'Refrigerantes'),
 ('M003','Água mineral 500 ml',     'MERCADORIA','UN',1.20,4.50,110, 48,'Sucos e águas'),
 ('PP01','Estrogonofe de carne (base)','PRE_PREPARO','G',0.0337,0,3800,2000,'Pré-preparos'),
 ('PP02','Arroz branco cozido',     'PRE_PREPARO','G',0.0024,0,5200, 3000,'Pré-preparos'),
 ('PP03','Hambúrguer artesanal 160 g','PRE_PREPARO','UN',5.27,0,  38,   20,'Pré-preparos'),
 ('PP04','Molho da casa',           'PRE_PREPARO','G',0.0150,0, 900,  500,'Pré-preparos'),
 ('F001','Estrogonofe de carne',    'FICHA_TECNICA','UN',0,34.90,0,0,'Pratos'),
 ('F002','X-Burger da casa',        'FICHA_TECNICA','UN',0,26.90,0,0,'Lanches'),
 ('F003','X-Bacon',                 'FICHA_TECNICA','UN',0,31.90,0,0,'Lanches'),
 ('F004','Batata frita',            'FICHA_TECNICA','UN',0,18.90,0,0,'Lanches'),
 ('C001','Combo lanche',            'COMBO','UN',0,42.90,0,0,'Combos');

insert into produto (codigo_referencia, descricao, tipo, unidade_medida, preco_custo, preco_venda, estoque_atual, estoque_minimo, grupo_id)
select d.codigo, d.descricao, d.tipo, d.un, d.custo, d.venda, d.saldo, d.minimo, g.id from d join grupo g on g.descricao = d.grupo;
insert into produto_tributacao (produto_id) select id from produto;

insert into movimento_estoque (produto_id, tipo, origem, quantidade, saldo_apos, custo_unitario, motivo, usuario_id)
select id, 'ENTRADA', 'AJUSTE', estoque_atual, estoque_atual, preco_custo, 'Saldo inicial da demonstração', (select min(id) from usuario) from produto where estoque_atual > 0;

-- ------------------------------------------------------------ fichas técnicas
create temp table f (codigo text, rendimento numeric, porcoes int, tempo int, modo text) on commit drop;
insert into f values
 ('PP01',1900,19,50,E'Doure a carne em porções no óleo bem quente.\nRefogue a cebola e o alho na mesma panela.\nJunte o molho de tomate, a mostarda e o champignon e cozinhe por 15 minutos.\nDesligue o fogo e misture o creme de leite.'),
 ('PP02',2600,13,25,E'Refogue a cebola no óleo, junte o arroz lavado e escorrido.\nCubra com água fervente, salgue e cozinhe em fogo baixo até secar.'),
 ('PP03',10,10,20,E'Misture a carne gelada com o sal, sem sovar.\nPorcione em 160 g, modele e leve à geladeira por 1 hora.'),
 ('PP04',560,22,10,'Bata tudo até ficar homogêneo.'),
 ('F001',1,1,8,E'Aqueça a base do estrogonofe.\nSirva com o arroz e finalize com a batata palha.'),
 ('F002',1,1,12,E'Grelhe o hambúrguer por 3 minutos de cada lado e derreta o queijo.\nToste o pão e monte com molho, alface e tomate.'),
 ('F003',1,1,14,E'Grelhe o bacon até ficar crocante.\nMonte como o X-Burger e acrescente o bacon.'),
 ('F004',1,2,7,'Frite a 180 °C até dourar, escorra e salgue.');
insert into ficha_tecnica (produto_id, versao, rendimento, porcoes, tempo_preparo, modo_preparo, usuario_id)
select p.id, 1, f.rendimento, f.porcoes, f.tempo, f.modo, (select min(id) from usuario) from f join produto p on p.codigo_referencia = f.codigo;

insert into ficha_tecnica_item (ficha_id, produto_id, quantidade, unidade_medida, fator_correcao, ordem)
select ft.id, c.id, v.qtde, v.un, v.fc, v.ordem
  from (values
   ('PP01','I001',1,   'KG',1.15,1), ('PP01','I004',150, 'G',1.10,2), ('PP01','I005',20,'G',1.20,3), ('PP01','I014',30,'ML',1,4), ('PP01','I010',300,'G',1,5),
   ('PP01','I011',150, 'G',1,6),     ('PP01','I012',20,  'G',1,7),    ('PP01','I008',500,'ML',1,8), ('PP01','I015',12,'G',1,9),
   ('PP02','I016',1,   'KG',1,1),    ('PP02','I004',60,  'G',1.10,2), ('PP02','I014',30,'ML',1,3),  ('PP02','I015',15,'G',1,4),
   ('PP03','I002',1.6, 'KG',1,1),    ('PP03','I015',16,  'G',1,2),
   ('PP04','I013',500, 'G',1,1),     ('PP04','I012',50,  'G',1,2),    ('PP04','I005',10,'G',1.20,3),
   ('F001','PP01',100, 'G',1,1),     ('F001','PP02',200, 'G',1,2),    ('F001','I017',40,'G',1,3),
   ('F002','I019',1,  'UN',1,1),     ('F002','PP03',1,  'UN',1,2),    ('F002','I009',30,'G',1,3),    ('F002','PP04',25,'G',1,4), ('F002','I006',15,'G',1.30,5), ('F002','I007',40,'G',1.10,6),
   ('F003','I019',1,  'UN',1,1),     ('F003','PP03',1,  'UN',1,2),    ('F003','I009',30,'G',1,3),    ('F003','PP04',25,'G',1,4), ('F003','I003',50,'G',1,5),
   ('F004','I018',300,'G',1,1),      ('F004','I014',40, 'ML',1,2),    ('F004','I015',3,'G',1,3)
  ) as v (ficha, componente, qtde, un, fc, ordem)
  join produto p on p.codigo_referencia = v.ficha join ficha_tecnica ft on ft.produto_id = p.id
  join produto c on c.codigo_referencia = v.componente;

insert into combo_item (combo_id, etapa, etapa_descricao, produto_id, quantidade, valor_adicional)
select co.id, v.etapa, v.nome, p.id, 1, v.adicional
  from (values (1,'Lanche','F002',0), (1,'Lanche','F003',5), (2,'Acompanhamento','F004',0), (3,'Bebida','M001',0), (3,'Bebida','M002',0), (3,'Bebida','M003',0)) as v (etapa, nome, codigo, adicional)
  join produto p on p.codigo_referencia = v.codigo cross join (select id from produto where codigo_referencia = 'C001') co;

-- Os custos das fichas são calculados pela aplicação, pelo mesmo caminho do uso real.
insert into outbox_mensagem (id, tipo, conteudo)
select gen_random_uuid(), 'CustoProdutoAlterado', jsonb_build_object('ProdutoId', id) from produto where tipo in ('INSUMO', 'MERCADORIA');

-- ------------------------------------------------------------ pessoas
with nova as (
    insert into pessoa (natureza, nome, nome_fantasia, documento, endereco, numero, bairro, cep, cidade_id, email)
    values ('J','Distribuidora Exemplo de Alimentos Ltda.','Distribuidora Exemplo','11222333000181','Avenida do Comércio','1200','Distrito Industrial','19000000',
            (select id from cidade where nome = 'Presidente Prudente' and uf = 'SP'),'vendas@exemplo.com.br') returning id)
insert into fornecedor (pessoa_id, observacao) select id, 'Entrega às terças e quintas' from nova;

with novas as (
    insert into pessoa (natureza, nome, bairro, cidade_id)
    select 'F', v.nome, v.bairro, (select id from cidade where nome = 'Presidente Prudente' and uf = 'SP')
      from (values ('Marina Tavares','Centro'), ('Otávio Queiroz','Vila Formosa'), ('Lúcia Bittencourt','Jardim Paulista'), ('Renan Sakamoto','Centro'),
                   ('Beatriz Falcão','Jardim Paulista'), ('Caio Menezes','Parque do Povo')) as v (nome, bairro)
    returning id)
insert into cliente (pessoa_id) select id from novas;

-- ------------------------------------------------------------ 28 dias de vendas encerradas
insert into caixa (usuario_id, conta_corrente_id, aberto_em, fechado_em, fechado_por, valor_inicial, status)
select (select min(id) from usuario), (select id from conta_corrente where conta_caixa), dia + time '10:30', dia + time '23:00', (select min(id) from usuario), 200, 'CONCILIADO'
  from generate_series(current_date - 28, current_date - 1, interval '1 day') dia;

insert into venda (mesa_id, caixa_id, cliente_id, usuario_id, numero_pax, status, aberta_em, fechada_em)
select (select id from mesa order by id offset floor(random() * 12 + n * 0)::int limit 1), c.id,
       case when random() < 0.25 then (select pessoa_id from cliente order by pessoa_id offset floor(random() * 6 + n * 0)::int limit 1) end,
       c.usuario_id, 1 + floor(random() * 4)::int, 'FECHADA', t.inicio, t.inicio + interval '50 minutes'
  from caixa c
 cross join lateral generate_series(1, (case when extract(isodow from c.aberto_em) in (5, 6) then 26 when extract(isodow from c.aberto_em) = 1 then 11 else 16 end) + floor(random() * 5)::int) n
 cross join lateral (select date_trunc('day', c.aberto_em) + case when random() < 0.45 then time '11:40' else time '18:50' end + random() * interval '2 hours 30 minutes' + n * interval '0' as inicio) t;

insert into venda_item (venda_id, produto_id, quantidade, preco_unitario, custo_unitario, usuario_id, lancado_em)
select v.id, p.id, 1 + floor(random() * v.numero_pax)::int, p.preco_venda, x.custo, v.usuario_id, v.aberta_em
  from venda v
 cross join (values ('F001',5.23,0.42), ('F002',9.70,0.50), ('F003',11.10,0.34), ('F004',5.40,0.45), ('M001',2.85,0.62), ('M002',2.60,0.30), ('M003',1.20,0.28)) as x (codigo, custo, chance)
  join produto p on p.codigo_referencia = x.codigo
 where random() < x.chance or (x.codigo = 'F002' and v.id % 3 = 0);

delete from venda v where not exists (select 1 from venda_item i where i.venda_id = v.id);
update venda v set valor_total = (select sum(round(i.quantidade * i.preco_unitario, 2)) from venda_item i where i.venda_id = v.id);
update venda_item set quantidade_paga = quantidade;

insert into titulo (tipo, favorecido, descricao, data_emissao, data_vencimento, data_pagamento, valor_bruto, taxa_cartao, valor_pago, meio_pagamento_id, conta_corrente_id, caixa_id, venda_id, status)
select 'RECEBER', m.descricao, 'Venda ' || v.id, v.fechada_em::date, v.fechada_em::date + m.prazo_recebimento,
       case when v.fechada_em::date + m.prazo_recebimento <= current_date then v.fechada_em::date + m.prazo_recebimento end,
       v.valor_total, round(v.valor_total * m.taxa / 100, 2), case when v.fechada_em::date + m.prazo_recebimento <= current_date then v.valor_total end,
       m.id, m.conta_corrente_id, v.caixa_id, v.id, case when v.fechada_em::date + m.prazo_recebimento <= current_date then 'QUITADO' else 'ABERTO' end
  from venda v
  join lateral (select * from meio_pagamento where descricao = (array['Pix','Pix','Dinheiro','Visa débito','Mastercard débito','Visa crédito','Mastercard crédito'])[1 + (v.id * 7 % 7 + v.id % 7)::int % 7]) m on true;

update caixa c set valor_esperado = s.total, valor_informado = s.total
  from (select c2.id, c2.valor_inicial + coalesce(sum(t.valor_bruto) filter (where m.tipo = 'DINHEIRO'), 0) as total
          from caixa c2 left join titulo t on t.caixa_id = c2.id left join meio_pagamento m on m.id = t.meio_pagamento_id group by c2.id) s where s.id = c.id;

-- ------------------------------------------------------------ contas a pagar
insert into titulo (tipo, favorecido, descricao, data_emissao, data_vencimento, data_pagamento, valor_bruto, valor_pago, meio_pagamento_id, conta_corrente_id, status)
select 'PAGAR', v.favorecido, v.descricao, current_date - 30, current_date + v.dias, case when v.pago then current_date + v.dias end, v.valor, case when v.pago then v.valor end,
       m.id, m.conta_corrente_id, case when v.pago then 'QUITADO' else 'ABERTO' end
  from (values ('Imobiliária Exemplo','Aluguel do salão',-18,4200.00,true), ('Companhia de energia','Energia elétrica',-9,1386.42,true), ('Distribuidora Exemplo','Pedido semanal',-12,2875.30,true),
               ('Gás Exemplo','Botijões P45',-2,780.00,false), ('Distribuidora Exemplo','Pedido semanal',3,2640.90,false), ('Companhia de água','Água e esgoto',5,412.75,false),
               ('Contabilidade Exemplo','Honorários',9,890.00,false), ('Imobiliária Exemplo','Aluguel do salão',12,4200.00,false)) as v (favorecido, descricao, dias, valor, pago)
  join meio_pagamento m on m.descricao = 'Boleto / transferência';
