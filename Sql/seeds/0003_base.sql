-- Dados mínimos para operar. Nenhum usuário é criado aqui: o administrador inicial
-- vem da configuração (Seed__AdminSenha), para que nenhuma senha fique no repositório.

insert into parametros_sistema (razao_social, nome_fantasia) values ('Meu Restaurante Ltda.', 'Meu Restaurante');

insert into conta_corrente (descricao, conta_caixa) values ('Caixa da loja', true);
insert into conta_corrente (descricao) values ('Conta bancária');

insert into meio_pagamento (descricao, tipo, prazo_recebimento, max_parcelas, taxa, conta_corrente_id)
select v.descricao, v.tipo, v.prazo, v.parcelas, v.taxa, c.id
  from (values ('Dinheiro',               'DINHEIRO',        0, 1, 0.00,  'Caixa da loja'),
               ('Pix',                    'PIX',             0, 1, 0.00,  'Conta bancária'),
               ('Boleto / transferência', 'PIX',             0, 1, 0.00,  'Conta bancária'),
               ('Visa débito',            'CARTAO_DEBITO',   1, 1, 1.49,  'Conta bancária'),
               ('Mastercard débito',      'CARTAO_DEBITO',   1, 1, 1.49,  'Conta bancária'),
               ('Visa crédito',           'CARTAO_CREDITO', 30, 3, 3.19,  'Conta bancária'),
               ('Mastercard crédito',     'CARTAO_CREDITO', 30, 3, 3.19,  'Conta bancária')
       ) as v (descricao, tipo, prazo, parcelas, taxa, conta)
  join conta_corrente c on c.descricao = v.conta;

insert into categoria (descricao) values ('Cardápio'), ('Bebidas'), ('Insumos'), ('Produção interna');

insert into grupo (descricao, categoria_id)
select v.grupo, c.id
  from (values ('Pratos', 'Cardápio'), ('Lanches', 'Cardápio'), ('Combos', 'Cardápio'),
               ('Refrigerantes', 'Bebidas'), ('Sucos e águas', 'Bebidas'),
               ('Carnes', 'Insumos'), ('Hortifrúti', 'Insumos'), ('Mercearia', 'Insumos'), ('Laticínios', 'Insumos'),
               ('Pré-preparos', 'Produção interna')) as v (grupo, categoria)
  join categoria c on c.descricao = v.categoria;

insert into mesa (numero, capacidade)
select n, case when n <= 8 then 4 when n <= 10 then 2 else 6 end from generate_series(1, 12) n;
