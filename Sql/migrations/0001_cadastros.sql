-- Cadastros de base: localidades, pessoas, usuários, produtos, contas e parâmetros.

create extension if not exists pg_trgm;
create extension if not exists unaccent;

-- unaccent() é STABLE; a versão IMMUTABLE permite usá-la em índice de busca.
create function normalizar(texto text) returns text
    language sql immutable parallel safe strict
    as $$ select lower(public.unaccent('public.unaccent'::regdictionary, texto)) $$;

create table estado (
    uf   char(2) primary key,
    nome varchar(60) not null
);

create table cidade (
    id   integer primary key,              -- código IBGE: é o cMun da NF-e
    nome varchar(100) not null,
    uf   char(2) not null references estado (uf)
);
create index ix_cidade_uf_nome on cidade (uf, nome);

create table banco (
    id   integer primary key,              -- código de compensação
    nome varchar(120) not null
);

-- Supertipo de cliente, funcionário e fornecedor.
create table pessoa (
    id                 bigint generated always as identity primary key,
    natureza           char(1) not null check (natureza in ('F', 'J')),
    nome               varchar(150) not null,       -- razão social quando PJ
    nome_fantasia      varchar(150),
    documento          varchar(14),                 -- CPF ou CNPJ (alfanumérico desde 2026), sem máscara
    rg                 varchar(20),
    inscricao_estadual varchar(20),
    sexo               varchar(10) check (sexo in ('FEMININO', 'MASCULINO')),
    data_nascimento    date,
    endereco           varchar(150),
    numero             varchar(10),
    complemento        varchar(80),
    bairro             varchar(80),
    cep                varchar(8),
    cidade_id          integer references cidade (id),
    email              varchar(150),
    criado_em          timestamptz not null default now(),
    atualizado_em      timestamptz not null default now()
);
create unique index ux_pessoa_documento on pessoa (documento) where documento is not null;
create index ix_pessoa_nome_busca on pessoa using gin (normalizar(nome) gin_trgm_ops);
create index ix_pessoa_cidade on pessoa (cidade_id);

create table telefone (
    id        bigint generated always as identity primary key,
    pessoa_id bigint not null references pessoa (id) on delete cascade,
    ddd       varchar(2) not null,
    numero    varchar(9) not null,
    operadora varchar(20)
);
create index ix_telefone_pessoa on telefone (pessoa_id);

create table cliente (
    pessoa_id  bigint primary key references pessoa (id),
    observacao text,
    ativo      boolean not null default true
);

create table fornecedor (
    pessoa_id  bigint primary key references pessoa (id),
    observacao text,
    ativo      boolean not null default true
);

create table funcionario (
    pessoa_id           bigint primary key references pessoa (id),
    ctps                varchar(20),
    salario_inicial     numeric(12, 2) not null default 0 check (salario_inicial >= 0),
    salario_atual       numeric(12, 2) not null default 0 check (salario_atual >= 0),
    vale_refeicao_dia   numeric(8, 2) not null default 0 check (vale_refeicao_dia >= 0),
    vale_transporte_dia numeric(8, 2) not null default 0 check (vale_transporte_dia >= 0),
    data_admissao       date not null,
    data_demissao       date,
    ativo               boolean not null default true,
    check (data_demissao is null or data_demissao >= data_admissao)
);

create table usuario (
    id             bigint generated always as identity primary key,
    login          varchar(50) not null,
    senha_hash     varchar(200) not null,
    nivel          varchar(20) not null check (nivel in ('ADMINISTRADOR', 'GERENTE', 'ATENDENTE')),
    funcionario_id bigint unique references funcionario (pessoa_id),
    ativo          boolean not null default true,
    criado_em      timestamptz not null default now()
);
create unique index ux_usuario_login on usuario (lower(login));

create table categoria (
    id        bigint generated always as identity primary key,
    descricao varchar(80) not null unique
);

create table grupo (
    id           bigint generated always as identity primary key,
    descricao    varchar(80) not null,
    categoria_id bigint not null references categoria (id),
    unique (categoria_id, descricao)
);

-- Código automático quando o usuário não informa um.
create sequence produto_codigo_seq start 1001;

create table produto (
    id                bigint generated always as identity primary key,
    codigo_referencia varchar(30) not null unique,
    descricao         varchar(150) not null,
    gtin              varchar(14),
    tipo              varchar(20) not null
                      check (tipo in ('INSUMO', 'MERCADORIA', 'PRE_PREPARO', 'FICHA_TECNICA', 'COMBO')),
    unidade_medida    varchar(4) not null check (unidade_medida in ('KG', 'G', 'MG', 'L', 'ML', 'CM', 'UN')),
    qtde_embalagem    numeric(14, 4) not null default 1 check (qtde_embalagem > 0),
    ncm               varchar(8),
    preco_custo       numeric(14, 6) not null default 0 check (preco_custo >= 0),  -- médio, por unidade_medida
    preco_venda       numeric(14, 2) not null default 0 check (preco_venda >= 0),
    estoque_atual     numeric(16, 4) not null default 0 check (estoque_atual >= 0),
    estoque_minimo    numeric(16, 4) not null default 0 check (estoque_minimo >= 0),
    grupo_id          bigint not null references grupo (id),
    ativo             boolean not null default true,
    criado_em         timestamptz not null default now(),
    atualizado_em     timestamptz not null default now(),
    -- ficha técnica e combo não têm saldo: a venda explode a composição
    check (tipo not in ('FICHA_TECNICA', 'COMBO') or estoque_atual = 0)
);
create index ix_produto_descricao_busca on produto using gin (normalizar(descricao) gin_trgm_ops);
create index ix_produto_grupo on produto (grupo_id);
create index ix_produto_tipo_descricao on produto (tipo, descricao) where ativo;
create index ix_produto_gtin on produto (gtin) where gtin is not null;
create index ix_produto_estoque_baixo on produto (id) where ativo and estoque_atual < estoque_minimo;

-- 1:1 com produto. Códigos em texto: como número perderiam o zero à esquerda.
create table produto_tributacao (
    produto_id          bigint primary key references produto (id) on delete cascade,
    percentual_pis      numeric(7, 4) not null default 0 check (percentual_pis >= 0),
    cst_pis             varchar(3),
    cfop                varchar(4),
    cst_cofins          varchar(3),
    percentual_cofins   numeric(7, 4) not null default 0 check (percentual_cofins >= 0),
    csosn               varchar(4),
    aliquota_csosn      numeric(7, 4) not null default 0 check (aliquota_csosn >= 0),
    cest                varchar(7),
    aliquota_icms       numeric(7, 4) not null default 0 check (aliquota_icms >= 0),
    aliquota_federal    numeric(7, 4) not null default 0 check (aliquota_federal >= 0),
    aliquota_estadual   numeric(7, 4) not null default 0 check (aliquota_estadual >= 0),
    aliquota_municipal  numeric(7, 4) not null default 0 check (aliquota_municipal >= 0),
    situacao_tributaria varchar(30) not null default 'TRIBUTADO'
        check (situacao_tributaria in ('NAO_INCIDENTE', 'SERVICO', 'SUBSTITUICAO_TRIBUTARIA', 'ISENTO', 'TRIBUTADO'))
);

create table conta_corrente (
    id            bigint generated always as identity primary key,
    descricao     varchar(80) not null unique,
    agencia       varchar(10),
    conta         varchar(20),
    banco_id      integer references banco (id),
    conta_caixa   boolean not null default false,
    saldo_inicial numeric(14, 2) not null default 0,
    ativo         boolean not null default true
);

create table meio_pagamento (
    id                bigint generated always as identity primary key,
    descricao         varchar(80) not null unique,
    tipo              varchar(20) not null
                      check (tipo in ('DINHEIRO', 'PIX', 'CARTAO_DEBITO', 'CARTAO_CREDITO', 'CHEQUE')),
    prazo_recebimento integer not null default 0 check (prazo_recebimento >= 0),  -- dias
    max_parcelas      integer not null default 1 check (max_parcelas between 1 and 24),
    taxa              numeric(7, 4) not null default 0 check (taxa >= 0 and taxa < 100),
    conta_corrente_id bigint not null references conta_corrente (id),
    ativo             boolean not null default true,
    check (tipo <> 'DINHEIRO' or (prazo_recebimento = 0 and max_parcelas = 1))
);
create index ix_meio_pagamento_conta on meio_pagamento (conta_corrente_id);

create table mesa (
    id         bigint generated always as identity primary key,
    numero     integer not null unique check (numero > 0),
    capacidade integer not null default 4 check (capacidade > 0),
    ativo      boolean not null default true
);

-- Linha única com os dados do estabelecimento.
create table parametros_sistema (
    id                 smallint primary key default 1 check (id = 1),
    razao_social       varchar(150) not null,
    nome_fantasia      varchar(150) not null,
    cnpj               varchar(14),
    inscricao_estadual varchar(20),
    email              varchar(150),
    telefone           varchar(20),
    endereco           varchar(150),
    numero             varchar(10),
    complemento        varchar(80),
    bairro             varchar(80),
    cep                varchar(8),
    cidade_id          integer references cidade (id),
    logo               bytea,
    cmv_alvo           numeric(5, 2) not null default 30 check (cmv_alvo > 0 and cmv_alvo < 100)
);
