-- Notas emitidas contra o CNPJ, buscadas na SEFAZ, e conciliação do extrato bancário (OFX).

-- Certificado A1 do estabelecimento. O PFX e a senha ficam cifrados; a chave não está no banco.
create table certificado_digital (
    id         smallint primary key default 1 check (id = 1),
    titular    varchar(200) not null,
    documento  varchar(14) not null,
    valido_ate timestamptz not null,
    conteudo   bytea not null,
    usuario_id bigint not null references usuario (id),
    enviado_em timestamptz not null default now()
);

-- Posição na fila da SEFAZ (NSU) e os horários que ela obriga a respeitar.
create table sefaz_sincronia (
    id               smallint primary key default 1 check (id = 1),
    documento        varchar(14),
    ambiente         varchar(12) check (ambiente in ('PRODUCAO', 'HOMOLOGACAO')),
    ult_nsu          bigint not null default 0,
    ultima_consulta  timestamptz,
    proxima_consulta timestamptz not null default now(),
    bloqueado_ate    timestamptz,                         -- "consumo indevido": nenhuma consulta até aqui
    situacao         varchar(300)
);
insert into sefaz_sincronia default values;

-- Consultas por chave de acesso na última hora; a SEFAZ aceita até 20.
create table sefaz_consulta_chave (
    id       bigint generated always as identity primary key,
    feita_em timestamptz not null default now()
);

create table nfe_destinada (
    chave_acesso       varchar(44) primary key,
    emitente_documento varchar(14) not null,
    emitente           varchar(150) not null,
    numero_nota        varchar(15) not null,
    serie              varchar(5) not null,
    data_emissao       date not null,
    valor_total        numeric(14, 2) not null,
    situacao           varchar(10) not null default 'AUTORIZADA' check (situacao in ('AUTORIZADA', 'DENEGADA', 'CANCELADA')),
    ciencia_em         timestamptz,
    xml                text,                                -- só depois da ciência da operação
    recebida_em        timestamptz not null default now()
);
create index ix_nfe_destinada_emissao on nfe_destinada (data_emissao desc);

create table extrato_importacao (
    id                bigint generated always as identity primary key,
    conta_corrente_id bigint not null references conta_corrente (id),
    arquivo           varchar(150) not null,
    data_inicio       date not null,
    data_fim          date not null,
    saldo             numeric(14, 2),                       -- informado pelo banco; nem todos mandam
    saldo_em          date,
    novos             integer not null,
    repetidos         integer not null,
    usuario_id        bigint not null references usuario (id),
    criado_em         timestamptz not null default now(),
    check ((saldo is null) = (saldo_em is null))
);
create index ix_extrato_importacao_conta on extrato_importacao (conta_corrente_id, id desc);

create table extrato_lancamento (
    id                bigint generated always as identity primary key,
    importacao_id     bigint not null references extrato_importacao (id),
    conta_corrente_id bigint not null references conta_corrente (id),
    data              date not null,
    valor             numeric(14, 2) not null check (valor <> 0),   -- positivo entra, negativo sai
    descricao         varchar(200) not null,
    fitid             varchar(255),                         -- código do banco; não é único na prática
    status            varchar(10) not null default 'PENDENTE' check (status in ('PENDENTE', 'CONCILIADO', 'IGNORADO')),
    usuario_id        bigint references usuario (id),       -- quem conciliou ou ignorou
    resolvido_em      timestamptz,
    check ((status = 'PENDENTE') = (resolvido_em is null))
);
create index ix_extrato_lancamento_conta on extrato_lancamento (conta_corrente_id, data);
create index ix_extrato_lancamento_importacao on extrato_lancamento (importacao_id);

-- Um depósito de cartão reúne várias vendas: uma linha do extrato pode ter vários títulos.
create table extrato_titulo (
    titulo_id          bigint primary key references titulo (id),
    lancamento_id      bigint not null references extrato_lancamento (id),
    origem             varchar(10) not null check (origem in ('VINCULADO', 'QUITADO', 'CRIADO')),
    desconto_anterior  numeric(14, 2) not null default 0,   -- para desfazer a quitação
    acrescimo_anterior numeric(14, 2) not null default 0
);
create index ix_extrato_titulo_lancamento on extrato_titulo (lancamento_id);
