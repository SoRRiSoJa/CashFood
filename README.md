# CashFood

ERP para restaurantes e lanchonetes: salão, cozinha, estoque, caixa e financeiro.
Reescrita em .NET 11 do antigo [FxCashFood](https://github.com/SoRRiSoJa/FxCashFood), feito em JavaFX.

![Mapa do salão com mesas livres, ocupadas e com a conta pedida](docs/imagens/salao.png)

## O que faz

- **Salão.** Mapa das mesas, comanda, combos com escolha por etapa, transferência de mesa ou de item, pagamento parcial, avulso ou total, conta para impressão.
- **Cozinha.** Fichas técnicas dentro de fichas técnicas, com rendimento, fator de correção, custo, CMV e preço sugerido. Produção de pré-preparos com rendimento real.
- **Estoque.** Cada venda baixa os ingredientes pela ficha. Custo médio ponderado, ajustes com motivo e histórico de movimentos.
- **Notas de entrada.** Importa o XML da NF-e, sugere o produto de cada item, converte embalagens e gera as contas a pagar. A ligação item–produto é lembrada na nota seguinte.
- **Caixa e financeiro.** Turnos com conferência, sangria e suprimento, contas a pagar e a receber, taxas de cartão.
- **Relatórios.** Faturamento, ranking de produtos, fluxo de caixa e mapa de clientes.

| Ficha técnica | Conferência da NF-e |
|---|---|
| ![Ficha técnica com custo e CMV](docs/imagens/ficha-tecnica.png) | ![Itens da nota ligados aos produtos do estoque](docs/imagens/nfe.png) |

## Rodar

Precisa do Docker com o plugin Compose.

```bash
git clone -b test https://github.com/SoRRiSoJa/CashFood.git
cd CashFood
cp .env.example .env     # troque as senhas; DEMO=true carrega dados fictícios
docker compose up -d --build
```

Abra http://localhost:5190 e entre com `admin` e a senha definida em `ADMIN_SENHA`.
O Swagger fica em http://localhost:5180/swagger. Detalhes em [docs/instalacao.md](docs/instalacao.md).

## Tecnologia

.NET 11, ASP.NET Core (API e Razor Pages), PostgreSQL 19, Dapper, MediatR, FluentValidation, Serilog, Swagger, xUnit, Bogus e Testcontainers. Sem EF Core e sem AutoMapper.

```
CashFood.Domain          regras e cálculos, sem dependências
CashFood.Application     casos de uso (CQRS), validação, contratos
CashFood.Infrastructure  Dapper, migrations, leitor de NF-e, outbox
CashFood.API             REST, autenticação, Swagger
CashFood.Web             telas; só fala com a API
CashFood.Tests           unitários e de integração
Sql                      migrations e seeds em SQL puro
```

- [Arquitetura e decisões](docs/arquitetura.md)
- [Modelo de dados](docs/modelo-de-dados.md)
- [Requisitos da ERS e onde estão](docs/rastreabilidade.md)

## Testes

```bash
dotnet test     # a parte de integração sobe um PostgreSQL no Docker
```

## Branches

`main` tem só a estrutura de pastas. O desenvolvimento acontece em `test`. `prd` recebe apenas pull requests vindos de `test`.

## Limites conhecidos

- Não emite NFC-e/SAT nem integra TEF, entregas ou extrato OFX. A própria ERS adiou esses itens.
- A importação confere a estrutura, a chave e o protocolo da NF-e, mas não valida a assinatura digital nem consulta a SEFAZ.
- A conta impressa é conferência de consumo, não documento fiscal.

## Licenças de terceiros

O MediatR está fixado na 12.5.0, última versão sob Apache 2.0. A fonte Public Sans usa a SIL Open Font License, em `CashFood.Web/wwwroot/fontes/OFL.txt`. Os ícones são do Lucide, sob licença ISC, em `CashFood.Web/wwwroot/icones-LICENSE.txt`.
