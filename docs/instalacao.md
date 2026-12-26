# Instalação detalhada

Para instalar pela primeira vez, siga o [README](../README.md#instalar). Aqui estão os detalhes.

## O que acontece com os dados ao desligar o computador

Os containers são só o programa. O banco fica em um volume do Docker (`cashfood_dados`), gravado no disco. Desligar, reiniciar, atualizar ou recriar os containers não mexe nele. Se faltar energia, o PostgreSQL recupera sozinho tudo o que já estava confirmado.

O que **apaga** os dados: `docker compose down -v`, `docker volume rm`, a limpeza de volumes, **Clean / Purge data** ou a desinstalação do Docker Desktop, e um disco com defeito. Por isso existe a cópia diária: guarde-a também fora do computador.

## O que o instalador faz

1. Confere os parâmetros e instala o Docker, se faltar (pergunta antes).
2. Baixa a versão do GitHub e monta as imagens.
3. Cria senhas aleatórias, escolhe portas livres e liga o sistema.
4. No modo desktop, cria o ícone. Nos dois modos, cria o comando `cashfood`.

| | Linux e macOS | Windows |
|---|---|---|
| Pasta | `~/.local/share/cashfood` (como root, `/opt/cashfood`) | `%LOCALAPPDATA%\CashFood` |
| Senhas e opções | `.env`, nessa pasta | igual |
| Cópias do banco | `backups`, nessa pasta | igual |

| Opção | No Windows | Para quê |
|---|---|---|
| `--modo desktop` ou `servidor` | `-Modo` | `desktop` é o padrão |
| `--demo` | `-Demo` | Restaurante de exemplo, só em instalação nova |
| `--rede` | `-Rede` | No desktop, aceita outros aparelhos da rede |
| `--senha` | `-Senha` | Senha do `admin`, só em instalação nova |
| `--porta` | `-Porta` | Porta das telas. Padrão: 5190 |
| `--dominio` | `-Dominio` | Servidor: endereço da equipe, com HTTPS |
| `--dominio-entregas` | `-DominioEntregas` | Endereço do entregador e do cliente, com HTTPS |
| `--backups` | `-Backups` | Pasta das cópias do banco |
| `--pasta` | `-Pasta` | Pasta da instalação |
| `--versao` | `-Versao` | Branch ou tag do GitHub. Padrão: `prd` |
| `--sim` | `-Sim` | Não pergunta nada |

Para mudar uma opção depois, rode o instalador de novo só com ela. O resto fica como estava.

**Tablet ou celular:** instale com `--rede` e abra `http://IP-DO-COMPUTADOR:5190` no aparelho, na mesma rede Wi-Fi. Se não abrir, libere a porta 5190 no firewall. Nessa rede não há HTTPS: use uma da equipe, separada da dos clientes.

## Em um servidor

Serve para uma máquina na empresa ou na nuvem, com Linux. O sistema liga sozinho com o servidor e não abre navegador.

**Na nuvem, use sempre um domínio.** Sem ele não há HTTPS, e senhas e dados passam em texto claro pela internet. Aponte os domínios para o servidor, libere as portas 80 e 443 e rode:

```bash
curl -fsSL https://raw.githubusercontent.com/SoRRiSoJa/CashFood/prd/instalar.sh | sudo bash -s -- \
  --modo servidor --dominio gestao.minhaloja.com.br --dominio-entregas entregas.minhaloja.com.br --sim
```

O certificado HTTPS é obtido e renovado sozinho. `--dominio-entregas` é opcional. Com `--dominio`, a porta 5190 deixa de atender a rede: a equipe só entra pelo HTTPS.

**Na rede da empresa**, `--modo servidor` sozinho atende em `http://IP-DO-SERVIDOR:5190`. Não abra essa porta para a internet.

No servidor não há ícone, então agende a cópia diária com `sudo crontab -e`:

```
0 4 * * * /usr/local/bin/cashfood backup
```

## Sair da demonstração

⚠️ Isto **apaga todos os dados** do banco atual, para começar vazio. Na pasta da instalação, troque para `DEMO=false` no `.env` e rode:

```bash
docker compose --project-directory app --env-file .env down
docker volume rm cashfood_dados
cashfood
```

A senha do `admin` volta a ser a do `.env`.

## Trazer uma instalação manual

Quem instalou pelo Git já tem um banco, e ele só abre com as senhas do `.env` antigo. Copie esse arquivo para a pasta da instalação antes de rodar o instalador:

```bash
cd CashFood && docker compose down          # sem -v
mkdir -p ~/.local/share/cashfood && cp .env ~/.local/share/cashfood/
curl -fsSL https://raw.githubusercontent.com/SoRRiSoJa/CashFood/prd/instalar.sh | bash
```

O instalador reconhece o banco, guarda uma cópia e continua dele. Sem o `.env`, ele para e não altera nada.

## Instalação manual com Docker

Requisitos: Git e Docker com o plugin Compose 2.24 ou mais novo. Cerca de 4 GB de disco para as imagens. Baixe com `git clone -b prd https://github.com/SoRRiSoJa/CashFood.git` e, dentro da pasta:

1. Crie o arquivo de configuração:

   ```bash
   cp .env.example .env
   openssl rand -hex 32    # rode uma vez para cada segredo
   ```

   | Variável | Para quê |
   |---|---|
   | `DB_SENHA` | Senha do PostgreSQL. Só vale na criação do volume |
   | `JWT_CHAVE` | Assina os tokens. Mínimo de 32 caracteres; trocar encerra todas as sessões e exige reenviar o certificado digital |
   | `ADMIN_SENHA` | Senha inicial do usuário `admin`. Só é usada na primeira subida |
   | `DEMO` | `true` carrega produtos, fichas, clientes e 30 dias de vendas fictícias |
   | `DIAS_ENDERECO` | Dias até apagar nome, telefone e endereço das entregas concluídas. Padrão: 180 |
   | `SWAGGER` | `false` desliga o Swagger |
   | `SEFAZ_AMBIENTE` | `PRODUCAO` ou `HOMOLOGACAO` (notas de teste, sem valor fiscal) |
   | `SEFAZ_AUTOMATICO` | `true` consulta a SEFAZ de hora em hora quando há certificado; `false`, só pelo botão |
   | `PUBLICO_URL`, `DOMINIO`, `PUBLICO_PORTA` | Entregas pela internet. Veja [abaixo](#entregas-na-internet) |
   | `MAPA_URL` | Endereço das imagens do mapa, no formato `https://.../{z}/{x}/{y}.png`. O padrão é o OpenStreetMap |
   | `DB_PORTA`, `API_PORTA`, `WEB_PORTA` | Portas no computador (5433, 5180 e 5190) |
   | `WEB_ENDERECO` | `127.0.0.1` atende só este computador; `0.0.0.0`, a rede toda |
   | `DOMINIO_EQUIPE`, `EQUIPE_ATRAS_DE_PROXY` | Telas da equipe com HTTPS. Use as duas juntas, com `WEB_ENDERECO=127.0.0.1` |

2. Suba:

   ```bash
   docker compose up -d --build
   docker compose ps          # db e api devem aparecer como healthy
   ```

   A API aplica as migrations e os seeds sozinha antes de aceitar conexões.

3. Abra http://localhost:5190 e entre como `admin`.

O banco e a API só escutam em `127.0.0.1`. O Web escuta em todas as interfaces, para os tablets do salão.
Fora da rede local, use HTTPS: sem ele, o cookie de sessão viaja em texto claro.

## Primeiros passos em uma casa nova

1. **Ajustes > Estabelecimento**: dados da empresa e a meta de CMV.
2. **Ajustes > Usuários**: um usuário por pessoa.
3. **Ajustes > Formas de pagamento**: confira prazos e taxas da sua operadora de cartão.
4. **Ajustes > Mesas** e **Grupos e categorias**.
5. **Estoque > Notas de entrada**: importe os XMLs das últimas compras. Isso já cadastra fornecedores, insumos e custos.
6. **Cozinha > Fichas técnicas**: primeiro os pré-preparos, depois os pratos.
7. **Caixa**: abra o turno. O salão fica liberado.

## Entregas na internet

O mapa funciona na loja sem configuração extra. Para o celular do entregador e o link do cliente funcionarem **na rua**, é preciso um endereço na internet com HTTPS: sem ele, o navegador não libera o GPS.

O CashFood separa essas telas em outra porta (5195). Só ela deve ser publicada. **Nunca publique a 5190**, que atende a equipe: para isso existe o [modo servidor com domínio](#em-um-servidor).

**Opção 1: domínio próprio.** Precisa de um domínio apontado para o IP da loja e das portas 80 e 443 liberadas no roteador. Em conexões sem IP público (CGNAT), use a opção 2.

Com o instalador, rode-o de novo com `--dominio-entregas entregas.minhaloja.com.br`. Na instalação manual:

```bash
# no .env
DOMINIO=entregas.minhaloja.com.br
PUBLICO_URL=https://entregas.minhaloja.com.br
```

```bash
docker compose --profile internet up -d
```

O componente `internet` (Caddy) obtém e renova o certificado HTTPS sozinho.

**Opção 2: túnel.** Um túnel, como o Cloudflare Tunnel, dispensa abrir portas no roteador. Aponte-o para `http://localhost:5195` e informe o endereço em `PUBLICO_URL`. O tráfego passa pelo fornecedor do túnel.

Depois:

1. Confira se `https://seu-endereco/` abre a entrada do entregador e se `https://seu-endereco/Caixa` responde "não encontrado".
2. Em **Entregas > Entregadores**, crie o acesso de cada pessoa.
3. Cada entregador abre o endereço no celular, entra e inicia o turno.

**Tela bloqueada.** O navegador só envia a posição com a página aberta. Para enviar o tempo todo, o entregador instala o [OwnTracks](https://owntracks.org/), gratuito, toca em **Usar o OwnTracks** na tela dele e depois em **Configurar OwnTracks**. A posição vai direto para o seu servidor e continua valendo só durante o turno.

**Localização é dado pessoal.** Informe o entregador antes de usar e converse com quem cuida do jurídico da casa. O sistema guarda só a última posição e a apaga no fim do turno. Veja [LGPD](lgpd.md).

## Desenvolvimento sem Docker para a aplicação

Requer o SDK do .NET 11. O banco pode continuar no Compose.

```bash
docker compose up -d db
export ConnectionStrings__CashFood="Host=localhost;Port=5433;Database=cashfood;Username=cashfood;Password=<DB_SENHA>"
export Jwt__Chave="<JWT_CHAVE>" Seed__AdminSenha="<ADMIN_SENHA>"
dotnet run --project CashFood.API      # http://localhost:5180
dotnet run --project CashFood.Web      # em outro terminal, http://localhost:5190
```

## Backup e restauração

```bash
cashfood backup                 # guarda uma cópia agora e mostra onde
cashfood restaurar ARQUIVO      # troca o banco atual pelo da cópia
```

A restauração confere o arquivo, guarda uma cópia do banco atual e só então faz a troca. Se falhar, o banco atual continua como estava. As cópias têm dados pessoais: guarde-as em lugar protegido. Uma cópia antiga traz de volta o que foi [eliminado pela LGPD](lgpd.md).

Guarde também o `.env`. Ao restaurar em outro computador, use o mesmo `JWT_CHAVE`: o certificado digital é cifrado com ele.

Na instalação manual:

```bash
docker compose exec -T db pg_dump -U cashfood -Fc cashfood > cashfood.dump
docker compose stop api web
docker compose exec -T db pg_restore -U cashfood -d cashfood --clean --if-exists < cashfood.dump
docker compose start api web
```

## Atualização

`cashfood atualizar` guarda uma cópia do banco, baixa a versão nova e a monta antes de trocar. Se a montagem falhar, a versão anterior continua funcionando. Na instalação manual, faça o backup e rode `git pull` e `docker compose up -d --build`. As mudanças no banco são aplicadas na subida.

## Problemas comuns

| Sintoma | Causa provável |
|---|---|
| `defina DB_SENHA no arquivo .env` | Falta o `.env` na raiz |
| API reinicia com erro de senha do banco | `DB_SENHA` mudou depois que o volume foi criado. Volte a senha antiga ou altere-a no PostgreSQL |
| API não sobe e acusa hash de migration | Um script já aplicado foi editado. Desfaça a edição e crie uma migration nova |
| "O servidor não respondeu" no Web | A API ainda está subindo ou caiu: `docker compose logs api` |
| "O segredo da aplicação mudou" ao usar a SEFAZ | `JWT_CHAVE` foi trocado. Envie o certificado de novo em Ajustes |
| "A SEFAZ não respondeu" | Sem internet, serviço fora do ar ou firewall. A API precisa acessar `www.nfe.fazenda.gov.br` e `www1.nfe.fazenda.gov.br` na porta 443 |
| `invalid digest` ao dar ciência, rodando sem Docker no Fedora ou RHEL | O sistema bloqueia SHA-1, exigido pela NF-e. Rode a API com `OPENSSL_ENABLE_SHA1_SIGNATURES=1`. A imagem Docker não tem esse bloqueio |
| Mapa sem ruas | Sem internet, ou o serviço de mapas recusou o acesso. Troque `MAPA_URL` |
| "Localização" não liga no celular | O endereço não é HTTPS, ou a permissão foi negada no navegador |
| Rua não aparece ao digitar o CEP | CEP desconhecido ou `cep.awesomeapi.com.br` fora do ar. Marque o ponto no mapa |
| Porta em uso | Troque `WEB_PORTA`, `API_PORTA`, `DB_PORTA` ou `PUBLICO_PORTA` no `.env` |

Na instalação manual, `docker compose down` para tudo e mantém os dados. Com `-v`, apaga o banco.
