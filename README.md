# CashFood

Sistema de gestão para restaurantes e lanchonetes. Controla as mesas, as entregas, a cozinha, o estoque, o caixa e as contas em um só lugar, pelo navegador do computador, do tablet ou do celular.

![Mapa do salão com mesas livres, ocupadas e com a conta pedida](docs/imagens/salao.png)

**Comece por aqui:** [O que ele faz](#o-que-ele-faz) · [Instalar](#instalar) · [Primeira venda em 5 passos](#primeira-venda-em-5-passos) · [Primeira entrega](#primeira-entrega) · [Guia de uso](docs/guia-de-uso.md) · [Problemas comuns](#problemas-comuns)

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
| "Hoje está bom ou ruim?" | O painel compara as vendas com os mesmos dias das semanas anteriores, até a mesma hora |
| "Quais pratos valem a pena?" | O painel separa o que vende bem do que rende bem, e os relatórios mostram a margem de cada produto |
| "Um cliente pediu para apagar os dados dele" | Você baixa ou elimina os dados pela tela, e o histórico de vendas continua certo |

## O que ele faz

Clique em **Ver telas** para abrir as imagens de cada parte. Os dados são fictícios.

### Hoje: painel de indicadores

- Faturamento, gasto por pessoa, giro de mesas, CMV (quanto o custo dos ingredientes pesa no preço) e cancelamentos, no dia, em 7 dias ou em 4 semanas.
- Avisos do que precisa de atenção: contas vencidas, estoque baixo, pratos caros de produzir, mesas esperando a conta.
- Horários de maior movimento em cada dia da semana, para montar a escala.

<details>
<summary>Ver telas</summary>

| Resumo do dia | Movimento e cardápio |
|---|---|
| ![Indicadores do dia e avisos](docs/imagens/hoje.png) | ![Faturamento por dia, horários de movimento e análise do cardápio](docs/imagens/painel.png) |

</details>

### Salão e caixa

- Comanda por mesa, com observação em cada item, combos, transferência de itens e troca de mesa.
- Pagamento total, por itens ou por valor, com troco e parcelas. A conta pode ser impressa para conferência.
- Caixa por turno, com suprimento, sangria e comparação entre o contado e o esperado.

<details>
<summary>Ver telas</summary>

| Comanda da mesa | Escolha do combo |
|---|---|
| ![Comanda e cardápio](docs/imagens/mesa.png) | ![Opções de lanche, acompanhamento e bebida](docs/imagens/combo.png) |

</details>

### Entregas

- Mapa ao vivo com a loja, os entregadores em turno e os pedidos na cozinha, prontos, em rota e atrasados.
- Taxa e prazo calculados pela distância, em faixas que você define.
- No celular, o entregador vê os pedidos, a rota, o valor a cobrar e o troco.
- O cliente acompanha por um link, sem instalar nada, confirma o recebimento com um código e dá uma nota.
- Acerto com o entregador: o que ele recebeu entra no caixa, e o que ganhou sai do caixa ou vira conta a pagar.

<details>
<summary>Ver telas</summary>

| Entregas no mapa | Acerto com o entregador |
|---|---|
| ![Mapa com a loja, os entregadores e os destinos](docs/imagens/entregas.png) | ![Pedidos entregues, valores recebidos e repasse](docs/imagens/acerto.png) |

| Celular do entregador | Link do cliente | Salão no celular |
|---|---|---|
| ![Pedidos, rota e código do cliente](docs/imagens/entregador.png) | ![Etapa do pedido, código e entregador no mapa](docs/imagens/rastreio.png) | ![Mesas na tela do celular](docs/imagens/celular-salao.png) |

</details>

### Cozinha e estoque

- Ficha técnica com custo, margem e preço sugerido. O custo se atualiza quando um ingrediente muda de preço.
- Pré-preparos com rendimento real e combos com opções por etapa.
- Baixa automática dos ingredientes a cada venda, estoque mínimo e histórico de movimentos.
- Entrada por XML da NF-e, pela busca na SEFAZ ou digitada.

<details>
<summary>Ver telas</summary>

| Ficha técnica | Conferência da NF-e |
|---|---|
| ![Ficha técnica com custo e margem](docs/imagens/ficha-tecnica.png) | ![Itens da nota ligados aos produtos](docs/imagens/nfe.png) |

| Notas na SEFAZ | |
|---|---|
| ![Lista de notas emitidas para o CNPJ](docs/imagens/sefaz.png) | |

</details>

### Financeiro e relatórios

- Contas a pagar e a receber, com parcelas, juros, descontos e taxas de cartão.
- Conciliação com o extrato do banco: o sistema sugere, você confirma.
- Relatórios de faturamento, produtos, entregas, fluxo de caixa e clientes por bairro.

<details>
<summary>Ver telas</summary>

| Conciliação bancária | Fluxo de caixa |
|---|---|
| ![Extrato do banco com as sugestões do sistema](docs/imagens/conciliacao.png) | ![Entradas e saídas realizadas e previstas](docs/imagens/fluxo.png) |

| Relatório de entregas | |
|---|---|
| ![Prazo, tempo, custo e nota das entregas](docs/imagens/relatorio-entregas.png) | |

</details>

### Privacidade (LGPD)

- Baixar ou eliminar os dados de um cliente pela tela, com registro de quem fez.
- Nome, telefone e endereço das entregas são apagados sozinhos depois de 180 dias, prazo que você pode mudar.
- A localização do entregador só é registrada durante o turno, e só a última posição é guardada.
- Página pública que explica aos clientes como os dados são usados.

O sistema ajuda, mas parte das obrigações é da casa. Leia [LGPD: o que cabe à casa](docs/lgpd.md).

<details>
<summary>Ver tela</summary>

![Prazos, pedidos atendidos e aviso público](docs/imagens/privacidade.png)

</details>

## Instalar

Uma linha instala tudo, inclusive o Docker, se faltar. No fim aparecem o endereço, o usuário e a senha.

**Linux e macOS** (no terminal)

```bash
curl -fsSL https://raw.githubusercontent.com/SoRRiSoJa/CashFood/prd/instalar.sh | bash
```

**Windows 10 e 11** (no PowerShell)

```powershell
irm https://raw.githubusercontent.com/SoRRiSoJa/CashFood/prd/instalar.ps1 | iex
```

A primeira vez baixa cerca de 1 GB. No Windows sem o Docker, o instalador pede para reiniciar o computador, abrir o Docker Desktop uma vez e rodar a mesma linha de novo.

**Quer conhecer antes?** Instale com um restaurante de exemplo, com cardápio, fichas, clientes e 30 dias de vendas:

```bash
curl -fsSL https://raw.githubusercontent.com/SoRRiSoJa/CashFood/prd/instalar.sh | bash -s -- --demo
```

```powershell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/SoRRiSoJa/CashFood/prd/instalar.ps1))) -Demo
```

### No dia a dia

- **Começar o dia:** clique no ícone **CashFood**. Ele liga o sistema e abre o navegador.
- **Terminar o dia:** desligue o computador normalmente. Os dados ficam gravados no disco e continuam lá no dia seguinte.
- **Cópia de segurança:** o ícone guarda uma por dia, e ficam as 10 mais novas. Elas estão no mesmo computador: use `--backups` com um pendrive ou outra pasta para se proteger de um disco com defeito.

### Opções

| Linux e macOS | Windows | Para quê |
|---|---|---|
| `--demo` | `-Demo` | Restaurante de exemplo |
| `--rede` | `-Rede` | Aceitar tablets e celulares da mesma rede. Sem ela, só este computador acessa |
| `--senha SENHA` | `-Senha SENHA` | Escolher a senha do `admin` (8 ou mais caracteres) |
| `--backups PASTA` | `-Backups PASTA` | Onde guardar as cópias do banco |
| `--modo servidor` | `-Modo servidor` | Instalar em um servidor da empresa ou na nuvem |
| `--dominio ENDERECO` | `-Dominio ENDERECO` | No servidor, atender com HTTPS em um domínio seu |

Rodar o instalador de novo atualiza o programa e mantém os dados. Todas as opções, a instalação em servidor e a manual estão na [instalação detalhada](docs/instalacao.md).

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

## Primeira entrega

Com o caixa aberto e o X-burger cadastrado:

1. Em **Entregas > Área e taxas**, marque a loja no mapa e crie uma faixa: até 3 km, R$ 5,00 e 40 minutos, por exemplo.
2. Em **Entregas > Entregadores**, cadastre quem entrega, com usuário e senha.
3. Em outro navegador ou no celular, entre com esse usuário, leia o aviso sobre a localização e toque em **Iniciar turno**. Sem isso, o entregador não aparece para receber pedidos.
4. De volta ao seu usuário, em **Entregas > Nova entrega**, informe o cliente e o endereço e marque o local no mapa. Taxa e prazo aparecem sozinhos. Depois, lance os itens.
5. Clique em **Marcar como pronto**. Na tela **Entregas**, marque o pedido, escolha o entregador e clique em **Registrar saída**.
6. O código de 4 dígitos aparece no pedido e no link do cliente. O entregador o digita no celular para concluir.
7. Em **Entregas > Entregadores**, abra as entregas a acertar e clique em **Fechar acerto**. O valor entra no caixa.

Dentro da loja, dá para testar tudo pelo computador. Para acompanhar o entregador na rua, configure as [entregas na internet](docs/instalacao.md#entregas-na-internet).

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
| **Estoque** | Produtos, saldos, movimentos, notas de entrada (XML e SEFAZ) e fornecedores |
| **Financeiro** | Contas a pagar, a receber e conciliação com o extrato do banco |
| **Relatórios** | Faturamento, produtos, entregas, fluxo de caixa e clientes por bairro |
| **Ajustes** | Dados do estabelecimento, certificado digital, usuários, mesas, grupos, formas de pagamento, contas, funcionários e privacidade |

Cada pessoa vê só o que precisa: o **atendente** acessa Salão, Entregas (menos área e taxas), Caixa e Clientes; o **gerente**, tudo menos usuários, certificado digital e dados do estabelecimento; o **administrador**, tudo. O **entregador** entra pelo celular e vê só os próprios pedidos.

## Comandos do dia a dia

O ícone basta para o uso normal. Para o resto, abra o terminal:

| Para | Comando |
|---|---|
| Ligar e abrir o navegador | `cashfood` |
| Desligar, mantendo os dados | `cashfood parar` |
| Ver se está tudo no ar | `cashfood situacao` |
| Atualizar, com cópia de segurança antes | `cashfood atualizar` |
| Guardar uma cópia agora | `cashfood backup` |
| Voltar para uma cópia | `cashfood restaurar ARQUIVO` |
| Ver mensagens de erro | `cashfood registros` |
| Remover o programa, mantendo os dados | `cashfood desinstalar` |

**Instalou com o exemplo e quer começar com o seu restaurante?** Veja [Sair da demonstração](docs/instalacao.md#sair-da-demonstração).

## Problemas comuns

| O que aparece | O que fazer |
|---|---|
| `cashfood: command not found` | Abra um terminal novo. Se continuar, use o caminho completo mostrado no fim da instalação |
| "O Docker não respondeu" | Abra o Docker Desktop e veja se ele pede alguma confirmação. No Linux, `sudo systemctl start docker` |
| "A porta já está em uso" | Escolha outra, como `--porta 5191` |
| "Já existe um banco do CashFood" | Há uma instalação anterior. Siga [Trazer uma instalação manual](docs/instalacao.md#trazer-uma-instalação-manual) |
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
- Para acessar de fora da rede local, use o modo servidor com um domínio, que liga o HTTPS. Veja [Em um servidor](docs/instalacao.md#em-um-servidor).
- No Windows e no macOS, o sistema usa o Docker Desktop, gratuito para empresas com menos de 250 funcionários **e** receita anual abaixo de US$ 10 milhões.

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
- Testes: `dotnet test` (precisa do SDK do .NET 11 e do Docker). O GitHub também os roda a cada envio para `test` e a cada pull request para `prd`
- [Arquitetura](docs/arquitetura.md) · [Modelo de dados](docs/modelo-de-dados.md) · [Requisitos da ERS](docs/rastreabilidade.md) · [Rodar sem Docker](docs/instalacao.md#desenvolvimento-sem-docker-para-a-aplicação)
- Especificação de requisitos: [ERS 2.3, versão atual (PDF)](docs/ers/ERS-CashFood-2.3.pdf) · [ERS original de 2017 (PDF)](docs/ers/ERS-CashFood-1.0-original-2017.pdf)
- [Fonte da ERS](docs/ers/fonte/README.md): como editar e gerar o PDF

**Branches:** o desenvolvimento acontece em `test`, `prd` recebe apenas pull requests vindos dela e `main` tem só a estrutura de pastas.

**Licenças de terceiros:** o MediatR está fixado na 12.5.0, última versão sob Apache 2.0. A fonte Public Sans usa a SIL Open Font License (`CashFood.Web/wwwroot/fontes/OFL.txt`), o mapa usa Leaflet (BSD de 2 cláusulas, `CashFood.Web/wwwroot/leaflet/LICENSE`) com dados do OpenStreetMap (ODbL), e os ícones do Lucide, a ISC (`CashFood.Web/wwwroot/icones-LICENSE.txt`).
