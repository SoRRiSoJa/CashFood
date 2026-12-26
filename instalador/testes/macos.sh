#!/bin/bash
# Instalação no macOS de verdade (bash 3.2), com o Docker simulado. Roda no GitHub.
set -euo pipefail
cd "$(dirname "$0")/../.."
T=$(mktemp -d); mkdir -p "$T/bin" "$T/site" "$T/CashFood-x" "$T/casa/pasta"
export DOCKER_FALSO_LOG="$T/docker.log" HOME="$T/casa" CASHFOOD_PACOTE="file://$T/pacote.tar.gz"
printf '#!/bin/bash\nexec python3 "%s" "$@"\n' "$PWD/instalador/testes/docker_falso.py" > "$T/bin/docker"
printf '#!/bin/bash\necho "$@" >> "%s/open.log"\n' "$T" > "$T/bin/open"
chmod +x "$T/bin/"*; export PATH="$T/bin:$PATH"
echo ok > "$T/site/Entrar"; python3 -m http.server 5390 --bind 127.0.0.1 --directory "$T/site" >/dev/null 2>&1 & trap 'kill %1' EXIT
cp -R instalar.sh instalador docker-compose.yml "$T/CashFood-x"; tar -czf "$T/pacote.tar.gz" -C "$T" CashFood-x
conferir() { local n=$1; shift; "$@" && echo "ok  $n" || { echo "FALHOU  $n" >&2; exit 1; }; }
printf 'COMPOSE_PROJECT_NAME=cashfood\nWEB_PORTA=5390\nADMIN_SENHA=x\n' > "$HOME/pasta/.env"
DOCKER_FALSO_VOLUME=1 /bin/bash -s -- --pasta "$HOME/pasta" < instalar.sh
conferir "cópia antes de atualizar" ls "$HOME/pasta/backups/"cashfood-antes-de-atualizar-*.dump
conferir "atalho válido" plutil -lint "$HOME/Applications/CashFood.app/Contents/Info.plist"
"$HOME/Applications/CashFood.app/Contents/MacOS/CashFood"
conferir "o ícone abre o navegador" grep -q "http://localhost:5390" "$T/open.log"
conferir "cópia do dia" test -f "$HOME/pasta/backups/cashfood-$(date +%Y-%m-%d).dump"
"$HOME/.local/bin/cashfood" situacao
"$HOME/.local/bin/cashfood" desinstalar
conferir "desinstala" test ! -e "$HOME/Applications/CashFood.app" -a -f "$HOME/pasta/.env"
echo "Tudo certo (macOS)."
