-- Ficha técnica (BOM recursiva e versionada), produção de pré-preparo e combos.

create table ficha_tecnica (
    id             bigint generated always as identity primary key,
    produto_id     bigint not null references produto (id),
    versao         integer not null check (versao > 0),
    rendimento     numeric(14, 4) not null check (rendimento > 0),   -- na unidade do produto
    porcoes        integer check (porcoes > 0),
    tempo_preparo  integer check (tempo_preparo >= 0),               -- minutos
    modo_preparo   text,
    custo_total    numeric(14, 4) not null default 0 check (custo_total >= 0),
    ativo          boolean not null default true,
    usuario_id     bigint references usuario (id),
    criado_em      timestamptz not null default now(),
    unique (produto_id, versao)
);
-- no máximo uma versão vigente por produto
create unique index ux_ficha_tecnica_vigente on ficha_tecnica (produto_id) where ativo;

create table ficha_tecnica_item (
    id             bigint generated always as identity primary key,
    ficha_id       bigint not null references ficha_tecnica (id) on delete cascade,
    produto_id     bigint not null references produto (id),
    quantidade     numeric(14, 4) not null check (quantidade > 0),   -- líquida
    unidade_medida varchar(4) not null check (unidade_medida in ('KG', 'G', 'MG', 'L', 'ML', 'CM', 'UN')),
    fator_correcao numeric(6, 3) not null default 1 check (fator_correcao >= 1), -- peso bruto / peso líquido
    custo          numeric(14, 4) not null default 0 check (custo >= 0),
    ordem          integer not null,
    unique (ficha_id, produto_id)
);
create index ix_ficha_item_produto on ficha_tecnica_item (produto_id);  -- "onde é usado"

create table producao (
    id                  bigint generated always as identity primary key,
    ficha_id            bigint not null references ficha_tecnica (id),
    produto_id          bigint not null references produto (id),
    data_producao       date not null,
    validade            date,
    rendimento_previsto numeric(14, 4) not null check (rendimento_previsto > 0),
    rendimento_real     numeric(14, 4) not null check (rendimento_real > 0),
    custo_total         numeric(14, 4) not null check (custo_total >= 0),
    observacao          text,
    usuario_id          bigint not null references usuario (id),
    criado_em           timestamptz not null default now(),
    check (validade is null or validade >= data_producao)
);
create index ix_producao_data on producao (data_producao desc);
create index ix_producao_produto on producao (produto_id);
create index ix_producao_ficha on producao (ficha_id);

-- Itens com a mesma etapa são alternativas: o cliente leva uma por etapa.
create table combo_item (
    id              bigint generated always as identity primary key,
    combo_id        bigint not null references produto (id) on delete cascade,
    etapa           integer not null check (etapa > 0),
    etapa_descricao varchar(60) not null,
    produto_id      bigint not null references produto (id),
    quantidade      numeric(14, 4) not null check (quantidade > 0),
    valor_adicional numeric(14, 2) not null default 0 check (valor_adicional >= 0),
    unique (combo_id, etapa, produto_id),
    check (combo_id <> produto_id)
);
create index ix_combo_item_produto on combo_item (produto_id);
