"use strict";
/* Mapas das entregas. Usa $, $$, el e ler de site.js e o Leaflet, servido pelo próprio sistema. */
const BRASIL = [[-33.7, -73.9], [5.3, -34.8]];

function criarMapa(alvo) {
    const { url, credito, creditoUrl, corrigir } = alvo.dataset;
    const mapa = L.map(alvo, { zoomControl: false });
    L.control.zoom({ zoomInTitle: "Aproximar", zoomOutTitle: "Afastar" }).addTo(mapa);
    mapa.attributionControl.setPrefix('<a href="https://leafletjs.com">Leaflet</a>');
    const link = (href, texto) => Object.assign(document.createElement("a"), { href, textContent: texto, target: "_blank", rel: "noopener" }).outerHTML;
    L.tileLayer(url, { maxZoom: 19, attribution: link(creditoUrl, credito) + (corrigir ? ` · ${link(corrigir, "Corrigir o mapa")}` : "") }).addTo(mapa);
    mapa.fitBounds(BRASIL);
    // O contêiner muda de tamanho com o menu e com a tela.
    new ResizeObserver(() => mapa.invalidateSize()).observe(alvo);
    return mapa;
}

const icone = (classe, texto, tamanho, ancora) => L.divIcon({ className: `alfinete ${classe}`, html: el("span", { textContent: texto }), iconSize: [tamanho, tamanho], iconAnchor: ancora ?? [tamanho / 2, tamanho / 2] });
const iconeLoja = () => icone("loja", "Loja", 44);
const iconePonto = () => icone("ponto", "", 34, [17, 41]);

function desenharLoja(camada, dados) {
    if (!dados.loja) return;
    const { lat, lon, nome } = dados.loja;
    for (const km of dados.raios ?? []) L.circle([lat, lon], { radius: km * 1000, className: "faixa", interactive: false, fill: false }).addTo(camada);
    L.marker([lat, lon], { icon: iconeLoja(), title: nome, alt: nome, zIndexOffset: -100 }).addTo(camada);
}

/* Mapa que acompanha: redesenha quando os dados da página mudam, sem mexer no enquadramento */
function mapaAoVivo(alvo) {
    const mapa = criarMapa(alvo), fixos = L.layerGroup().addTo(mapa), marcas = new Map();
    let enquadrado = false;
    const marcar = (chave, item, icon, zIndexOffset) => {
        let m = marcas.get(chave);
        if (!m) {
            m = L.marker([item.lat, item.lon], { icon, zIndexOffset }).addTo(mapa).bindTooltip("", { direction: "top", offset: [0, -14] });
            if (item.url) m.on("click", () => location.assign(item.url));
            marcas.set(chave, m);
        }
        m.setLatLng([item.lat, item.lon]);
        if (m.classeAtual !== icon.options.className + icon.options.iconAnchor) { m.setIcon(icon); m.classeAtual = icon.options.className + icon.options.iconAnchor; }
        m.setTooltipContent(el("span", { textContent: item.texto }));
        m.getElement()?.setAttribute("aria-label", item.texto);
        return chave;
    };
    const desenhar = () => {
        const origem = $("[data-mapa-dados]");
        if (!origem) return;
        const dados = JSON.parse(origem.dataset.mapaDados), vivos = new Set();
        fixos.clearLayers();
        desenharLoja(fixos, dados);
        let naLoja = 0;
        for (const d of dados.destinos) vivos.add(marcar(`d${d.id}`, d, icone(`destino ${d.status}${d.atrasado ? " atrasado" : ""}`, "", 20), 0));
        for (const e of dados.entregadores) {
            // Quem está na loja fica enfileirado abaixo dela, e não um em cima do outro.
            const ancora = e.naLoja ? [18 - (naLoja % 4 - 1.5) * 38, -14 - Math.floor(naLoja++ / 4) * 38] : null;
            vivos.add(marcar(`e${e.id}`, e, icone(`entregador${e.semSinal ? " sem_sinal" : ""}`, e.iniciais, 36, ancora), 1000));
        }
        for (const [chave, m] of marcas) if (!vivos.has(chave)) { m.remove(); marcas.delete(chave); }
        if (enquadrado) return;
        const pontos = [dados.loja, ...dados.destinos, ...dados.entregadores].filter(Boolean).map(p => [p.lat, p.lon]);
        if (!pontos.length) return;
        mapa.fitBounds(L.latLngBounds(pontos).pad(.15), { maxZoom: 15, animate: false });
        enquadrado = true;
    };
    desenhar();
    document.addEventListener("atualizado", desenhar);
    document.addEventListener("click", e => {
        const m = marcas.get(`e${e.target.closest("[data-focar]")?.dataset.focar}`);
        if (!m) return;
        mapa.setView(m.getLatLng(), Math.max(mapa.getZoom(), 16));
        m.openTooltip();
        if (matchMedia("(max-width: 75rem)").matches) alvo.scrollIntoView({ block: "center" });
    });
}

/* Mapa em que se marca um ponto, gravado em dois campos ocultos do formulário */
function mapaDePonto(alvo, form, aoMudar) {
    const mapa = criarMapa(alvo), lat = $("[data-lat]", form), lon = $("[data-lon]", form), fixos = L.layerGroup().addTo(mapa);
    const origem = $("[data-mapa-dados]", form), dados = origem ? JSON.parse(origem.dataset.mapaDados) : {};
    desenharLoja(fixos, dados);
    let marca = null;
    const marcar = (a, o, enquadrar) => {
        if (marca) marca.setLatLng([a, o]);
        else {
            marca = L.marker([a, o], { icon: iconePonto(), draggable: true, autoPan: true, alt: "Posição marcada", zIndexOffset: 500 }).addTo(mapa);
            marca.on("dragend", () => { const p = marca.getLatLng(); marcar(p.lat, p.lng, false); });
        }
        // Seis casas: dez centímetros, e um formato que o servidor não confunde com milhar.
        [lat.value, lon.value] = [a.toFixed(6), o.toFixed(6)];
        if (enquadrar) mapa.setView([a, o], 17);
        aoMudar(a, o);
    };
    mapa.on("click", e => marcar(e.latlng.lat, e.latlng.lng, false));
    if (lat.value) marcar(ler(lat.value), ler(lon.value), true);
    else if (dados.loja) mapa.setView([dados.loja.lat, dados.loja.lon], 14);
    return { mapa, marcar, vazio: () => !lat.value };
}

const buscar = async consulta => {
    try { const r = await fetch(`?${new URLSearchParams(consulta)}`); return r.ok && !r.redirected ? await r.json() : null; }
    catch { return null; }
};

/* Entrega nova: telefone traz o cliente, CEP traz a rua, ponto no mapa traz a taxa */
const entrega = $("[data-entrega]");
if (entrega) {
    const campo = nome => $(`[name="Dados.${nome}"]`, entrega), aviso = $("[data-cotacao]", entrega), conhecido = $("[data-conhecido]", entrega);
    let pedido = 0;
    const cotar = async (latitude, longitude) => {
        const vez = ++pedido, c = await buscar({ handler: "Cotacao", latitude: latitude.toFixed(6), longitude: longitude.toFixed(6) });
        // Arrastar rápido gera várias consultas; vale a última.
        if (vez !== pedido) return;
        aviso.classList.toggle("alerta", !!c?.foraDaArea);
        aviso.textContent = !c || c.distanciaKm == null ? "Posição marcada. Sem a loja no mapa não há distância: informe a taxa."
            : c.foraDaArea ? `A ${numero(c.distanciaKm)} km da loja, fora da área. Informe a taxa para aceitar mesmo assim.`
            : `A ${numero(c.distanciaKm)} km da loja: taxa de ${moeda(c.taxa)}, prazo de ${c.minutos} minutos.`;
    };
    const ponto = mapaDePonto($("[data-mapa]", entrega), entrega, cotar);
    const preencher = dados => { for (const [nome, valor] of Object.entries(dados)) if (valor) campo(nome).value = valor; };
    campo("Telefone").addEventListener("change", async e => {
        const telefone = e.target.value.replace(/\D/g, "");
        conhecido.hidden = true;
        if (telefone.length < 10) return;
        const d = await buscar({ handler: "Destinatario", telefone });
        if (!d) return;
        conhecido.textContent = `${d.nome} já é cliente${d.pedidos ? `, com ${d.pedidos} ${d.pedidos === 1 ? "entrega" : "entregas"}` : ""}. ${d.endereco ? "Confirme se o endereço é o mesmo." : ""}`;
        conhecido.hidden = false;
        if (campo("Destinatario").value && campo("Endereco").value) return;
        preencher({ Destinatario: d.nome, Cep: d.cep, Endereco: d.endereco, Numero: d.numero, Complemento: d.complemento, Bairro: d.bairro, Referencia: d.referencia, Cidade: d.cidade, Uf: d.uf });
        if (d.latitude != null) ponto.marcar(d.latitude, d.longitude, true);
    });
    campo("Cep").addEventListener("change", async e => {
        const cep = e.target.value.replace(/\D/g, "");
        if (cep.length !== 8) return;
        const c = await buscar({ handler: "Cep", cep });
        if (!c) { conhecido.textContent = "CEP não encontrado. Digite a rua e marque o ponto no mapa."; conhecido.hidden = false; return; }
        preencher({ Endereco: c.endereco, Bairro: c.bairro, Cidade: c.cidade, Uf: c.uf });
        if (c.latitude != null) ponto.marcar(c.latitude, c.longitude, true);
        campo("Numero").focus();
    });
}

/* Área: marca a loja e mostra as faixas enquanto são digitadas */
const area = $("[data-area]");
if (area) {
    const aviso = $("[data-cotacao]", area);
    let raios = null, posicao = null;
    const desenhar = () => {
        raios?.clearLayers();
        if (posicao && raios) $$("[data-km]", area).map(i => ler(i.value)).filter(km => km > 0).forEach(km => L.circle(posicao, { radius: km * 1000, className: "faixa", interactive: false, fill: false }).addTo(raios));
    };
    const ponto = mapaDePonto($("[data-mapa]", area), area, (a, o) => { posicao = [a, o]; desenhar(); });
    raios = L.layerGroup().addTo(ponto.mapa);
    desenhar();
    area.addEventListener("input", desenhar);
    // Primeira vez: aproxima pelo CEP do estabelecimento.
    if (ponto.vazio() && area.dataset.area)
        fetch(`/Entregas/Nova?${new URLSearchParams({ handler: "Cep", cep: area.dataset.area })}`).then(r => r.json()).then(c => { if (c?.latitude != null && ponto.vazio()) ponto.mapa.setView([c.latitude, c.longitude], 16); }).catch(() => { });
    $("[data-aqui]", area).addEventListener("click", () => {
        if (!navigator.geolocation || !isSecureContext) return void (aviso.textContent = "O navegador só informa a posição em endereço com HTTPS. Marque no mapa.");
        aviso.textContent = "Procurando a posição…";
        navigator.geolocation.getCurrentPosition(p => { ponto.marcar(p.coords.latitude, p.coords.longitude, true); aviso.textContent = `Posição com precisão de ${Math.round(p.coords.accuracy)} metros. Confira no mapa.`; },
            () => aviso.textContent = "Não foi possível obter a posição. Marque no mapa.", { enableHighAccuracy: true, timeout: 20000 });
    });
}

$$("[data-mapa=entregas], [data-mapa=rastreio]").forEach(mapaAoVivo);
