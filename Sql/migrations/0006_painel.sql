-- Índices do painel de indicadores: cancelamentos e consumo do estoque são lidos por data.

create index ix_venda_item_cancelado on venda_item (lancado_em) where cancelado;
create index ix_movimento_criado_em on movimento_estoque (criado_em);
