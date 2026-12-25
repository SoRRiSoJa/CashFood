# Guia de uso

Para instalar e fazer a primeira venda, veja o [README](../README.md).

- [Preparar a casa](#preparar-a-casa)
- [Hoje: os indicadores da casa](#hoje-os-indicadores-da-casa)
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

## Hoje: os indicadores da casa

A tela **Hoje** resume a operação para gerente e administrador. Escolha no alto **Hoje**, **7 dias** ou **4 semanas**. Ela se atualiza sozinha a cada minuto.

**A comparação é sempre justa.** Às 15h de uma sexta, o faturamento é comparado com a média das últimas quatro sextas *até as 15h*. Em 7 dias e 4 semanas, a comparação é com o período anterior de mesmo tamanho. Sem histórico suficiente, aparece "sem histórico para comparar".

| Indicador | Como é calculado | Para que serve |
|---|---|---|
| Gasto por pessoa | Faturamento ÷ pessoas informadas ao abrir as mesas | Saber se a equipe está oferecendo bebida, entrada e sobremesa |
| Giro de mesas | Mesas fechadas ÷ mesas ativas, por dia de funcionamento | Saber se falta mesa ou se falta cliente |
| CMV | Custo das fichas técnicas ÷ faturamento | Comparar com a meta definida em **Ajustes > Estabelecimento** |
| Cancelamentos | Valor cancelado ÷ valor lançado | Notar erros de lançamento ou de cozinha. Reduzir a quantidade de um item não conta |
| Quando a casa enche | Média de pessoas que chegam por hora e dia da semana, em 4 semanas | Montar a escala |
| Dura, no ritmo atual | Valor em estoque ÷ consumo médio por dia em 4 semanas | Evitar dinheiro parado e falta |
| Perdas em ajustes | Valor dos ajustes de estoque para baixo | Ver quanto se perde fora das vendas |
| Saldo previsto | Saldo das contas − a pagar vencido e dos próximos 7 dias + a receber dos próximos 7 dias | Saber se o caixa aguenta a semana |

**Cardápio: vende bem ou rende bem?** separa os produtos em quatro grupos, sempre com as últimas 4 semanas e comparando cada um com os da mesma categoria:

| Grupo | O que fazer |
|---|---|
| Vende bem e rende bem | Manter como está e dar destaque |
| Vende bem, rende pouco | Rever preço, porção ou custo |
| Vende pouco, rende bem | Sugerir mais e mudar de lugar no cardápio |
| Vende pouco e rende pouco | Repensar ou tirar |

O CMV do painel é o **teórico**: o que deveria ter sido gasto segundo as fichas. Desperdício e porção maior só aparecem quando você conta o estoque e registra a diferença em **Estoque > Saldos**.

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

Sem o XML, busque a nota na SEFAZ ou use **Digitar nota**.

### Buscar a nota na SEFAZ

Serve para quando o fornecedor não mandou o XML. O administrador prepara uma vez:

1. Confira o CNPJ em **Ajustes > Estabelecimento**.
2. Em **Ajustes > Certificado**, envie o certificado e-CNPJ **tipo A1** (arquivo `.pfx` ou `.p12`) e a senha. O tipo A3, em cartão ou token, não funciona.

Daí em diante, o CashFood consulta a SEFAZ de hora em hora. Em **Estoque > Notas de entrada > Buscar na SEFAZ**:

1. Procure pelo **número**, pelo fornecedor ou pela **chave de acesso** de 44 posições do DANFE.
2. Clique em **Dar ciência e baixar**. O sistema registra a Ciência da Operação na SEFAZ e recebe o XML.
3. Confira os itens como em qualquer nota importada.

![Notas emitidas para o CNPJ da casa](imagens/sefaz.png)

O que saber antes:

- **O número só acha notas que já estão na lista.** A SEFAZ não tem busca por número. Se a nota não aparecer, cole a chave de acesso.
- **A lista começa quando você ativa.** Na primeira consulta, a SEFAZ pode responder que não há nada: ela passa a guardar a fila a partir daí. Pela chave, dá para buscar notas dos últimos 90 dias.
- **A ciência é um registro fiscal** em nome da empresa. Diz que você sabe que a nota existe, sem confirmar a compra. Combine com seu contador quem envia a resposta final (confirmação ou recusa), que o CashFood não envia.
- **Há limites.** A SEFAZ aceita uma consulta da fila por hora e 20 por chave. Passar disso bloqueia o CNPJ por uma hora, então o CashFood para antes. Se o contador ou outro sistema usa o mesmo CNPJ, o limite é dividido entre eles.
- **Certificado vence em um ano.** A tela avisa 30 dias antes.

### Corrigir o saldo

Em **Estoque > Saldos**, clique em **Ajustar**, informe a quantidade contada e o motivo. Todo ajuste, compra e venda fica registrado em **Movimentos**.

## Financeiro

- **A pagar** recebe as parcelas das notas. Aluguel, luz e salários entram por **Lançar despesa**.
- **A receber** recebe as vendas no cartão, com vencimento pelo prazo da forma de pagamento.
- Quando o dinheiro sair ou entrar, use **Pagar** ou **Receber** para dar baixa.

### Conciliar com o extrato do banco

1. No site do banco, baixe o extrato da conta corrente em **OFX** (alguns chamam de Money).
2. Em **Financeiro > Conciliação**, escolha a conta e envie o arquivo. Repetir o período não duplica nada.
3. Para cada linha, o sistema sugere o lançamento de mesmo valor em data próxima. Um depósito da operadora de cartão é comparado com a soma das vendas, já sem as taxas.
4. Confira e use **Conciliar**, ou **Conciliar todas as sugestões**. O que estava em aberto é quitado na data do banco.

![Linhas do extrato com as sugestões](imagens/conciliacao.png)

| Situação | O que fazer |
|---|---|
| Tarifa ou outra linha que não está no sistema | **Resolver > Criar um lançamento novo** |
| Boleto pago com juros ou desconto | **Resolver**, escolha a conta e marque **Registrar a diferença como juros ou desconto** |
| Uma linha para vários lançamentos | **Resolver** e marque todos; a soma aparece embaixo |
| Aplicação automática e outras linhas que não interessam | **Ignorar** |
| Conciliou errado | Em **Conciliadas**, use **Desfazer** |

No alto da página, compare o saldo do banco com o do CashFood. Se tudo estiver conciliado e ainda houver diferença, confira o **saldo inicial** em **Ajustes > Contas correntes**.

## Relatórios

| Relatório | Responde |
|---|---|
| Faturamento | Quanto vendi em cada dia, para quantas pessoas, e qual o gasto médio por mesa? |
| Produtos | O que mais vende e o que dá mais resultado? |
| Fluxo de caixa | Quanto entrou, quanto saiu e o que ainda vence? |
| Clientes por bairro | De onde vêm meus clientes? |

## Palavras do sistema

- **Chave de acesso:** as 44 posições impressas no DANFE, que identificam a nota.
- **CMV:** custo da mercadoria vendida, em porcentagem do preço. Um prato que custa R$ 7,80 e é vendido por R$ 22,00 tem CMV de 35,5%.
- **Conciliação:** conferir o extrato do banco com o que está no sistema.
- **Custo médio:** média ponderada entre o que havia no estoque e o que chegou.
- **Giro de mesas:** quantas vezes cada mesa foi usada no dia.
- **Permanência:** tempo entre abrir e fechar a mesa.
- **Sangria:** retirada de dinheiro da gaveta.
- **Suprimento:** reforço de dinheiro na gaveta.
- **Turno:** o período entre abrir e fechar o caixa.
