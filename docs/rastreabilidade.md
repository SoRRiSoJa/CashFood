# Requisitos da ERS

Resumo dos requisitos. O documento completo é a [ERS 2.3](ers/ERS-CashFood-2.3.pdf), que parte da [ERS original de 2017](ers/ERS-CashFood-1.0-original-2017.pdf), escrita para a versão em JavaFX. Na cópia pública da original, só um e-mail pessoal foi omitido.

| Requisito | Tela | API |
|---|---|---|
| RF_B1 Fornecedores | Estoque > Fornecedores | `/fornecedores` |
| RF_B2 Clientes | Clientes | `/clientes` |
| RF_B3 Funcionários e usuários | Ajustes > Funcionários e Usuários | `/funcionarios`, `/usuarios` |
| RF_B4 Contas | Ajustes > Contas correntes | `/contas-correntes` |
| RF_B5 Meios de pagamento | Ajustes > Formas de pagamento | `/meios-pagamento` |
| RF_B6 Produtos | Estoque > Produtos | `/produtos` |
| RF_B7 Grupos e categorias | Ajustes > Grupos e categorias | `/grupos`, `/categorias` |
| **RF_B11 Certificado digital** (novo) | Ajustes > Certificado | `/sefaz/certificado` |
| **RF_B12 Entregadores** (novo) | Entregas > Entregadores | `/entregadores` |
| **RF_B13 Área e taxas de entrega** (novo) | Entregas > Área e taxas | `/entregas/area` |
| RF_F1, F4 Lançar e quitar contas a pagar | Financeiro > A pagar | `/titulos` |
| RF_F2, F3 Lançar e quitar contas a receber | Financeiro > A receber | `/titulos` |
| RF_F5 Pré-preparo | Cozinha > Fichas técnicas e Produção | `/fichas-tecnicas`, `/producoes` |
| RF_F6 Ficha técnica | Cozinha > Fichas técnicas | `/fichas-tecnicas` |
| RF_F7 Combos | Cozinha > Combos | `/combos` |
| RF_F8 Receber pedido | Estoque > Notas de entrada > Digitar nota | `/notas` |
| RF_F9, F10, F11, F21 Abrir, suprir, sangrar e fechar caixa | Caixa | `/caixa` |
| RF_F12 a F17 Mesas, transferências e consumo | Salão | `/salao` |
| RF_F19, F20 Pagamento parcial e fechamento | Salão > mesa > Receber pagamento | `/salao/vendas/{id}/pagamentos` |
| RF_F22 Registrar pedido de entrega | Entregas > Nova entrega | `/entregas` |
| RF_F23 Registrar saída | Entregas | `/entregas/saidas` |
| RF_F24 Registrar retorno | celular do entregador; Entregas > pedido | `/entregas/{id}/entregue`, `/entregas/{id}/nao-entregue` |
| RF_F25 Atualizar estoque | automático | vendas, produções e notas |
| RF_F26 Ajustar estoque | Estoque > Saldos | `/estoque/ajustes` |
| RF_F27 Conciliar contas | Financeiro > Conciliação | `/conciliacao` |
| RF_F28, F32 Gerar contas a pagar e a receber | automático | notas e pagamentos |
| **RF_F30 Receber pedido por XML** | Estoque > Notas de entrada | `/notas/importacoes` |
| **RF_F39 Consultar NF-e na SEFAZ** (novo) | Estoque > Notas de entrada > Buscar na SEFAZ | `/sefaz` |
| **RF_F40 Entregadores no mapa** (novo) | Entregas | `/entregas/mapa` |
| **RF_F41 Turno e localização** (novo) | celular do entregador | `/entregador` |
| **RF_F42 Acerto com o entregador** (novo) | Entregas > Entregadores > Acertar | `/entregadores/{id}/acerto` |
| **RF_F43 Acompanhamento pelo cliente** (novo) | link do cliente | `/rastreio/{token}` |
| **RF_F44 Aviso de privacidade** (novo) | Privacidade; celular do entregador | `/privacidade/aviso`, `/entregador/aviso` |
| **RF_F45 Pedidos sobre dados pessoais** (novo) | Ajustes > Privacidade; cadastro da pessoa | `/privacidade` |
| RF_S1 Ranking de produtos | Relatórios > Produtos | `/relatorios/ranking` |
| RF_S2 Fluxo de caixa | Relatórios > Fluxo de caixa | `/relatorios/fluxo-caixa` |
| RF_S3 Mapa de clientes | Relatórios > Clientes por bairro | `/relatorios/mapa-clientes` |
| RF_S4 Faturamento | Relatórios > Faturamento | `/relatorios/faturamento` |
| RF_S5, S6 Contas a pagar e a receber | filtros das telas de contas | `/titulos` |
| RF_S7, S8 Ficha técnica e pré-preparo | Cozinha > Fichas técnicas | `/fichas-tecnicas` |
| **RF_S9 Painel de indicadores** (novo) | Hoje | `/relatorios/painel` |
| **RF_S11 Indicadores de entrega** (novo) | Relatórios > Entregas | `/relatorios/entregas` |

As rotas da API começam em `/api/v1`. O RF_F30, o RF_F27 e os RF_F22 a F24 estavam adiados na ERS de 2017 e entraram por decisão do dono do projeto.

Continuam adiados, como na seção 2.5 da ERS: RF_F18 e F29 (cupom fiscal) e F31 (TEF).
