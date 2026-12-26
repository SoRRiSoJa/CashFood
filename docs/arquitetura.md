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
| Options | `SefazOpcoes`, `JwtOpcoes`, `EstabelecimentoOpcoes`, `SeedOpcoes`, validadas na subida |
| Outbox | `outbox_mensagem` é gravada junto com a mudança; `ProcessadorOutbox` publica e repete com espera crescente |
| Inbox | `inbox_mensagem` evita consumir um evento duas vezes; `nfe_importacao` faz o mesmo com notas, pela chave de acesso |
| Idempotência | `chave_idempotencia`, enviada pelo Web em lançamentos, pagamentos, sangrias e produções |
| Retry | Leituras do Web repetem em falha transitória. Gravações não: poderiam duplicar |

## Consistência do estoque

- Produtos são travados sempre em ordem de id. Dois pedidos disputando a última unidade: um vende, o outro recebe "saldo insuficiente".
- `movimento_estoque` guarda cada entrada e saída com o saldo resultante. O cancelamento devolve o que aqueles movimentos tiraram, mesmo que a ficha tenha mudado depois.
- Quando o custo de um insumo muda, o evento `CustoProdutoAlterado` recalcula as fichas e os combos que dependem dele.

## Notas na SEFAZ

- Dois web services do Ambiente Nacional: `NFeDistribuicaoDFe` (NT 2014.002) entrega documentos por fila (NSU) ou por chave, e `NFeRecepcaoEvento4` recebe a Ciência da Operação. Não existe consulta por número: a busca por número é feita em `nfe_destinada`, preenchida pela fila.
- `SincronizadorSefaz` consulta de hora em hora. `sefaz_sincronia` guarda o NSU e o próximo horário permitido; reservar o horário é um único `UPDATE`, então botão e serviço nunca consultam juntos.
- Em consumo indevido (656), adota o NSU que a SEFAZ devolve e suspende tudo por 61 minutos. Consultas por chave param em 18 por hora, abaixo do limite de 20.
- As consultas não são `ICommand`: a transação ficaria aberta durante a rede. Cada documento é gravado de forma repetível.
- A ciência é um evento fiscal assinado (RSA-SHA1, exigência do leiaute) e só sai por ação do usuário.
- O XML baixado segue para `ReceberXml`, o mesmo caminho do arquivo enviado. Nota cancelada na SEFAZ não pode ser confirmada.
- Nos testes, `ISefazTransporte` é trocado por uma SEFAZ simulada, que confere a assinatura.

## Conciliação bancária

- `ExtratoLeitor` lê OFX 1.x e 2.x com a mesma varredura de marcas e tolera desvios conhecidos dos bancos: codificação diferente da declarada, linhas de saldo, vírgula decimal, data ou FITID ausentes.
- O FITID não é confiável como identidade: há bancos que o repetem ou trocam. A reimportação casa cada linha com uma já gravada, pelo FITID quando ele é único no arquivo e, depois, por data, valor e descrição.
- `Conciliador` (domínio, sem dependências) sugere por valor exato e data próxima, e soma vendas para explicar depósitos de cartão. Empate entre fornecedores diferentes não gera sugestão. Nada é conciliado sem confirmação.
- `extrato_titulo` guarda a origem do vínculo e os valores anteriores, para desfazer com exatidão.

## Entregas e rastreamento

- A entrega é uma `venda` de canal ENTREGA, sem mesa, com uma linha em `entrega`. Itens, estoque, pagamento e títulos usam o mesmo código do salão.
- **Posição:** a página do entregador lê o GPS e envia em lotes, a cada 10 segundos. O navegador para quando a tela bloqueia; para esse caso, `POST /rastreador` aceita o aplicativo OwnTracks em modo HTTP, com uma chave por entregador (só o hash é guardado).
- **Mapa:** a tela de Entregas busca as posições a cada 5 segundos e move os alfinetes. Consulta periódica basta para poucas dezenas de entregadores e passa por qualquer proxy, sem SignalR.
- **Privacidade:** posição fora do turno é descartada na API. só a última do turno é guardada, e ela some quando o turno acaba. `LimpezaRastreamento` encerra turnos com mais de 16 horas e anonimiza entregas concluídas há mais de 180 dias (`Entregas__HorasDeTurno`, `Entregas__DiasDeEndereco`). `CaminhoSeguro` tira o link do cliente dos registros. Veja [LGPD](lgpd.md).
- **Exposição:** o Web escuta em duas portas. A 8080 atende a equipe; a 8081, a única que deve ir à internet, só responde pelo celular do entregador, pelo link do cliente e pelo rastreador (`Comum/Publico.cs`).
- **Dinheiro:** o que o entregador recebe na porta só entra no caixa no acerto. Até lá, a venda fica aberta.
- Ruas do mapa: imagens do OpenStreetMap, com a atribuição exigida. A [política de uso](https://operations.osmfoundation.org/policies/tiles/) não garante o serviço; `Mapa__Url` troca o fornecedor.

## Conexões HTTP

Toda chamada HTTP é uma interface Refit; `HttpClient` não é usado direto nas telas nem nos serviços.

| Contrato | Fala com | Onde |
|---|---|---|
| `ICashFoodApi` | a API do CashFood | `CashFood.Web/Api` |
| cliente da SEFAZ | web services do Ambiente Nacional | `Infrastructure/Notas/SefazCliente.cs` |
| `ICepApi` | AwesomeAPI (CEP e coordenada) | `Infrastructure/Entregas/Entregas.cs` |

Uma integração nova segue o mesmo caminho: interface Refit na Infrastructure, atrás de uma interface da Application, com tempo limite. `ClienteWebTests` confere se cada método de `ICashFoodApi` existe na API.

## Segurança

- Senhas com PBKDF2 e sal por usuário. JWT assinado com HMAC-SHA256.
- A cada requisição a API confere se o usuário segue ativo e com o mesmo nível.
- No Web, o token fica em cookie `HttpOnly` cifrado; os formulários têm antiforgery e a página usa Content-Security-Policy sem script embutido.
- O certificado digital e a senha dele ficam cifrados (AES-256-GCM) com chave derivada de `Jwt__Chave`. Uma cópia do banco, sozinha, não permite usá-lo. Nenhuma rota o devolve.
- O link do cliente usa um endereço aleatório, limitado por minuto e válido até um dia após a conclusão. Mostra só o primeiro nome do entregador, e a posição só em rota.
- Login limitado por minuto, por IP, no Web e na API.
- O leitor de NF-e proíbe DTD e entidades externas. Os valores fiscais são relidos do XML guardado na hora de confirmar: o navegador não consegue alterá-los.

| Nível | Acesso |
|---|---|
| Entregador | Só a própria tela: turno, posição e os pedidos que estão com ele |
| Atendente | Salão, entregas, abrir e fechar caixa, clientes. Pela API, também quita contas a receber |
| Gerente | Tudo, menos usuários, certificado digital e dados do estabelecimento |
| Administrador | Tudo |

## Decisões

- **MediatR 12.5.0 fixado.** Da versão 13 em diante a licença é comercial.
- **Migrations em SQL puro**, embarcadas na Infrastructure. O migrator grava o hash de cada script e recusa subir se um já aplicado mudou.
- **Um processo por container.** O outbox roda dentro da API, com trava no banco.
- **Interface.** O mapa de mesas é a tela central do atendimento, como em outros sistemas do ramo. Cor indica estado da mesa, sempre acompanhada de texto.
- **Navegação em dois níveis.** O menu traz só as áreas de trabalho; as páginas de cada área são abas. Cadastros de configuração ficam em Ajustes, no rodapé. Tudo é definido em `CashFood.Web/Comum/Navegacao.cs`.
