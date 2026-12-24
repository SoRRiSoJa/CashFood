# Modelo de dados

Os scripts em `Sql/migrations` são a referência. Aqui está o que mudou em relação à ERS e por quê. Os campos foram preservados.

```mermaid
erDiagram
    pessoa ||--o{ telefone : tem
    pessoa ||--o| cliente : ""
    pessoa ||--o| fornecedor : ""
    pessoa ||--o| funcionario : ""
    funcionario ||--o| usuario : ""
    categoria ||--o{ grupo : ""
    grupo ||--o{ produto : ""
    produto ||--o{ ficha_tecnica : "versões"
    ficha_tecnica ||--|{ ficha_tecnica_item : ""
    produto ||--o{ ficha_tecnica_item : "componente"
    produto ||--o{ producao : "pré-preparo"
    produto ||--o{ combo_item : "opções"
    produto ||--o{ movimento_estoque : ""
    mesa ||--o{ venda : ""
    caixa ||--o{ venda : ""
    venda ||--o{ venda_item : ""
    venda_item ||--o{ venda_item_escolha : "combo"
    venda ||--o{ titulo : "a receber"
    fornecedor ||--o{ nota_fiscal : ""
    nota_fiscal ||--|{ nota_fiscal_item : ""
    nota_fiscal ||--o{ titulo : "a pagar"
    fornecedor ||--o{ fornecedor_produto : "vínculo aprendido"
```

| Na ERS | Aqui | Motivo |
|---|---|---|
| Cliente, Funcionario e Fornecedor repetindo dados; PessoaTelefone e FornecedorTelefone | `pessoa` com papéis e um só `telefone` | A mesma pessoa pode ser cliente e fornecedor sem cadastro duplo |
| PrePreparo/ProdutosPrepreparo e FichaTecnica/ProdutosFichaTecnica | `ficha_tecnica` e `ficha_tecnica_item` | Eram a mesma estrutura. Unidas, uma ficha usa outra em qualquer profundidade |
| Receita e execução do pré-preparo na mesma linha | `producao` | Registra data, rendimento real e custo de cada panela |
| Combo separado | `produto` do tipo COMBO e `combo_item` | Vende e relata como qualquer produto |
| ContasPagar e ContaReceber | `titulo` com `tipo` | Mesmos campos, um só fluxo de caixa |
| AjusteEstoque | `movimento_estoque` | Um razão para compra, venda, produção, estorno e ajuste |
| Pedido/ProdutosPedido | `nota_fiscal` e `nota_fiscal_item` | O pedido recebido é a nota |
| CFOP, CST, CSOSN e CEST como `double` | texto | Perdiam o zero à esquerda |
| Dinheiro em ponto flutuante | `numeric` | Centavos exatos |

## Ficha técnica

Exemplo da carga de demonstração:

```
Estrogonofe de carne (1 un, vendido)
├── 100 g de Estrogonofe de carne (base)   ← pré-preparo, tem saldo próprio
│   └── carne, cebola, creme de leite...   ← baixam quando a base é produzida
├── 200 g de Arroz branco cozido           ← pré-preparo
└── 40 g de Batata palha                   ← insumo
```

- Consumo do item = quantidade líquida × fator de correção.
- Custo por unidade = soma dos itens ÷ rendimento.
- Vender o prato baixa 100 g da base. A carne só baixa em `producao`.

## Tipos de produto

| Tipo | Tem saldo | Na venda |
|---|---|---|
| INSUMO, MERCADORIA, PRE_PREPARO | sim | baixa o próprio saldo |
| FICHA_TECNICA | não | explode até chegar em algo com saldo |
| COMBO | não | explode as opções escolhidas |
