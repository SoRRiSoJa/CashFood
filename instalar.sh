#!/usr/bin/env bash
# Instala ou atualiza o CashFood no Linux e no macOS.
#   curl -fsSL https://raw.githubusercontent.com/SoRRiSoJa/CashFood/prd/instalar.sh | bash
#   curl -fsSL https://raw.githubusercontent.com/SoRRiSoJa/CashFood/prd/instalar.sh | bash -s -- --demo
# Rodar de novo atualiza o programa e mantém os dados. Compatível com o bash 3.2 do macOS.
set -euo pipefail

ajuda() {
  cat <<'TXT'
Opções do instalador:

  --modo desktop|servidor   desktop cria o ícone e abre o navegador (padrão);
                            servidor liga sozinho e atende pela rede
  --demo                    começa com um restaurante de exemplo
  --rede                    no desktop, aceita tablets e celulares da mesma rede
  --senha SENHA             senha do usuário admin (padrão: uma aleatória, mostrada no fim)
  --porta N                 porta das telas (padrão: 5190)
  --dominio D               servidor: endereço da equipe, com HTTPS automático
  --dominio-entregas D      endereço do entregador e do cliente, com HTTPS automático
  --backups PASTA           onde guardar as cópias diárias do banco
  --pasta PASTA             onde instalar
  --versao V                branch ou tag do GitHub (padrão: prd)
  --sim                     não pergunta nada; aceita instalar o Docker
TXT
}

principal() {
  local MODO="" DEMO="" REDE="" SENHA="" PORTA="" DOMINIO="" ENTREGAS="" BACKUPS="" PASTA="" VERSAO="" SIM=false ATUALIZANDO=false
  local REPO=${CASHFOOD_REPO:-SoRRiSoJa/CashFood} NOME=${CASHFOOD_NOME:-cashfood}
  local RAIZ; [ "$(id -u)" = 0 ] && RAIZ=true || RAIZ=false

  while [ $# -gt 0 ]; do
    case "$1" in
      --demo) DEMO=true ;; --rede) REDE=true ;; --sim) SIM=true ;;
      --baixar) ;; # vindo de "cashfood atualizar": sem opção nenhuma
      -h | --help) ajuda; return ;;
      --modo | --senha | --porta | --dominio | --dominio-entregas | --backups | --pasta | --versao)
        [ $# -ge 2 ] && [ -n "$2" ] || parar "Falta o valor de $1"
        case "$1" in
          --modo) MODO=$2 ;; --senha) SENHA=$2 ;; --porta) PORTA=$2 ;; --dominio) DOMINIO=$2 ;; --dominio-entregas) ENTREGAS=$2 ;;
          --backups) BACKUPS=$2 ;; --pasta) PASTA=$2 ;; --versao) VERSAO=$2 ;;
        esac; shift ;;
      *) ajuda >&2; parar "Opção desconhecida: $1" ;;
    esac; shift
  done

  # Tudo é conferido antes de mexer no computador.
  if [ -z "$PASTA" ]; then if $RAIZ; then PASTA=/opt/$NOME; else PASTA="$HOME/.local/share/$NOME"; fi; fi
  case "$PASTA$BACKUPS" in *[\'\"\$\\]*) parar "Use uma pasta sem aspas, cifrão ou barra invertida no nome." ;; esac
  case "$PASTA" in /*) ;; *) PASTA="$PWD/$PASTA" ;; esac
  case "$BACKUPS" in "" | /*) ;; *) BACKUPS="$PWD/$BACKUPS" ;; esac
  ENV="$PASTA/.env"
  # Depois de uma falha, rodar de novo continua a instalação. Um .env sem a marca veio de instalação manual: tem dados.
  [ -f "$ENV" ] && [ "$(ler CASHFOOD_PRONTO)" != nao ] && ATUALIZANDO=true
  [ -n "$MODO" ] || MODO=$(ler CASHFOOD_MODO); [ -n "$MODO" ] || { [ -n "$DOMINIO" ] && MODO=servidor || MODO=desktop; }
  [ -n "$VERSAO" ] || VERSAO=$(ler CASHFOOD_VERSAO); [ -n "$VERSAO" ] || VERSAO=prd
  case "$MODO" in desktop | servidor) ;; *) parar "--modo aceita desktop ou servidor" ;; esac
  [ "$MODO" = desktop ] && [ -n "$DOMINIO" ] && parar "--dominio é do modo servidor. Para as entregas na rua, use --dominio-entregas"
  [ -z "$SENHA" ] || valido "$SENHA" '^[A-Za-z0-9._-]{8,}$' || parar "A senha precisa de 8 ou mais letras, números, ponto, hífen ou sublinhado."
  [ -z "$PORTA" ] || valido "$PORTA" '^[0-9]{2,5}$' || parar "Porta inválida: $PORTA"
  local d; for d in "$DOMINIO" "$ENTREGAS"; do [ -z "$d" ] || valido "$d" '^([A-Za-z0-9-]+\.)+[A-Za-z]{2,}$' || parar "Domínio inválido: $d. Informe sem https://, como loja.exemplo.com.br"; done
  [ -z "$DOMINIO" ] || [ "$DOMINIO" != "$ENTREGAS" ] || parar "O domínio da equipe e o das entregas precisam ser diferentes."
  valido "$VERSAO" '^[A-Za-z0-9._/-]+$' || parar "Versão inválida: $VERSAO"
  command -v curl >/dev/null || parar "Instale o curl e rode de novo."

  $ATUALIZANDO && titulo "Atualizando o CashFood em $PASTA" || titulo "Instalando o CashFood ($MODO) em $PASTA"
  garantir_docker

  # ---------------------------------------------------------- programa
  passo "Baixando a versão $VERSAO"
  mkdir -p "$PASTA"; chmod 700 "$PASTA"
  rm -rf "$PASTA/app.novo"; mkdir "$PASTA/app.novo"
  curl -fsSL --retry 3 "${CASHFOOD_PACOTE:-https://codeload.github.com/$REPO/tar.gz/$VERSAO}" -o "$PASTA/pacote.tar.gz" || parar "Não consegui baixar a versão $VERSAO. Confira a internet e o nome da versão."
  tar -xzf "$PASTA/pacote.tar.gz" -C "$PASTA/app.novo" --strip-components=1 || parar "O arquivo baixado está incompleto. Rode de novo."
  rm -f "$PASTA/pacote.tar.gz"
  [ -f "$PASTA/app.novo/instalador/cashfood" ] || parar "A versão $VERSAO não tem instalador."

  export CASHFOOD_PASTA="$PASTA" CASHFOOD_APP="$PASTA/app.novo"
  local NOVO="$PASTA/app.novo/instalador/cashfood"

  # ---------------------------------------------------------- configuração
  local ADMIN=""
  if $ATUALIZANDO; then
    [ -z "$SENHA" ] || echo "    A senha do admin já existe: --senha foi ignorada. Troque em Ajustes > Usuários."
    [ -z "$DEMO" ] || echo "    O restaurante de exemplo só entra em instalação nova: --demo foi ignorada."
  else
    if [ -f "$ENV" ]; then bash "$NOVO" parar >/dev/null 2>&1 || true # retomada: solta as portas que são nossas
    else
      ( umask 077; printf 'COMPOSE_PROJECT_NAME=%s\nCASHFOOD_PRONTO=nao\n' "$NOME" > "$ENV" )
      # Sem o .env antigo, o banco que já existe não abre. Melhor parar do que criar outro por cima.
      if bash "$NOVO" _volume "${NOME}_dados"; then
        rm -f "$ENV"; parar "Já existe um banco do CashFood neste computador (volume ${NOME}_dados), mas não o arquivo de senhas dele. Copie o .env da instalação antiga para $ENV e rode de novo. Nada foi alterado."
      fi
      gravar DB_SENHA "$(segredo 24)"; gravar JWT_CHAVE "$(segredo 32)"; gravar ADMIN_SENHA "${SENHA:-$(segredo 6)}"
      gravar DEMO "${DEMO:-false}"; gravar SWAGGER false
    fi
    ADMIN=$(ler ADMIN_SENHA)
    local v p; for v in WEB:5190 API:5180 DB:5433 PUBLICO:5195; do
      p=${v#*:}
      if [ "${v%%:*}" = WEB ] && [ -n "$PORTA" ]; then porta_livre "$PORTA" || parar "A porta $PORTA já está em uso. Rode de novo com outra em --porta."; p=$PORTA
      else until porta_livre "$p"; do p=$((p + 100)); done; fi # de 100 em 100, um serviço nunca cai na porta do outro
      gravar "${v%%:*}_PORTA" "$p"
    done
    PORTA=""
  fi
  gravar CASHFOOD_MODO "$MODO"; gravar CASHFOOD_VERSAO "$VERSAO"
  [ -n "$(ler COMPOSE_PROJECT_NAME)" ] || gravar COMPOSE_PROJECT_NAME "$NOME"; NOME=$(ler COMPOSE_PROJECT_NAME)
  [ -n "$(ler WEB_PORTA)" ] || gravar WEB_PORTA 5190
  if [ -n "$PORTA" ] && [ "$PORTA" != "$(ler WEB_PORTA)" ]; then porta_livre "$PORTA" || parar "A porta $PORTA já está em uso."; gravar WEB_PORTA "$PORTA"; fi
  [ -z "$BACKUPS" ] || gravar CASHFOOD_BACKUPS "$BACKUPS"
  [ -z "$DOMINIO" ] || gravar DOMINIO_EQUIPE "$DOMINIO"
  [ -z "$ENTREGAS" ] || { gravar DOMINIO "$ENTREGAS"; gravar PUBLICO_URL "https://$ENTREGAS"; }
  [ -z "$DOMINIO$ENTREGAS" ] || gravar COMPOSE_PROFILES internet
  if [ -n "$(ler DOMINIO_EQUIPE)" ]; then gravar WEB_ENDERECO 127.0.0.1; gravar EQUIPE_ATRAS_DE_PROXY true # só o HTTPS chega às telas
  elif [ "$MODO" = servidor ] || [ -n "$REDE" ]; then gravar WEB_ENDERECO 0.0.0.0
  elif [ -z "$(ler WEB_ENDERECO)" ]; then if $ATUALIZANDO; then gravar WEB_ENDERECO 0.0.0.0; else gravar WEB_ENDERECO 127.0.0.1; fi; fi

  # ---------------------------------------------------------- montagem
  if $ATUALIZANDO && bash "$NOVO" _volume "${NOME}_dados"; then
    passo "Guardando uma cópia do banco"
    bash "$NOVO" _copiar | sed 's/^/    /' || parar "Não consegui copiar o banco. A atualização parou e nada mudou."
  fi
  if [ -d "$PASTA/app" ]; then rm -rf "$PASTA/app.antigo"; mv "$PASTA/app" "$PASTA/app.antigo"; fi
  mv "$PASTA/app.novo" "$PASTA/app"; export CASHFOOD_APP="$PASTA/app"
  local CMD="$PASTA/app/instalador/cashfood" LOG="$PASTA/instalacao.log"

  passo "Montando o sistema (na primeira vez baixa cerca de 1 GB e pode levar vários minutos)"
  if ! com_pontos "$LOG" bash "$CMD" _montar; then
    # Os containers em uso não foram tocados: basta devolver os arquivos.
    if [ -d "$PASTA/app.antigo" ]; then rm -rf "$PASTA/app"; mv "$PASTA/app.antigo" "$PASTA/app"; echo "    A versão anterior continua funcionando."; fi
    tail -15 "$LOG" >&2; parar "A montagem falhou. O registro completo está em $LOG"
  fi
  criar_comando "$CMD"
  passo "Ligando"
  com_pontos "$LOG" bash "$CMD" _subir || { tail -15 "$LOG" >&2; parar "O sistema não ligou. Seus dados estão guardados. O registro está em $LOG"; }
  rm -rf "$PASTA/app.antigo"
  if [ "$MODO" = desktop ]; then criar_atalho; else rm -f "${HOME:-/root}/.local/share/applications/$NOME.desktop" "$(ler CASHFOOD_ATALHO2)"; fi
  $ATUALIZANDO || bash "$CMD" backup >/dev/null || true
  gravar CASHFOOD_PRONTO sim
  resumo
}

# ------------------------------------------------------------ apoio
if [ -t 1 ]; then N=$(printf '\033[1m') V=$(printf '\033[32m') R=$(printf '\033[31m') F=$(printf '\033[0m'); else N="" V="" R="" F=""; fi
titulo() { printf '\n%s%s%s\n\n' "$N" "$*" "$F"; }
passo() { printf '%s•%s %s\n' "$V" "$F" "$*"; }
parar() { printf '\n%sErro:%s %s\n' "$R" "$F" "$*" >&2; [ -z "${PASTA:-}" ] || rm -rf "$PASTA/app.novo" "$PASTA/pacote.tar.gz"; exit 1; }
valido() { [[ $1 =~ $2 ]]; }
segredo() { od -An -tx1 -N "$1" /dev/urandom | tr -d ' \n'; }
porta_livre() { ! (exec 3<>"/dev/tcp/127.0.0.1/$1") 2>/dev/null; }
ler() { [ ! -f "$ENV" ] || sed -n "s/^$1=//p" "$ENV" | tail -1; }
gravar() { # troca a linha da chave, ou acrescenta
  ( umask 077; { grep -v "^$1=" "$ENV" || true; printf '%s=%s\n' "$1" "$2"; } > "$ENV.tmp" ); mv "$ENV.tmp" "$ENV"
}
com_pontos() { # roda em silêncio, guardando a saída, e mostra que está vivo
  local log=$1 pid r=0; shift
  "$@" > "$log" 2>&1 < /dev/null & pid=$!
  while kill -0 "$pid" 2>/dev/null; do sleep 2; [ ! -t 1 ] || printf '.'; done
  wait "$pid" || r=$?
  [ ! -t 1 ] || printf '\n'
  return $r
}
confirmar() {
  $SIM && return
  local r; { printf '%s [s/N] ' "$1" > /dev/tty && read -r r < /dev/tty; } 2>/dev/null || parar "Sem terminal para perguntar. Rode de novo com --sim para aceitar."
  case "$r" in [sS]*) ;; *) parar "Instalação cancelada." ;; esac
}
como_raiz() { if $RAIZ; then "$@"; else sudo "$@"; fi; }

garantir_docker() {
  if docker compose version >/dev/null 2>&1; then passo "Docker encontrado"; return; fi
  if [ "$(uname)" = Darwin ]; then
    command -v brew >/dev/null || parar "Instale o Docker Desktop (https://docs.docker.com/desktop/setup/install/mac-install/), abra-o uma vez e rode esta linha de novo."
    confirmar "O CashFood precisa do Docker Desktop. Instalar agora com o Homebrew?"
    brew install --cask docker-desktop; open -a Docker
    echo "    Aceite os termos na janela do Docker. A instalação continua quando ele estiver pronto."
    return
  fi
  confirmar "O CashFood precisa do Docker. Instalar agora com o instalador oficial (get.docker.com)? Vai pedir a senha de administrador."
  passo "Instalando o Docker"
  local t; t=$(mktemp); curl -fsSL https://get.docker.com -o "$t"; como_raiz sh "$t" || { rm -f "$t"; parar "O instalador do Docker falhou. Veja https://docs.docker.com/engine/install/"; }; rm -f "$t"
  como_raiz systemctl enable --now docker
  if ! $RAIZ; then
    como_raiz usermod -aG docker "$(id -un)"
    echo "    Seu usuário entrou no grupo docker, que tem poderes de administrador neste computador."
  fi
}

criar_comando() {
  local dir; if $RAIZ; then dir=/usr/local/bin; else dir="$HOME/.local/bin"; fi
  mkdir -p "$dir"; COMANDO="$dir/$NOME"
  printf '#!/usr/bin/env bash\nexport CASHFOOD_PASTA="%s"\nexec bash "$CASHFOOD_PASTA/app/instalador/cashfood" "$@"\n' "$PASTA" > "$COMANDO"
  chmod 755 "$COMANDO"; gravar CASHFOOD_COMANDO "$COMANDO"
}

criar_atalho() {
  local icone="$PASTA/app/CashFood.Web/wwwroot/icone.svg" mesa
  if [ "$(uname)" = Darwin ]; then
    local app="$HOME/Applications/CashFood.app"
    mkdir -p "$app/Contents/MacOS"
    printf '#!/bin/bash\nexport PATH="/usr/local/bin:/opt/homebrew/bin:$PATH"\nexec "%s" --com-tela iniciar\n' "$COMANDO" > "$app/Contents/MacOS/CashFood"; chmod 755 "$app/Contents/MacOS/CashFood"
    printf '<?xml version="1.0" encoding="UTF-8"?>\n<plist version="1.0"><dict><key>CFBundleName</key><string>CashFood</string><key>CFBundleIdentifier</key><string>br.cashfood.atalho</string><key>CFBundleExecutable</key><string>CashFood</string><key>CFBundlePackageType</key><string>APPL</string></dict></plist>\n' > "$app/Contents/Info.plist"
    gravar CASHFOOD_ATALHO "$app"; ATALHO="CashFood, na pasta Aplicativos do seu usuário"; return
  fi
  local menu="${XDG_DATA_HOME:-$HOME/.local/share}/applications/$NOME.desktop"
  mkdir -p "$(dirname "$menu")"
  printf '[Desktop Entry]\nType=Application\nName=CashFood\nComment=Gestão do restaurante\nExec="%s" --com-tela iniciar\nIcon=%s\nTerminal=false\nCategories=Office;Finance;\n' "$COMANDO" "$icone" > "$menu"
  chmod 755 "$menu"; gravar CASHFOOD_ATALHO "$menu"; ATALHO="CashFood, no menu de aplicativos"
  mesa=$(xdg-user-dir DESKTOP 2>/dev/null || true)
  if [ -n "$mesa" ] && [ -d "$mesa" ] && [ "$mesa" != "$HOME" ]; then
    cp "$menu" "$mesa/$NOME.desktop"; chmod 755 "$mesa/$NOME.desktop"
    gio set "$mesa/$NOME.desktop" metadata::trusted true 2>/dev/null || true
    gravar CASHFOOD_ATALHO2 "$mesa/$NOME.desktop"; ATALHO="CashFood, na área de trabalho e no menu de aplicativos"
  fi
}

resumo() {
  local cmd=$NOME porta url ip dominio; porta=$(ler WEB_PORTA); dominio=$(ler DOMINIO_EQUIPE)
  [ "$(command -v "$NOME" 2>/dev/null)" = "$COMANDO" ] || cmd=$COMANDO
  url="http://localhost:$porta"; [ -z "$dominio" ] || url="https://$dominio"
  ip=$(hostname -I 2>/dev/null | cut -d' ' -f1 || true); [ -n "$ip" ] || ip="IP-DESTE-COMPUTADOR"
  if $ATUALIZANDO; then titulo "CashFood atualizado e no ar."; else titulo "CashFood instalado e no ar."; fi
  if [ "$MODO" = desktop ]; then
    echo "  Para começar o dia   clique em $ATALHO"
    echo "                       ou rode: $cmd"
  else echo "  Liga sozinho com o servidor. Para ligar à mão: $cmd"; fi
  echo "  Endereço             $url"
  if [ "$(ler WEB_ENDERECO)" = 0.0.0.0 ]; then echo "  Outros aparelhos     http://$ip:$porta (na mesma rede)"; fi
  [ -z "$(ler DOMINIO)" ] || echo "  Entregas             https://$(ler DOMINIO)"
  [ -z "$ADMIN" ] || { echo "  Usuário              admin"; echo "  Senha                $N$ADMIN$F  (anote e troque em Ajustes > Usuários)"; }
  echo
  echo "  Desligar             $cmd parar   (ou só desligue o computador: os dados ficam guardados)"
  echo "  Atualizar            $cmd atualizar"
  echo "  Cópias do banco      $(p=$(ler CASHFOOD_BACKUPS); echo "${p:-$PASTA/backups}")"
  echo "  Outros comandos      $cmd ajuda"
  if [ -n "$(ler COMPOSE_PROFILES)" ]; then echo; echo "  O domínio precisa apontar para este servidor, com as portas 80 e 443 abertas."; fi
  if [ "$MODO" = servidor ]; then echo; echo "  Agende a cópia diária do banco com crontab -e:"; echo "  0 4 * * * $COMANDO backup"; fi
  echo
}

principal "$@"
