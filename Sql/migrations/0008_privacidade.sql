-- LGPD: guardar só o necessário, pelo tempo necessário, e atender aos pedidos de quem é dono dos dados.

alter table pessoa add column anonimizada_em timestamptz;
alter table entrega add column anonimizada_em timestamptz;
alter table entregador add column aviso_em timestamptz;              -- quando leu o aviso sobre a localização

-- RG, sexo e nascimento só servem ao contrato de trabalho.
update pessoa p set rg = null, sexo = null, data_nascimento = null, atualizado_em = now()
 where (rg is not null or sexo is not null or data_nascimento is not null) and not exists (select 1 from funcionario f where f.pessoa_id = p.id);

-- Só a última posição do turno aberto é usada; o trajeto não é guardado.
delete from entregador_posicao x where registrada_em < (select max(y.registrada_em) from entregador_posicao y where y.turno_id = x.turno_id)
    or exists (select 1 from entregador_turno t where t.id = x.turno_id and t.fim is not null);
drop index ix_posicao_data;

create index ix_entrega_identificada on entrega (concluida_em) where anonimizada_em is null and concluida_em is not null;

-- Prova do que foi feito com os dados, sem repetir o dado.
create table privacidade_registro (
    id         bigint generated always as identity primary key,
    operacao   varchar(20) not null check (operacao in ('EXPORTACAO', 'ELIMINACAO', 'CLIENTES_INATIVOS', 'PRAZO_VENCIDO')),
    pessoa_id  bigint references pessoa (id),
    usuario_id bigint references usuario (id),                       -- nulo quando foi o próprio sistema
    quantidade integer not null default 1 check (quantidade > 0),
    criado_em  timestamptz not null default now()
);
create index ix_privacidade_data on privacidade_registro (criado_em desc);
