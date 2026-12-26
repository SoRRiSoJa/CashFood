"use strict";
/* Celular do entregador: lê o GPS durante o turno e envia. Sem rede, guarda só a última leitura. */
const tela = $("#entregador"), avisoGps = $("[data-gps]"), token = $("input[name=__RequestVerificationToken]").value;
const INTERVALO = 10_000, FILA_MAXIMA = 1;
let vigia = null, tranca = null, ultima = 0, enviando = false;
const fila = [];
const emTurno = () => $("[data-turno]", tela)?.dataset.turno === "aberto";

function avisar(texto, falha) {
    avisoGps.textContent = texto;
    avisoGps.hidden = !texto;
    avisoGps.classList.toggle("falha", !!falha);
}
async function manterTelaAcesa() {
    if (tranca || !vigia || document.hidden || !navigator.wakeLock) return;
    try { tranca = await navigator.wakeLock.request("screen"); tranca.addEventListener("release", () => tranca = null); } catch { /* bateria fraca ou não permitido */ }
}
function receber(p) {
    // Não usa o relógio do celular: guarda há quanto tempo a leitura foi feita.
    const agora = performance.now(), lidaEm = agora - Math.max(0, Date.now() - p.timestamp);
    if (lidaEm - ultima < INTERVALO * .9 && ultima) return;
    ultima = lidaEm;
    fila.push({ lidaEm, latitude: p.coords.latitude, longitude: p.coords.longitude, precisao: p.coords.accuracy, velocidade: p.coords.speed });
    if (fila.length > FILA_MAXIMA) fila.shift();
    enviar();
}
async function enviar() {
    if (enviando || !fila.length) return;
    enviando = true;
    const lote = fila.slice(), agora = performance.now();
    try {
        const r = await fetch("?handler=Posicoes", {
            method: "POST", redirect: "manual", headers: { "Content-Type": "application/json", RequestVerificationToken: token },
            body: JSON.stringify(lote.map(({ lidaEm, ...l }) => ({ ...l, idade: Math.max(0, (agora - lidaEm) / 1000) })))
        });
        // Sessão vencida redireciona para o login.
        if (r.type === "opaqueredirect") return location.reload();
        if (r.ok) {
            fila.splice(0, lote.length);
            const { ativo } = await r.json();
            if (!ativo) { parar(); return; }
            avisar(`Posição enviada às ${new Date().toLocaleTimeString("pt-BR", { hour: "2-digit", minute: "2-digit" })}.`);
        } else if (r.status === 400) fila.splice(0, lote.length);
    } catch { avisar("Sem internet. A posição será enviada quando a conexão voltar.", true); }
    finally { enviando = false; }
}
function comecar() {
    if (vigia !== null) return;
    if (!isSecureContext || !navigator.geolocation) return avisar("O navegador só libera a localização em endereço com HTTPS. Peça à loja o endereço correto.", true);
    avisar("Procurando o sinal do GPS…");
    vigia = navigator.geolocation.watchPosition(receber, e => avisar(e.code === 1 ? "A localização está bloqueada. Libere nas permissões do navegador e recarregue a página." : "Sem sinal do GPS. Tentando de novo…", true),
        { enableHighAccuracy: true, maximumAge: 5000, timeout: 30_000 });
    manterTelaAcesa();
}
function parar() {
    if (vigia !== null) navigator.geolocation.clearWatch(vigia);
    vigia = null;
    fila.length = 0;
    tranca?.release();
    avisar("");
}
const conferir = () => emTurno() ? comecar() : parar();
conferir();
tela.addEventListener("atualizado", conferir);
addEventListener("online", enviar);
document.addEventListener("visibilitychange", () => { if (!document.hidden) { manterTelaAcesa(); enviar(); } });
setInterval(enviar, INTERVALO);
document.addEventListener("submit", e => {
    if (navigator.onLine) return;
    e.preventDefault();
    e.stopImmediatePropagation();
    avisar("Sem internet. Tente de novo quando a conexão voltar.", true);
}, true);
