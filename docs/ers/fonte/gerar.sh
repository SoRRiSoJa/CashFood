#!/usr/bin/env bash
# Gera saida/ers.pdf. Veja o README desta pasta.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
NODE=${NODE:-node}; CHROME=${CHROME:-flatpak run com.google.Chrome}
for x in "$NODE" python3 dot pdftotext curl; do command -v "$x" >/dev/null || { echo "Falta instalar: $x" >&2; exit 1; }; done
if curl -sf -o /dev/null http://127.0.0.1:9333/json/version; then echo "A porta 9333 já está em uso por outro navegador." >&2; exit 1; fi

rm -rf saida; mkdir -p saida/site
cp -r telas saida/site/; cp -r ../../../CashFood.Web/wwwroot/fontes ../../../CashFood.Web/wwwroot/icone.svg saida/site/

# O Chrome em Flatpak só enxerga algumas pastas, por isso o documento é servido por http local.
python3 -m http.server 8765 --bind 127.0.0.1 --directory saida/site >/dev/null 2>&1 & servidor=$!
fim() {
  "$NODE" -e "fetch('http://127.0.0.1:9333/json/version').then(r=>r.json()).then(v=>{const w=new WebSocket(v.webSocketDebuggerUrl);w.onopen=()=>{w.send('{\"id\":1,\"method\":\"Browser.close\"}');setTimeout(()=>process.exit(),500)}}).catch(()=>{})" || true
  kill "$servidor" 2>/dev/null || true
}
trap fim EXIT
$CHROME --headless=new --remote-debugging-port=9333 --user-data-dir="/tmp/cashfood-ers-$$" --no-first-run about:blank >/dev/null 2>&1 &
for _ in $(seq 40); do curl -sf -o /dev/null http://127.0.0.1:9333/json/version && break; sleep .5; done

# Três passadas: a primeira descobre as páginas do sumário, as outras confirmam.
for _ in 1 2 3; do
  python3 gera.py
  "$NODE" pdf.mjs http://127.0.0.1:8765/ers.html saida/ers.pdf
  pdftotext -layout saida/ers.pdf saida/p.txt
  python3 paginas.py
done
echo "Pronto: $PWD/saida/ers.pdf"
