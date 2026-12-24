# Arquitetura

```
navegador ──► Web (Razor Pages) ──HTTP──► API ──► Application ──► Domain
                                           │           ▲
                                           └► Infrastructure ──► PostgreSQL
```

O Web referencia o projeto Application só para usar os mesmos DTOs. Ele não registra handlers nem tem acesso ao banco.

## Caminho de um comando

1. O controller traduz a requisição em um comando do MediatR.
2. `ValidacaoBehavior` roda os validators do FluentValidation.
3. `TransacaoBehavior` abre a transação. Se o comando implementa `IIdempotente`, grava a chave na mesma transação; chave repetida devolve 409.
4. O handler carrega as entidades com `FOR UPDATE`, aplica as regras do domínio e grava pelos repositórios.
5. `Result` com sucesso confirma a transação. Falha desfaz tudo e vira `ProblemDetails`.

Consultas pulam os passos 3 e 4 e leem DTOs direto com Dapper.

## Padrões e onde estão

| Padrão | Onde |
|---|---|
| CQRS, vertical slices | `CashFood.Application/<área>`: comando, validator, handler e DTO juntos |
| Repository e Unit of Work | Interfaces na Application, implementação com Dapper na Infrastructure |
| Result | `Domain/Comum/Resultado.cs`. Exceção é só para o inesperado |
| Options | `JwtOpcoes`, `EstabelecimentoOpcoes`, `SeedOpcoes`, validadas na subida |
| Outbox | `outbox_mensagem` é gravada junto com a mudança; `ProcessadorOutbox` publica e repete com espera crescente |
| Inbox | `inbox_mensagem` evita consumir um evento duas vezes; `nfe_importacao` faz o mesmo com notas, pela chave de acesso |
| Idempotência | `chave_idempotencia`, enviada pelo Web em lançamentos, pagamentos, sangrias e produções |
| Retry | Leituras do Web repetem em falha transitória. Gravações não: poderiam duplicar |

## Consistência do estoque

- Produtos são travados sempre em ordem de id. Dois pedidos disputando a última unidade: um vende, o outro recebe "saldo insuficiente".
- `movimento_estoque` guarda cada entrada e saída com o saldo resultante. O cancelamento devolve o que aqueles movimentos tiraram, mesmo que a ficha tenha mudado depois.
- Quando o custo de um insumo muda, o evento `CustoProdutoAlterado` recalcula as fichas e os combos que dependem dele.

## Segurança

- Senhas com PBKDF2 e sal por usuário. JWT assinado com HMAC-SHA256.
- A cada requisição a API confere se o usuário segue ativo e com o mesmo nível.
- No Web, o token fica em cookie `HttpOnly` cifrado; os formulários têm antiforgery e a página usa Content-Security-Policy sem script embutido.
- Login limitado por minuto, por IP, no Web e na API.
- O leitor de NF-e proíbe DTD e entidades externas. Os valores fiscais são relidos do XML guardado na hora de confirmar: o navegador não consegue alterá-los.

| Nível | Acesso |
|---|---|
| Atendente | Salão, abrir e fechar caixa, clientes. Pela API, também quita contas a receber |
| Gerente | Tudo, menos usuários e dados do estabelecimento |
| Administrador | Tudo |

## Decisões

- **MediatR 12.5.0 fixado.** Da versão 13 em diante a licença é comercial.
- **Migrations em SQL puro**, embarcadas na Infrastructure. O migrator grava o hash de cada script e recusa subir se um já aplicado mudou.
- **Um processo por container.** O outbox roda dentro da API, com trava no banco.
- **Interface.** O mapa de mesas é a tela central do atendimento, como em outros sistemas do ramo. Cor indica estado da mesa, sempre acompanhada de texto.
- **Navegação em dois níveis.** O menu traz só as áreas de trabalho; as páginas de cada área são abas. Cadastros de configuração ficam em Ajustes, no rodapé. Tudo é definido em `CashFood.Web/Comum/Navegacao.cs`.
