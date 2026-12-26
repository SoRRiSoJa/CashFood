# CashFood

Sistema de gestão para restaurantes e lanchonetes. Controla as mesas, a cozinha, o estoque, o caixa e as contas em um só lugar, pelo navegador do computador, do tablet ou do celular.

![Mapa do salão com mesas livres, ocupadas e com a conta pedida](docs/imagens/salao.png)

**Comece por aqui:** [Instalar](#instalar) · [Primeira venda em 5 passos](#primeira-venda-em-5-passos) · [Guia de uso](docs/guia-de-uso.md) · [Problemas comuns](#problemas-comuns)

## O que ele resolve

| No dia a dia | Como o CashFood ajuda |
|---|---|
| "Quem está em qual mesa, e quanto deve?" | O mapa do salão mostra mesas livres, ocupadas e com a conta pedida, com valor e tempo |
| "Onde está o motoboy, e o pedido atrasou?" | O mapa mostra a loja, os entregadores e os destinos em tempo real. O cliente acompanha por um link |
| "Quanto custa este prato?" | A ficha técnica soma os ingredientes, mostra a margem e sugere o preço de venda |
| "Acabou o queijo e ninguém avisou" | Cada venda desconta os ingredientes do estoque. O que fica abaixo do mínimo aparece em vermelho |
| "Digitar a nota do fornecedor demora" | Você envia o XML da NF-e e o sistema lança estoque, custos e contas a pagar |
| "O fornecedor não mandou o XML" | Com o certificado digital da empresa, o CashFood busca na SEFAZ as notas emitidas para o seu CNPJ |
| "O caixa não bateu" | No fechamento, o sistema compara o dinheiro contado com o esperado |
| "O extrato do banco bate com o sistema?" | Você importa o arquivo OFX e o sistema sugere o que corresponde a cada linha |
| "O mês deu lucro?" | Relatórios de faturamento, produtos mais vendidos, fluxo de caixa e clientes |

<details>
<summary>Ver mais telas</summary>

| Comanda da mesa | Resumo do dia |
|---|---|
| ![Comanda e cardápio](docs/imagens/mesa.png) | ![Painel de indicadores do dia](docs/imagens/hoje.png) |

| Ficha técnica | Conferência da NF-e |
|---|---|
| ![Ficha técnica com custo e margem](docs/imagens/ficha-tecnica.png) | ![Itens da nota ligados aos produtos](docs/imagens/nfe.png) |

| Entregas no mapa | Celular do entregador |
|---|---|
| ![Mapa com a loja, os entregadores e os destinos](docs/imagens/entregas.png) | ![Pedidos, rota e código do cliente no celular](docs/imagens/entregador.png) |

| Notas na SEFAZ | Conciliação bancária |
|---|---|
| ![Lista de notas emitidas para o CNPJ](docs/imagens/sefaz.png) | ![Extrato do banco com as sugestões do sistema](docs/imagens/conciliacao.png) |

</details>

## Instalar

O Docker cuida de tudo: banco de dados, API e telas. Você não precisa instalar .NET nem PostgreSQL.

### 1. Instale o Docker e o Git

| Sistema | O que instalar |
|---|---|
| Windows ou macOS | [Docker Desktop](https://docs.docker.com/get-started/get-docker/) e [Git](https://git-scm.com/downloads). Abra o Docker Desktop e deixe-o aberto |
| Linux | [Docker Engine](https://docs.docker.com/engine/install/) com o plugin Compose, e o Git |

Para conferir, rode no terminal (no Windows, o PowerShell). Os dois comandos devem mostrar uma versão:

```bash
docker compose version
git --version
```

### 2. Baixe o CashFood

```bash
git clone -b prd https://github.com/SoRRiSoJa/CashFood.git
cd CashFood
```

### 3. Crie o arquivo de configuração

Ele se chama `.env`, fica na pasta do projeto e guarda as senhas. Os comandos abaixo criam o arquivo com segredos aleatórios. **Antes de colar, troque `minha-senha-123`** pela senha que você vai usar para entrar: 8 caracteres ou mais, só com letras, números e hífen.

**Linux e macOS**

```bash
cat > .env <<EOF
DB_SENHA=$(openssl rand -hex 24)
JWT_CHAVE=$(openssl rand -hex 32)
ADMIN_SENHA=minha-senha-123
DEMO=true
EOF
```

**Windows (PowerShell)**

```powershell
function Segredo { [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N') }
@"
DB_SENHA=$(Segredo)
JWT_CHAVE=$(Segredo)
ADMIN_SENHA=minha-senha-123
DEMO=true
"@ | Set-Content -Encoding ascii .env
```

`DEMO=true` carrega um restaurante de exemplo, com cardápio, fichas, clientes e 30 dias de vendas. É o melhor jeito de conhecer o sistema. Para começar vazio, use `DEMO=false`.

### 4. Ligue

```bash
docker compose up -d --build
```

Na primeira vez, o Docker baixa cerca de 1 GB, e o tempo depende da sua internet. O comando termina quando o sistema está no ar.

### 5. Entre

Abra **http://localhost:5190** e entre com o usuário `admin` e a senha que você escolheu.

<details>
<summary>Usar no tablet ou no celular</summary>

Com o aparelho na mesma rede Wi-Fi, abra `http://IP-DO-COMPUTADOR:5190`. Para descobrir o IP, use `ipconfig` no Windows, `hostname -I` no Linux ou Ajustes > Rede no macOS. Se não abrir, libere a porta 5190 no firewall.

</details>

## Primeira venda em 5 passos

Um exemplo completo, que funciona também com o sistema vazio: vender dois X-burgers e ver o estoque baixar.

**1. Cadastre os ingredientes.** Em **Estoque > Produtos > Novo produto**, crie estes três com o tipo **Insumo**:

| Descrição | Grupo | Unidade de estoque | Custo por unidade | Saldo inicial |
|---|---|---|---|---|
| Pão de hambúrguer | Insumos: Mercearia | un | 1,20 | 50 |
| Carne moída | Insumos: Carnes | g | 0,035 | 5000 |
| Queijo mussarela | Insumos: Laticínios | g | 0,045 | 2000 |

O custo é por unidade de estoque: carne a R$ 35,00 o quilo custa R$ 0,035 por grama.

**2. Monte o prato.** Em **Cozinha > Fichas técnicas > Novo prato**, crie o `X-burger` no grupo **Cardápio: Lanches**, unidade **un**, preço de venda **22,00**, e salve. A ficha abre em seguida: adicione 1 un de pão, 150 g de carne e 30 g de queijo, com rendimento 1. O custo aparece na hora (R$ 7,80). Clique em **Salvar nova versão**.

![Ficha do X-burger com custo de R$ 7,80 e margem de R$ 14,20](docs/imagens/passo-ficha.png)

**3. Abra o caixa.** Em **Caixa**, informe o troco da gaveta (por exemplo, 100,00) e clique em **Abrir caixa**. Sem isso, o salão não abre mesas.

**4. Atenda a mesa.** Em **Salão**, toque em uma mesa livre e informe as pessoas. No cardápio, toque duas vezes no X-burger e clique em **Lançar**.

![Dois X-burgers prontos para lançar na mesa 1](docs/imagens/passo-lancar.png)

**5. Receba.** Clique em **Receber pagamento**, escolha **Dinheiro**, digite 50 em "Valor entregue pelo cliente" e confirme. O sistema calcula o troco de R$ 6,00 e libera a mesa.

![Recebimento em dinheiro com troco calculado](docs/imagens/passo-receber.png)

Pronto. Em **Estoque > Saldos**, o pão foi de 50 para 48 e a carne de 5.000 g para 4.700 g. No fim do turno, use **Caixa > Fechar caixa** e informe o dinheiro contado.

O [guia de uso](docs/guia-de-uso.md) explica o resto: pré-preparos, combos, NF-e, dividir a conta, contas a pagar, conciliação e usuários.

## Onde fica cada coisa

| Menu | O que tem |
|---|---|
| **Hoje** | Painel de indicadores: vendas, salão, caixa, clientes, cozinha, estoque, financeiro e entregas, no dia, em 7 dias ou em 4 semanas |
| **Salão** | Mesas, comandas e pagamentos |
| **Entregas** | Mapa ao vivo, pedidos, entregadores, acerto, área e taxas |
| **Caixa** | Abrir e fechar o turno, sangria e suprimento |
| **Clientes** | Cadastro de clientes |
| **Cozinha** | Fichas técnicas, produção de pré-preparos e combos |
| **Estoque** | Produtos, saldos, movimentos, notas de entrada e fornecedores |
| **Financeiro** | Contas a pagar, a receber e conciliação com o extrato do banco |
| **Relatórios** | Faturamento, produtos, entregas, fluxo de caixa e clientes por bairro |
| **Ajustes** | Dados do estabelecimento, certificado digital, usuários, mesas, grupos, formas de pagamento, contas e funcionários |

Cada pessoa vê só o que precisa: o **atendente** acessa Salão, Entregas, Caixa e Clientes; o **gerente**, tudo menos usuários, certificado digital e dados do estabelecimento; o **administrador**, tudo. O **entregador** entra pelo celular e vê só os próprios pedidos.

## Comandos do dia a dia

Rode dentro da pasta `CashFood`:

| Para | Comando |
|---|---|
| Desligar, mantendo os dados | `docker compose down` |
| Ligar de novo | `docker compose up -d` |
| Ver se está tudo no ar | `docker compose ps` |
| Ver mensagens de erro | `docker compose logs api` |
| Atualizar para a versão nova | `git pull` e depois `docker compose up -d --build` |

Antes de atualizar, [faça um backup](docs/instalacao.md#backup-e-restauração).

**Terminou de testar e quer começar com o seu restaurante?** Troque para `DEMO=false` no `.env` e recrie o banco. ⚠️ O primeiro comando **apaga todos os dados**:

```bash
docker compose down -v
docker compose up -d
```

## Problemas comuns

| O que aparece | O que fazer |
|---|---|
| `Cannot connect to the Docker daemon` | Abra o Docker Desktop. No Linux, `sudo systemctl start docker` |
| `permission denied` no Linux | Use `sudo` antes do comando ou [adicione seu usuário ao grupo docker](https://docs.docker.com/engine/install/linux-postinstall/) |
| `defina DB_SENHA no arquivo .env` | O `.env` não existe na pasta atual. Refaça o passo 3 |
| `port is already allocated` | Outro programa usa a porta. Acrescente `WEB_PORTA=5191` ao `.env`, ligue de novo e abra http://localhost:5191 |
| A senha do `admin` não entra | `ADMIN_SENHA` só vale na primeira vez que o sistema liga. Depois, a senha muda em **Ajustes > Usuários** |
| "O caixa está fechado" no salão | Abra o turno em **Caixa** |
| "Estoque insuficiente" ao lançar | Falta ingrediente. Dê entrada por nota ou corrija em **Estoque > Saldos > Ajustar** |

Não resolveu? [Abra uma issue](https://github.com/SoRRiSoJa/CashFood/issues) com a mensagem que apareceu, sem incluir suas senhas.

## Antes de usar de verdade

- O CashFood **não emite cupom fiscal** (NFC-e/SAT). A conta impressa serve só para conferência.
- Não integra maquininha de cartão (TEF) nem recebe pedidos do iFood e de outros aplicativos.
- Para ver os entregadores na rua, o sistema precisa de um endereço na internet com HTTPS. Veja [Entregas na internet](docs/instalacao.md#entregas-na-internet). As entregas foram testadas com GPS simulado, ainda não com celulares na rua.
- Na NF-e, confere a estrutura, a chave e o protocolo, mas não valida a assinatura digital do fornecedor.
- A busca na SEFAZ exige certificado digital A1 e foi testada com uma SEFAZ simulada, não com um certificado real. A SEFAZ não localiza notas pelo número: a busca por número vale para as notas que o CashFood já recebeu dela.
- A conciliação lê arquivos OFX que você baixa do banco. Não há conexão direta com o banco.
- O sistema guarda dados pessoais de clientes, entregadores e funcionários. Preencha o contato em **Ajustes > Estabelecimento** e leia [LGPD: o que cabe à casa](docs/lgpd.md).
- Para acessar de fora da rede local, coloque HTTPS na frente do sistema. Veja a [instalação detalhada](docs/instalacao.md).

## Para desenvolvedores

Reescrita em .NET 11 do antigo [FxCashFood](https://github.com/SoRRiSoJa/FxCashFood), em JavaFX. Usa ASP.NET Core (API e Razor Pages), PostgreSQL 19, Dapper, MediatR, FluentValidation, Refit, Serilog, Swagger, xUnit, Bogus e Testcontainers.

```
CashFood.Domain          regras e cálculos, sem dependências
CashFood.Application     casos de uso (CQRS), validação, contratos
CashFood.Infrastructure  Dapper, migrations, NF-e, SEFAZ, OFX, CEP, outbox
CashFood.API             REST, autenticação, Swagger
CashFood.Web             telas; só fala com a API
CashFood.Tests           testes unitários e de integração
Sql                      migrations e seeds em SQL puro
```

- Swagger: http://localhost:5180/swagger
- Testes: `dotnet test` (precisa do SDK do .NET 11 e do Docker)
- [Arquitetura](docs/arquitetura.md) · [Modelo de dados](docs/modelo-de-dados.md) · [Requisitos da ERS](docs/rastreabilidade.md) · [Rodar sem Docker](docs/instalacao.md#desenvolvimento-sem-docker-para-a-aplicação)
- Especificação de requisitos: [ERS 2.3, versão atual (PDF)](docs/ers/ERS-CashFood-2.3.pdf) · [ERS original de 2017 (PDF)](docs/ers/ERS-CashFood-1.0-original-2017.pdf)
- [Fonte da ERS](docs/ers/fonte/README.md): como editar e gerar o PDF

**Branches:** o desenvolvimento acontece em `test`, `prd` recebe apenas pull requests vindos dela e `main` tem só a estrutura de pastas.

**Licenças de terceiros:** o MediatR está fixado na 12.5.0, última versão sob Apache 2.0. A fonte Public Sans usa a SIL Open Font License (`CashFood.Web/wwwroot/fontes/OFL.txt`) o mapa usa Leaflet (BSD de 2 cláusulas, `CashFood.Web/wwwroot/leaflet/LICENSE`) com dados do OpenStreetMap (ODbL), e os ícones do Lucide, a ISC (`CashFood.Web/wwwroot/icones-LICENSE.txt`).
