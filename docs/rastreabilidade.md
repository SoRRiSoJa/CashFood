# Requisitos da ERS

| Requisito | Tela | API |
|---|---|---|
| RF_B1 Fornecedores | Cadastros > Fornecedores | `/fornecedores` |
| RF_B2 Clientes | Atendimento > Clientes | `/clientes` |
| RF_B3 Funcionários e usuários | Cadastros > Funcionários; Sistema > Usuários | `/funcionarios`, `/usuarios` |
| RF_B4 Contas | Financeiro > Contas correntes | `/contas-correntes` |
| RF_B5 Meios de pagamento | Financeiro > Formas de pagamento | `/meios-pagamento` |
| RF_B6 Produtos | Estoque > Produtos | `/produtos` |
| RF_B7 Grupos e categorias | Cadastros > Grupos e categorias | `/grupos`, `/categorias` |
| RF_F1, F4 Lançar e quitar contas a pagar | Financeiro > Contas a pagar | `/titulos` |
| RF_F2, F3 Lançar e quitar contas a receber | Financeiro > Contas a receber | `/titulos` |
| RF_F5 Pré-preparo | Cozinha > Fichas técnicas e Produção | `/fichas-tecnicas`, `/producoes` |
| RF_F6 Ficha técnica | Cozinha > Fichas técnicas | `/fichas-tecnicas` |
| RF_F7 Combos | Cozinha > Combos | `/combos` |
| RF_F8 Receber pedido | Estoque > Notas de entrada > Digitar nota | `/notas` |
| RF_F9, F10, F11, F21 Abrir, suprir, sangrar e fechar caixa | Atendimento > Caixa | `/caixa` |
| RF_F12 a F17 Mesas, transferências e consumo | Atendimento > Salão | `/salao` |
| RF_F19, F20 Pagamento parcial e fechamento | Salão > mesa > Receber pagamento | `/salao/vendas/{id}/pagamentos` |
| RF_F25 Atualizar estoque | automático | vendas, produções e notas |
| RF_F26 Ajustar estoque | Estoque > Saldos e ajustes | `/estoque/ajustes` |
| RF_F28, F32 Gerar contas a pagar e a receber | automático | notas e pagamentos |
| **RF_F30 Receber pedido por XML** | Estoque > Notas de entrada | `/notas/importacoes` |
| RF_S1 Ranking de produtos | Relatórios > Ranking de produtos | `/relatorios/ranking` |
| RF_S2 Fluxo de caixa | Relatórios > Fluxo de caixa | `/relatorios/fluxo-caixa` |
| RF_S3 Mapa de clientes | Relatórios > Mapa de clientes | `/relatorios/mapa-clientes` |
| RF_S4 Faturamento | Relatórios > Faturamento | `/relatorios/faturamento` |
| RF_S5, S6 Contas a pagar e a receber | filtros das telas de contas | `/titulos` |
| RF_S7, S8 Ficha técnica e pré-preparo | Cozinha > Fichas técnicas | `/fichas-tecnicas` |

As rotas da API começam em `/api/v1`. O RF_F30 estava adiado na ERS e entrou por decisão do dono do projeto.

Continuam adiados, como na seção 2.5 da ERS: RF_F18 e F29 (cupom fiscal), F22, F23 e F24 (entregas), F27 (conciliação bancária) e F31 (TEF).
