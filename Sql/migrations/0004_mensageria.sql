-- Outbox, inbox, idempotência e fila de NF-e recebidas.

create table outbox_mensagem (
    id                uuid primary key,
    tipo              varchar(80) not null,
    conteudo          jsonb not null,
    criado_em         timestamptz not null default now(),
    processado_em     timestamptz,
    tentativas        integer not null default 0,
    proxima_tentativa timestamptz not null default now(),
    ultimo_erro       text
);
create index ix_outbox_pendente on outbox_mensagem (proxima_tentativa) where processado_em is null;

-- Garante efeito único por consumidor, mesmo se a mensagem for entregue de novo.
create table inbox_mensagem (
    mensagem_id   uuid not null,
    consumidor    varchar(80) not null,
    processado_em timestamptz not null default now(),
    primary key (mensagem_id, consumidor)
);

create table chave_idempotencia (
    chave     uuid primary key,
    operacao  varchar(80) not null,
    criado_em timestamptz not null default now()
);

create table nfe_importacao (
    id             uuid primary key,
    chave_acesso   varchar(44) not null unique,
    emitente       varchar(150) not null,
    numero_nota    varchar(15) not null,
    valor_total    numeric(14, 2) not null,
    xml            text not null,
    status         varchar(10) not null default 'PENDENTE' check (status in ('PENDENTE', 'PROCESSADA')),
    nota_fiscal_id bigint references nota_fiscal (id),
    usuario_id     bigint not null references usuario (id),
    recebido_em    timestamptz not null default now(),
    processado_em  timestamptz
);
create index ix_nfe_importacao_pendente on nfe_importacao (recebido_em desc) where status = 'PENDENTE';
