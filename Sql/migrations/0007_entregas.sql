-- Entregas: o pedido é uma venda sem mesa. Itens, estoque, pagamento e financeiro são os mesmos do salão.

alter table usuario drop constraint usuario_nivel_check;
alter table usuario add constraint usuario_nivel_check check (nivel in ('ADMINISTRADOR', 'GERENTE', 'ATENDENTE', 'ENTREGADOR'));

alter table venda alter column mesa_id drop not null;
alter table venda add column canal varchar(8) not null default 'SALAO' check (canal in ('SALAO', 'ENTREGA'));
alter table venda add column taxa_entrega numeric(14, 2) not null default 0 check (taxa_entrega >= 0);
alter table venda add constraint venda_canal_mesa check ((canal = 'SALAO') = (mesa_id is not null));
alter table venda add constraint venda_canal_taxa check (canal = 'ENTREGA' or taxa_entrega = 0);
-- Entrega não ocupa lugar: com zero pessoas, os números do salão continuam certos.
alter table venda drop constraint venda_numero_pax_check;
alter table venda add constraint venda_numero_pax_check check (case canal when 'SALAO' then numero_pax > 0 else numero_pax = 0 end);

-- Ponto da loja no mapa: origem das distâncias.
alter table parametros_sistema add column latitude numeric(9, 6) check (latitude between -90 and 90);
alter table parametros_sistema add column longitude numeric(9, 6) check (longitude between -180 and 180);
alter table parametros_sistema add constraint parametros_ponto check ((latitude is null) = (longitude is null));

-- Taxa e prazo por distância em linha reta. A última faixa é o limite da área.
create table faixa_entrega (
    ate_km  numeric(5, 1) primary key check (ate_km > 0),
    taxa    numeric(14, 2) not null check (taxa >= 0),
    minutos integer not null check (minutos between 5 and 300)       -- do pedido até a porta
);

create table entregador (
    pessoa_id       bigint primary key references pessoa (id),
    usuario_id      bigint not null unique references usuario (id),
    veiculo         varchar(10) not null check (veiculo in ('MOTO', 'BICICLETA', 'CARRO', 'A_PE')),
    placa           varchar(8),
    valor_entrega   numeric(14, 2) not null default 0 check (valor_entrega >= 0),
    rastreador_hash varchar(64),                                     -- SHA-256 da chave do aplicativo de localização
    ativo           boolean not null default true,
    criado_em       timestamptz not null default now()
);

create table entregador_turno (
    id            bigint generated always as identity primary key,
    entregador_id bigint not null references entregador (pessoa_id),
    inicio        timestamptz not null default now(),
    fim           timestamptz,
    check (fim >= inicio)
);
create unique index ux_turno_aberto on entregador_turno (entregador_id) where fim is null;
create index ix_turno_inicio on entregador_turno (inicio);

-- Localização, gravada só durante o turno e apagada depois de um prazo (LGPD).
create table entregador_posicao (
    turno_id      bigint not null references entregador_turno (id) on delete cascade,
    registrada_em timestamptz not null,
    latitude      numeric(9, 6) not null check (latitude between -90 and 90),
    longitude     numeric(9, 6) not null check (longitude between -180 and 180),
    precisao_m    integer not null check (precisao_m >= 0),
    velocidade    integer check (velocidade >= 0),                   -- km/h
    primary key (turno_id, registrada_em)                            -- reenvio da mesma leitura não duplica
);
create index ix_posicao_data on entregador_posicao using brin (registrada_em);

create table acerto_entrega (
    id            bigint generated always as identity primary key,
    entregador_id bigint not null references entregador (pessoa_id),
    caixa_id      bigint not null references caixa (id),
    recebido      numeric(14, 2) not null check (recebido >= 0),     -- o que o entregador trouxe
    repasse       numeric(14, 2) not null check (repasse >= 0),
    adicional     numeric(14, 2) not null default 0 check (adicional >= 0),
    titulo_id     bigint references titulo (id),
    usuario_id    bigint not null references usuario (id),
    criado_em     timestamptz not null default now()
);
create index ix_acerto_entregador on acerto_entrega (entregador_id, criado_em);

create table entrega (
    venda_id          bigint primary key references venda (id),
    status            varchar(12) not null default 'PREPARO' check (status in ('PREPARO', 'PRONTA', 'EM_ROTA', 'ENTREGUE', 'NAO_ENTREGUE', 'CANCELADA')),
    -- Cópia do endereço na hora do pedido: mudar o cadastro não muda a entrega.
    destinatario      varchar(150) not null,
    telefone          varchar(11) not null check (telefone ~ '^[0-9]{10,11}$'),
    cep               varchar(8),
    endereco          varchar(150) not null,
    numero            varchar(10),
    complemento       varchar(80),
    bairro            varchar(80),
    cidade            varchar(80),
    uf                varchar(2),
    referencia        varchar(200),
    latitude          numeric(9, 6) check (latitude between -90 and 90),
    longitude         numeric(9, 6) check (longitude between -180 and 180),
    distancia_km      numeric(6, 2) check (distancia_km >= 0),
    meio_pagamento_id bigint references meio_pagamento (id),         -- como o cliente disse que vai pagar
    troco_para        numeric(14, 2) check (troco_para > 0),
    prometida_para    timestamptz not null,
    pronta_em         timestamptz,
    saiu_em           timestamptz,
    concluida_em      timestamptz,
    entregador_id     bigint references entregador (pessoa_id),
    repasse           numeric(14, 2) not null default 0 check (repasse >= 0),
    tentativas        integer not null default 0,
    codigo            varchar(4) not null check (codigo ~ '^[0-9]{4}$'),
    com_codigo        boolean not null default false,
    motivo            varchar(200),
    avaliacao         smallint check (avaliacao between 1 and 5),
    comentario        varchar(300),
    token             uuid not null default gen_random_uuid() unique, -- endereço público de acompanhamento
    acerto_id         bigint references acerto_entrega (id),
    check ((latitude is null) = (longitude is null)),
    check (status not in ('EM_ROTA', 'ENTREGUE') or (entregador_id is not null and saiu_em is not null)),
    check ((status in ('ENTREGUE', 'NAO_ENTREGUE', 'CANCELADA')) = (concluida_em is not null)),
    check (acerto_id is null or status = 'ENTREGUE')
);
create index ix_entrega_andamento on entrega (status) where status in ('PREPARO', 'PRONTA', 'EM_ROTA', 'NAO_ENTREGUE');
create index ix_entrega_concluida on entrega (concluida_em) where concluida_em is not null;
create index ix_entrega_telefone on entrega (telefone, venda_id desc);
create index ix_entrega_acertar on entrega (entregador_id) where status = 'ENTREGUE' and acerto_id is null;
create index ix_entrega_acerto on entrega (acerto_id) where acerto_id is not null;
create index ix_entrega_meio on entrega (meio_pagamento_id) where meio_pagamento_id is not null;
create index ix_telefone_numero on telefone (ddd, numero);
