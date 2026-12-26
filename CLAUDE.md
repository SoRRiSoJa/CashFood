# CashFood — plano de implementação e guia do repositório

ERP para restaurantes e lanchonetes, reescrito em C#/.NET 11 a partir da ERS "ERP CashFood"
(2017) e do código legado em JavaFX (`SoRRiSoJa/FxCashFood`).

## Decisões

| Tema | Decisão | Motivo |
|---|---|---|
| Runtime | .NET 11 | A tabela de stack pede 11; a menção a .NET 10 no texto é anterior |
| Nome | `CashFood` | "CahsFood" no documento de origem é erro de digitação |
| MediatR | 12.5.0, fixado | Última versão Apache 2.0; da 13 em diante a licença é comercial. Não atualizar sem decidir isso |
| Banco | PostgreSQL 19 | Estável mais recente |
| Frontend | Razor Pages consumindo a API por HTTP | O Web nunca acessa o banco |
| Migrations | SQL puro em `Sql/`, embarcado na Infrastructure e aplicado na subida da API | Scripts legíveis e versionados, sem EF |
| Containers | `db`, `api`, `web` e, no perfil `internet`, Caddy | O documento pede db e api; o frontend precisa do seu; o entregador precisa de HTTPS |
| HTTP | Refit para toda conexão, interna ou externa | Decisão do dono do projeto. Não usar `HttpClient` direto |
| Implantação | Desktop por padrão, servidor por parâmetro (`instalar.sh` e `instalar.ps1`) | O produto é um desktop com o navegador como interface; o mesmo código serve nuvem e on-premises |
| Mapa | Leaflet embarcado e imagens do OpenStreetMap | Sem chave nem custo; `MAPA_URL` troca o fornecedor |

## Escopo (referências da ERS)

- **Cadastros** RF_B1 a RF_B7: fornecedores, clientes, funcionários/usuários, contas, meios de pagamento, produtos, grupos e categorias
- **Cozinha** RF_F5, F6, F7: pré-preparo, ficha técnica, combos
- **Estoque** RF_F8, F25, F26 e **RF_F30 (NF-e XML)** — adiado na ERS, incluído por decisão do dono do projeto
- **Salão e caixa** RF_F9 a F17, F19, F20, F21
- **Financeiro** RF_F1 a F4, F28, F32 e **RF_F27 (conciliação OFX)** — adiado na ERS, incluído por decisão do dono do projeto
- **Entregas** RF_F22 a F24 (adiados na ERS, incluídos por decisão do dono), RF_F40 a F45, RF_B12, RF_B13 e RF_S11
- **SEFAZ** RF_F39 (busca de NF-e por fila e chave) e RF_B11 (certificado digital A1)
- **Relatórios** RF_S1 a RF_S8 e **RF_S9 (painel de indicadores, tela Hoje)**
- **Fora do escopo** (adiados na ERS 2.5): RF_F18, F29, F31 — cupom fiscal/SAT, TEF

## Modelo de dados: o que mudou em relação à ERS

Os campos foram preservados; tabelas e relacionamentos foram revistos.

- `pessoa` é o supertipo de **cliente, funcionário e fornecedor**, com um único `telefone`. Substitui PessoaTelefone e FornecedorTelefone.
- `ficha_tecnica` + `ficha_tecnica_item` são uma BOM única, recursiva e versionada. Substituem PrePreparo/ProdutosPrepreparo e FichaTecnica/ProdutosFichaTecnica, que tinham a mesma forma.
- `producao` registra a execução de um pré-preparo (data, rendimento real, custo). Na ERS receita e execução eram a mesma linha.
- Combo é um `produto` do tipo COMBO; `combo_item` guarda as opções por etapa.
- `titulo` unifica ContasPagar e ContaReceber pela coluna `tipo`.
- `movimento_estoque` é o razão do estoque; AjusteEstoque vira um movimento de origem AJUSTE.
- `nota_fiscal_item` absorve Pedido/ProdutosPedido.
- Entrega é uma `venda` sem mesa (`canal = ENTREGA`) com uma linha em `entrega`; `entregador` é outro papel de `pessoa`.
- Códigos fiscais (CFOP, CST, CSOSN, CEST) são texto: como `double` perdiam o zero à esquerda.
- Senha com PBKDF2; dinheiro em `numeric`, nunca ponto flutuante.

## Regras de negócio centrais

**Ficha técnica.** `rendimento` é quanto a receita produz, na unidade do produto. Item tem quantidade
**líquida** e `fator_correcao` (peso bruto ÷ líquido, ≥ 1); consumo = líquida × fator.
Custo unitário = custo total ÷ rendimento. Um item pode ter sua própria ficha; ciclos são rejeitados.
Salvar cria nova versão e desativa a anterior.

**Baixa de estoque** (explosão da BOM, no lançamento do consumo):
- INSUMO, MERCADORIA e PRE_PREPARO baixam do próprio saldo. Pré-preparo só ganha saldo por `producao`.
- FICHA_TECNICA não tem saldo: explode até chegar nos três acima. COMBO explode as escolhas.
- Cancelar ou reduzir estorna proporcionalmente o que foi **de fato movimentado**, não a ficha atual.
- Saldo insuficiente recusa a operação e informa o disponível.

**Custo.** `preco_custo` é o custo médio ponderado por unidade de estoque. Uma mudança publica
`CustoProdutoAlterado` no outbox, e o consumidor recalcula as fichas que dependem do produto.

**NF-e XML.** O XML é guardado em `nfe_importacao` (inbox, chave de acesso única). Na confirmação os
valores fiscais são **relidos do XML guardado**; do cliente vêm só o vínculo dos itens, a conversão
de embalagem e a quantidade recebida. O vínculo fica em `fornecedor_produto` para a próxima nota.

**SEFAZ.** Não existe consulta por número de nota: a fila (NSU) alimenta `nfe_destinada`, e a busca por número é local.
Uma consulta da fila por hora; a 656 bloqueia o CNPJ, então nunca insistir. Ciência da Operação só por ação explícita do usuário.
Chamadas à SEFAZ não são `ICommand` (sem transação aberta durante a rede). Testes usam `SefazFalsa`; nunca chamar o serviço real em teste.

**Conciliação.** O sistema sugere, a pessoa confirma. FITID não identifica linha (bancos repetem e trocam).
Conciliar quita na data do banco; desfazer reabre o que quitou e apaga o que criou.

**Painel (Hoje).** A comparação recua semanas inteiras e para na mesma hora; janela sem histórico completo não é comparada.
CMV é o teórico, das fichas; perda é ajuste negativo de estoque. Cardápio: popular a partir de 70% da média da categoria, sempre em 4 semanas.

**Entregas.** Taxa e prazo saem da distância em linha reta. Posição só vale durante o turno e depois do aviso lido; guarda-se só a última, apagada no fim do turno.
O que o entregador recebe na porta só entra no caixa no acerto; até lá a venda fica aberta. O entregador nunca vê o código do cliente e só alcança o que é dele.
Entrega soma no faturamento, mas não em mesas, pessoas nem giro. A porta pública (8081) só serve entregador, link do cliente, `/Privacidade` e `/rastreador`: página nova nela só com decisão explícita.

**Dados pessoais (LGPD, `docs/lgpd.md`).** Campo pessoal novo só com finalidade; entra também em `ExportarAsync` e `AnonimizarAsync`. RG, sexo e nascimento só para funcionário.
Entrega concluída perde a identificação em 180 dias. Eliminar anonimiza e preserva a venda; quem tem contrato não é eliminado. Token do cliente, telefone e nome nunca vão para o log.

**Pagamento.** Meio com prazo 0 gera título quitado; com prazo, título em aberto com o vencimento previsto.
A mesa só fecha com saldo zero. Um caixa aberto por vez.

## Arquitetura

```
CashFood.Domain          entidades, enums, cálculos, Result — sem dependências
CashFood.Application     slices por funcionalidade (comando/consulta, validator, handler), DTOs, interfaces
CashFood.Infrastructure  Dapper, UnitOfWork, migrator, leitor de NF-e, cliente SEFAZ, leitor OFX, CEP, outbox/inbox, JWT
CashFood.API             controllers, middleware, Swagger, composition root
CashFood.Web             Razor Pages + contrato Refit da API (`Api/`)
CashFood.Tests           xUnit + Bogus; integração com Testcontainers
Sql/migrations, Sql/seeds
```

Convenções:
- Falha de negócio esperada é `Result`, não exceção. Exceção só para o inesperado.
- Comando que grava implementa `ICommand<T>`: o `TransacaoBehavior` abre a transação e só confirma se o Result for sucesso.
- Operação que não pode repetir implementa `IIdempotente` (chave gravada na mesma transação).
- Toda chamada HTTP é uma interface Refit, com `TypeInfoResolver` explícito no JSON. Teste nunca chama serviço externo: use as versões falsas.
- `TelasTests` abre todas as telas. Página nova com parâmetro na rota precisa de um endereço em `exemplos`, um por situação que muda a tela.
- Mapeamento Entity ↔ DTO manual. **Sem AutoMapper e sem EF Core.**
- Linhas de produto alteradas em estoque são travadas em ordem de id (`FOR UPDATE`) para evitar deadlock.
- Migration aplicada não se edita; cria-se outra. O migrator confere o hash.
- Domínio em português; banco em snake_case.

## Instalador

`instalar.sh`/`instalar.ps1` são baixados de `prd` e rodados por `curl | bash` e `irm | iex`; `instalador/cashfood` e `instalador/cashfood.ps1` são o comando do dia a dia. Mudou um, mude o par.
- Bash compatível com o 3.2 (macOS). PowerShell compatível com o 5.1: `instalar.ps1` sem BOM e sem `exit`; os outros `.ps1` com BOM.
- Rodar de novo atualiza e nunca apaga dados. Banco sem o `.env` dele: recusar, não criar outro por cima.
- Restauração e atualização preparam ao lado e só trocam no fim.
- `instalador/testes/ciclo.sh bash|pwsh` testa a vida inteira com Docker real; o GitHub também testa em Windows e macOS, com Docker simulado.

## Etapas

1. Estrutura, branches e plano
2. Banco: migrations, índices e seeds
3. Domain e testes unitários
4. Application
5. Infrastructure
6. API
7. Web
8. Docker, testes de integração, documentação
9. Publicação no GitHub

## Git

`main` só tem a estrutura. Todo desenvolvimento em `test`. `prd` recebe apenas merge/PR de `test`, nunca commit direto.

## Comandos

```bash
docker compose up -d --build     # db 5433, api 5180, web 5190, público 5195
dotnet build
dotnet test                      # a integração precisa do Docker
```
