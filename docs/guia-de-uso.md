# Guia de uso

Para instalar e fazer a primeira venda, veja o [README](../README.md).

- [Preparar a casa](#preparar-a-casa)
- [Salão](#salão)
- [Caixa](#caixa)
- [Cozinha](#cozinha)
- [Estoque e notas](#estoque-e-notas)
- [Financeiro](#financeiro)
- [Relatórios](#relatórios)
- [Palavras do sistema](#palavras-do-sistema)

## Preparar a casa

Faça uma vez, nesta ordem:

1. **Ajustes > Estabelecimento:** nome, CNPJ, endereço e a meta de CMV. O nome sai na conta impressa.
2. **Ajustes > Usuários:** crie um usuário por pessoa. Assim, cada venda e cada turno mostram quem fez.
3. **Ajustes > Mesas:** o sistema já vem com 12. Acrescente ou altere os lugares.
4. **Ajustes > Formas de pagamento:** confira prazos e taxas. Os valores que vêm prontos são exemplos; use os do seu contrato com a operadora.
5. **Estoque > Notas de entrada:** importe os XMLs das últimas compras. É o jeito mais rápido de cadastrar fornecedores, insumos e custos.
6. **Cozinha > Fichas técnicas:** primeiro os pré-preparos, depois os pratos.

## Salão

| Cor da mesa | Significado |
|---|---|
| Branca | Livre |
| Verde | Ocupada |
| Amarela | Conta pedida |

- **Abrir:** toque em uma mesa livre e informe o número de pessoas.
- **Lançar:** toque nos produtos, escreva a observação se precisar ("sem cebola") e clique em **Lançar**. O estoque baixa nesse momento.
- **Corrigir:** use **+** e **−** ou **Cancelar**. O estoque volta sozinho.
- **Trocar de lugar:** **Mudar de mesa** leva tudo. **Transferir** leva só um item para outra mesa ocupada.
- **Identificar cliente:** busca pelo nome ou CPF e alimenta o relatório de clientes.
- **Pedir a conta:** muda a mesa para amarelo. A conta aberta pode ser impressa.

### Dividir a conta

Em **Receber pagamento**, escolha:

- **Tudo:** quita a mesa.
- **Alguns itens:** cada pessoa paga o que consumiu.
- **Um valor avulso:** útil para dividir em partes iguais.

Repita até o valor a pagar chegar a zero. Cada pagamento pode usar uma forma diferente.

## Caixa

Só existe um caixa aberto por vez.

1. **Abrir caixa** com o troco que está na gaveta.
2. Durante o turno, o gerente registra **Suprir** (entrou dinheiro que não é venda) e **Sangrar** (saiu dinheiro da gaveta).
3. **Fechar caixa** com o dinheiro contado. O sistema mostra se faltou ou sobrou.
4. O gerente abre o turno na lista e clica em **Marcar como conferido**.

![Caixa aberto com o dinheiro esperado na gaveta](imagens/passo-caixa.png)

## Cozinha

### Qual tipo de produto usar?

| Tipo | Use para | Exemplo |
|---|---|---|
| Insumo | O que você compra para cozinhar | Farinha, carne |
| Mercadoria | O que compra e revende pronto | Refrigerante em lata |
| Pré-preparo | O que a cozinha produz e guarda | Molho, arroz cozido |
| Ficha técnica | O prato montado na hora | X-burger |
| Combo | Vários produtos por um preço | Lanche + bebida |

### Fichas técnicas

- **Quantidade** é o peso limpo, já descascado.
- **Fator** compensa a perda na limpeza: peso bruto ÷ peso limpo. Se 1.000 g de cebola viram 900 g, o fator é 1,11. Sem perda, deixe 1.
- **Rendimento** é quanto a receita produz. Uma panela de molho que rende 3 litros tem rendimento 3 (ou 3.000, se a unidade for ml).
- Uma ficha pode usar outra. O prato usa 200 g do pré-preparo "Arroz cozido", por exemplo.
- Quando o preço de um ingrediente muda, o custo dos pratos se atualiza sozinho.

### Produção

Pré-preparo precisa ser produzido antes de ser vendido em um prato. Em **Cozinha > Produção**, escolha o item, informe quanto planejou e quanto de fato rendeu. Os ingredientes saem do estoque e o pré-preparo entra.

### Combos

Crie em **Cozinha > Combos > Novo combo** e monte as etapas, como lanche, acompanhamento e bebida. Uma opção mais cara pode ter valor adicional. Na mesa, o sistema pergunta a escolha de cada etapa.

## Estoque e notas

### Importar a NF-e do fornecedor

1. Em **Estoque > Notas de entrada**, escolha o arquivo `.xml` (o fornecedor costuma mandar por e-mail) e clique em **Ler nota**.
2. Ligue cada item a um produto seu ou crie um novo ali mesmo.
3. Confira a embalagem: uma caixa com 12 latas entra como 12 unidades.
4. Confira os vencimentos e clique em **Dar entrada no estoque**.

Na próxima nota do mesmo fornecedor, os itens já vêm ligados. A mesma nota não entra duas vezes.

![Conferência dos itens da NF-e](imagens/nfe.png)

Sem o XML, use **Digitar nota**.

### Corrigir o saldo

Em **Estoque > Saldos**, clique em **Ajustar**, informe a quantidade contada e o motivo. Todo ajuste, compra e venda fica registrado em **Movimentos**.

## Financeiro

- **A pagar** recebe as parcelas das notas. Aluguel, luz e salários entram por **Lançar despesa**.
- **A receber** recebe as vendas no cartão, com vencimento pelo prazo da forma de pagamento.
- Quando o dinheiro sair ou entrar, use **Pagar** ou **Receber** para dar baixa.

## Relatórios

| Relatório | Responde |
|---|---|
| Faturamento | Quanto vendi em cada dia, para quantas pessoas, e qual o gasto médio por mesa? |
| Produtos | O que mais vende e o que dá mais resultado? |
| Fluxo de caixa | Quanto entrou, quanto saiu e o que ainda vence? |
| Clientes por bairro | De onde vêm meus clientes? |

## Palavras do sistema

- **CMV:** custo da mercadoria vendida, em porcentagem do preço. Um prato que custa R$ 7,80 e é vendido por R$ 22,00 tem CMV de 35,5%.
- **Custo médio:** média ponderada entre o que havia no estoque e o que chegou.
- **Sangria:** retirada de dinheiro da gaveta.
- **Suprimento:** reforço de dinheiro na gaveta.
- **Turno:** o período entre abrir e fechar o caixa.
