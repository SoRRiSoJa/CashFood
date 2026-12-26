"use strict";
const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => [...r.querySelectorAll(s)];
const moeda = v => v.toLocaleString("pt-BR", { style: "currency", currency: "BRL" });
const numero = v => v.toLocaleString("pt-BR", { maximumFractionDigits: 4 });
const campoNumero = v => v.toLocaleString("pt-BR", { maximumFractionDigits: 4, useGrouping: false });

/** Mesma regra do servidor: vírgula é decimal; ponto só é milhar quando separa grupos de três dígitos. */
function ler(texto) {
    let t = (texto ?? "").replace(/R\$|\s/g, "");
    if (t.includes(",") || /^-?\d{1,3}(\.\d{3})+$/.test(t)) t = t.replaceAll(".", "").replace(",", ".");
    const v = Number(t);
    return t !== "" && Number.isFinite(v) ? v : 0;
}
function el(tag, props = {}, ...filhos) {
    const e = Object.assign(document.createElement(tag), props);
    e.append(...filhos);
    return e;
}
function abrir(d) { if (d && !d.open) d.showModal(); }

/* Geral */
const botaoMenu = $("[data-menu]");
function alternarMenu(aberto) {
    $("#menu").classList.toggle("aberto", aberto);
    botaoMenu.setAttribute("aria-expanded", aberto);
    if (aberto) $("#menu li a").focus(); else botaoMenu.focus();
}
botaoMenu?.addEventListener("click", () => alternarMenu(true));
$("[data-fechar-menu]")?.addEventListener("click", () => alternarMenu(false));
$("#menu")?.addEventListener("keydown", e => { if (e.key === "Escape" && e.currentTarget.classList.contains("aberto")) alternarMenu(false); });
$(".abas [aria-current]")?.scrollIntoView({ block: "nearest", inline: "center" });
document.addEventListener("click", e => {
    const alvo = e.target.closest("[data-dialogo], [data-fechar], [data-imprimir], [data-confirmar]");
    if (!alvo) return;
    if (alvo.dataset.confirmar && !confirm(alvo.dataset.confirmar)) e.preventDefault();
    if (alvo.dataset.dialogo) abrir(document.getElementById(alvo.dataset.dialogo));
    if ("fechar" in alvo.dataset) alvo.closest("dialog").close();
    if ("imprimir" in alvo.dataset) print();
});
$$("dialog[data-aberto]").forEach(abrir);
// Evita o envio duplo; o valor do botão já foi coletado quando este código roda.
document.addEventListener("submit", e => {
    if (e.defaultPrevented || e.target.method !== "post") return;
    setTimeout(() => $$("button", e.target).forEach(b => b.disabled = true));
});
addEventListener("pageshow", e => { if (e.persisted) location.reload(); });

/* Dica dos gráficos. Escuta o documento: o painel troca os gráficos ao se atualizar */
const dica = document.body.appendChild(el("div", { id: "dica", hidden: true }));
function mostrarDica(g, x, y) {
    dica.textContent = g.dataset.dica;
    dica.hidden = false;
    dica.style.left = Math.min(Math.max(x - dica.offsetWidth / 2, 8), innerWidth - dica.offsetWidth - 8) + "px";
    dica.style.top = Math.max(y - dica.offsetHeight - 12, 8) + "px";
}
document.addEventListener("pointermove", e => {
    const g = e.target.closest?.("[data-dica]");
    if (g) mostrarDica(g, e.clientX, e.clientY); else if (!document.activeElement?.closest("[data-dica]")) dica.hidden = true;
});
document.addEventListener("focusin", e => {
    const g = e.target.closest("[data-dica]");
    if (!g) return void (dica.hidden = true);
    const r = g.getBoundingClientRect();
    mostrarDica(g, r.left + r.width / 2, r.top + 24);
});
document.addEventListener("focusout", () => dica.hidden = true);

/* Troca um trecho da página pela versão nova do servidor, sem atrapalhar quem está usando.
   Elemento com id recupera o foco depois da troca; sem id, a troca espera. */
function atualizarSozinho(alvo) {
    setInterval(async () => {
        const foco = alvo.contains(document.activeElement) ? document.activeElement : null;
        if (document.hidden || $("dialog[open]") || (foco && !foco.id) || $("details[open], input:checked", alvo)) return;
        try {
            const r = await fetch(location.href);
            if (!r.ok || r.redirected) return;
            const novo = new DOMParser().parseFromString(await r.text(), "text/html").getElementById(alvo.id);
            if (!novo) return;
            alvo.replaceChildren(...novo.childNodes);
            if (foco) document.getElementById(foco.id)?.focus({ preventScroll: true });
            alvo.dispatchEvent(new Event("atualizado", { bubbles: true }));
        } catch { /* sem rede: tenta na próxima */ }
    }, alvo.dataset.atualizar * 1000);
}
$$("[data-atualizar]").forEach(atualizarSozinho);

/* Linhas que se repetem (ingredientes, parcelas, telefones) */
$$("[data-editor]").forEach(editor => {
    const linhas = $("[data-linhas]", editor), modelo = $("template[data-modelo]", editor);
    let proximo = $$("[data-linha]", linhas).length;
    $("[data-adicionar]", editor).addEventListener("click", () => {
        const caixa = document.createElement("tbody");
        caixa.innerHTML = modelo.innerHTML.replaceAll("__i__", `n${proximo++}`);
        const nova = caixa.firstElementChild;
        linhas.append(nova);
        $("select, input:not([type=hidden])", nova)?.focus();
        editor.dispatchEvent(new Event("input", { bubbles: true }));
    });
    linhas.addEventListener("click", e => {
        if (!e.target.closest("[data-remover]")) return;
        e.target.closest("[data-linha]").remove();
        editor.dispatchEvent(new Event("input", { bubbles: true }));
    });
});

/* Estado e cidade */
$$("[data-uf]").forEach(uf => uf.addEventListener("change", async () => {
    const cidade = document.getElementById(uf.dataset.uf);
    cidade.replaceChildren(new Option("Escolha", ""));
    if (!uf.value) return;
    const lista = await (await fetch(`/Apoio?handler=Cidades&uf=${uf.value}`)).json();
    cidade.append(...lista.map(c => new Option(c.nome, c.id)));
}));

/* Salão */
const mapa = $("#mapa");
if (mapa) {
    mapa.addEventListener("click", e => {
        const mesa = e.target.closest("[data-abrir-mesa]");
        if (!mesa) return;
        const d = $("#abrir-mesa");
        $("h2", d).textContent = `Abrir mesa ${mesa.dataset.numero}`;
        $("[name=mesaId]", d).value = mesa.dataset.abrirMesa;
        abrir(d);
        $("[name=pessoas]", d).select();
    });
}

/* Cardápio da mesa: monta a comanda aqui e lança de uma vez */
const cardapio = $("[data-cardapio]");
if (cardapio) {
    const comanda = [], form = $("[data-lancar]"), lista = $("ul", form);
    const desenhar = () => {
        form.hidden = comanda.length === 0;
        $("[data-total]", form).textContent = moeda(comanda.reduce((s, i) => s + i.preco * i.quantidade, 0));
        lista.replaceChildren(...comanda.map(i => {
            const muda = (d, rotulo, sinal) => {
                const b = el("button", { type: "button", textContent: sinal, ariaLabel: `${rotulo} ${i.nome}` });
                b.addEventListener("click", () => { i.quantidade += d; if (i.quantidade < 1) comanda.splice(comanda.indexOf(i), 1); desenhar(); });
                return b;
            };
            const obs = el("input", { value: i.observacao, placeholder: "Observação", maxLength: 180, ariaLabel: `Observação de ${i.nome}` });
            obs.addEventListener("input", () => i.observacao = obs.value);
            const nome = el("div", { className: "descricao" }, el("strong", { textContent: i.nome }));
            if (i.detalhe) nome.append(el("span", { textContent: i.detalhe }));
            return el("li", {}, nome, obs, el("div", { className: "passo" }, muda(-1, "Diminuir", "−"), el("output", { textContent: i.quantidade }), muda(1, "Aumentar", "+")));
        }));
    };
    const adicionar = (p, escolhas = null, detalhe = "", adicional = 0) => {
        const igual = comanda.find(i => i.id === p.produtoId && i.detalhe === detalhe && !i.observacao);
        if (igual) igual.quantidade++;
        else comanda.push({ id: p.produtoId, nome: p.nome, preco: Number(p.preco) + adicional, quantidade: 1, observacao: "", escolhas, detalhe });
        desenhar();
    };
    const escolherCombo = async p => {
        const combo = await (await fetch(`/Apoio?handler=Combo&id=${p.produtoId}`)).json();
        const d = $("#dlg-combo"), etapas = Map.groupBy(combo.itens, i => i.etapa);
        $("h2", d).textContent = p.nome;
        $("[data-etapas]", d).replaceChildren(...[...etapas].map(([n, itens]) => el("fieldset", { className: "opcoes" }, el("legend", { textContent: itens[0].etapaDescricao }),
            ...itens.map((i, k) => {
                const r = el("input", { type: "radio", name: `etapa${n}`, value: i.produtoId, required: true, defaultChecked: k === 0 });
                Object.assign(r.dataset, { nome: i.produto, adicional: i.valorAdicional });
                return el("label", {}, r, ` ${i.produto}${i.valorAdicional > 0 ? ` (+ ${moeda(i.valorAdicional)})` : ""}`);
            }))));
        d.returnValue = "";
        d.addEventListener("close", () => {
            if (d.returnValue !== "ok") return;
            const marcados = $$("input:checked", d);
            adicionar(p, marcados.map(r => Number(r.value)), marcados.map(r => r.dataset.nome).join(", "), marcados.reduce((s, r) => s + Number(r.dataset.adicional), 0));
        }, { once: true });
        abrir(d);
    };
    cardapio.addEventListener("click", e => {
        const b = e.target.closest("[data-produto-id]");
        if (b) b.dataset.combo ? escolherCombo(b.dataset) : adicionar(b.dataset);
        if (e.target.closest("[data-limpar]")) { comanda.length = 0; desenhar(); }
    });
    form.addEventListener("submit", () => {
        $("[name=comanda]", form).value = JSON.stringify(comanda.map(i => ({ produtoId: Number(i.id), quantidade: i.quantidade, observacao: i.observacao.trim() || null, escolhas: i.escolhas })));
        comanda.length = 0;
    });
    addEventListener("beforeunload", e => { if (comanda.length) e.preventDefault(); });

    const semAcento = t => t.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();
    const busca = $("#busca-produto");
    busca.addEventListener("input", () => {
        const t = semAcento(busca.value.trim());
        $$(".grupo", cardapio).forEach(g => {
            const visiveis = $$("[data-produto-id]", g).filter(b => !(b.hidden = !(semAcento(b.dataset.nome).includes(t) || b.dataset.codigo.toLowerCase().startsWith(t))));
            g.hidden = !visiveis.length;
        });
        $("[data-sem-resultado]").hidden = $$(".grupo:not([hidden])", cardapio).length > 0;
    });
    busca.addEventListener("keydown", e => {
        if (e.key !== "Enter") return;
        e.preventDefault();
        $$(".grupo:not([hidden]) [data-produto-id]:not([hidden]):not(:disabled)", cardapio)[0]?.click();
        busca.select();
    });

    document.addEventListener("click", e => {
        const b = e.target.closest("[data-transferir]");
        if (!b) return;
        const d = $("#dlg-transferir");
        $("[data-produto]", d).textContent = b.dataset.produto;
        $("[name=itemId]", d).value = b.dataset.transferir;
        $("[name=quantidade]", d).value = b.dataset.quantidade;
        abrir(d);
    });
}

/* Recebimento */
const pagamento = $("[data-pagamento]");
if (pagamento) {
    const saldo = Number(pagamento.closest("dialog").dataset.saldo);
    const atualizar = () => {
        const modo = $("[name=modo]:checked", pagamento).value, meio = $("[name=meioId]:checked", pagamento);
        $$("[data-modo]", pagamento).forEach(d => d.hidden = d.dataset.modo !== modo);
        $("#pg-valor").required = modo === "valor";
        const itens = $$("[data-max]", pagamento);
        itens.forEach(i => i.setCustomValidity(modo === "itens" && ler(i.value) > Number(i.dataset.max) ? `No máximo ${numero(Number(i.dataset.max))}.` : ""));
        const cobrar = modo === "total" ? saldo : modo === "valor" ? ler($("#pg-valor").value) : itens.reduce((s, i) => s + ler(i.value) * Number(i.dataset.preco), 0);
        $("[data-cobrar]", pagamento).textContent = moeda(cobrar);
        const dinheiro = !!meio?.dataset.dinheiro, entregue = ler($("#pg-entregue").value);
        $("[data-dinheiro-campo]").hidden = !dinheiro;
        $("[data-troco]").textContent = !dinheiro || !entregue ? "" : entregue >= cobrar ? `, troco de ${moeda(entregue - cobrar)}` : `, faltam ${moeda(cobrar - entregue)}`;
        const max = Number(meio?.dataset.parcelas ?? 1), parcelas = $("#pg-parcelas");
        $("[data-parcelas-campo]").hidden = max < 2;
        if (parcelas.length !== max) parcelas.replaceChildren(...Array.from({ length: max }, (_, n) => new Option(n ? `${n + 1} vezes` : "À vista", n + 1)));
        if (!dinheiro && $("#pg-entregue").value) $("#pg-entregue").value = "";
    };
    pagamento.addEventListener("input", atualizar);
    atualizar();
}

/* Ficha técnica: custo na hora */
const ficha = $("[data-ficha]");
if (ficha) {
    // Fator para a unidade base de cada grandeza.
    const un = { KG: ["massa", 1e6], G: ["massa", 1e3], MG: ["massa", 1], L: ["volume", 1e3], ML: ["volume", 1], CM: ["comprimento", 1], UN: ["contagem", 1] };
    const custo = v => v > 0 && v < .1 ? "R$ " + v.toLocaleString("pt-BR", { minimumFractionDigits: 4, maximumFractionDigits: 4 }) : moeda(v);
    const calcular = () => {
        let total = 0;
        const erros = [];
        $$("[data-linha]", ficha).forEach(l => {
            const o = $("[data-ingrediente]", l).selectedOptions[0], saida = $("[data-custo-linha]", l);
            if (!o?.value) { saida.textContent = "–"; return; }
            const de = un[$("[data-un]", l).value], para = un[o.dataset.unidade];
            if (de[0] !== para[0]) { saida.textContent = "–"; erros.push(o.text); return; }
            const v = ler($("[data-qtd]", l).value) * (ler($("[data-fator]", l).value) || 1) * de[1] / para[1] * Number(o.dataset.custo);
            total += v;
            saida.textContent = custo(v);
        });
        const rende = ler($("#Rendimento").value), unitario = rende > 0 ? total / rende : 0, preco = Number(ficha.dataset.preco), alvo = Number(ficha.dataset.cmv);
        const por = (s, t) => { const e = $(s, ficha); if (e) e.textContent = t; };
        por("[data-total]", moeda(total));
        por("[data-unitario]", unitario ? custo(unitario) : "–");
        por("[data-margem]", preco ? moeda(preco - unitario) : "–");
        por("[data-cmv-atual]", preco ? (unitario / preco * 100).toLocaleString("pt-BR", { minimumFractionDigits: 1, maximumFractionDigits: 1 }) + "%" : "–");
        por("[data-sugerido]", unitario && alvo ? moeda(unitario / (alvo / 100)) : "–");
        const aviso = $("[data-aviso]", ficha);
        aviso.hidden = !erros.length;
        aviso.textContent = `Unidade incompatível com o estoque: ${erros.join(", ")}.`;
    };
    ficha.addEventListener("input", e => {
        // Trocou o ingrediente: sugere uma unidade da mesma grandeza do estoque.
        if (e.target.matches?.("[data-ingrediente]")) {
            const u = $("[data-un]", e.target.closest("[data-linha]")), estoque = e.target.selectedOptions[0].dataset.unidade;
            if (estoque && un[u.value][0] !== un[estoque][0]) u.value = { KG: "G", L: "ML" }[estoque] ?? estoque;
        }
        calcular();
    });
    calcular();
}

/* Produção */
const producao = $("[data-producao]");
if (producao) {
    const receita = $("select", producao), previsto = $("#Dados_RendimentoPrevisto"), real = $("#Dados_RendimentoReal");
    const preencher = () => {
        const o = receita.selectedOptions[0];
        if (o?.value) previsto.value = real.value = o.dataset.rendimento;
    };
    receita.addEventListener("change", preencher);
    if (ler(previsto.value) === 0) { previsto.value = real.value = ""; preencher(); }
}

/* Estoque e títulos */
document.addEventListener("click", e => {
    const a = e.target.closest("[data-ajustar]"), q = e.target.closest("[data-quitar]");
    if (a) {
        const d = $("#dlg-ajuste");
        $("[data-texto]", d).textContent = `${a.dataset.produto}. O sistema mostra ${a.dataset.saldo} ${a.dataset.un}.`;
        $("[name=produtoId]", d).value = a.dataset.ajustar;
        $("[name=novoSaldo]", d).value = "";
        abrir(d);
    }
    if (q) {
        const d = $("#dlg-quitar"), valor = $("[name='dados.ValorPago']", d);
        $("[data-texto]", d).textContent = q.dataset.titulo;
        $("[name='dados.Id']", d).value = q.dataset.quitar;
        $$("[data-soma]", d).forEach(i => i.value = "0");
        const base = ler(q.dataset.valor);
        valor.value = q.dataset.valor;
        $$("[data-soma]", d).forEach(i => i.oninput = () => valor.value = campoNumero(Math.round($$("[data-soma]", d).reduce((s, x) => s + ler(x.value) * Number(x.dataset.soma), base) * 100) / 100));
        abrir(d);
    }
});

/* Conferência da NF-e */
$$("[data-item-nota]").forEach(item => {
    const vinculo = $("[data-vinculo]", item), novo = $("[data-novo]", item);
    const atualizar = () => {
        const existente = !!vinculo.value;
        novo.hidden = existente;
        $$("input, select", novo).forEach(c => c.disabled = existente);
        const un = existente ? vinculo.selectedOptions[0].dataset.un : $("[data-nova-un]", item).selectedOptions[0].text;
        $("[data-un-estoque]", item).textContent = un;
        $("[data-entra]", item).textContent = `Entram ${numero(ler($("[data-embalagem]", item).value) * ler($("[data-recebida]", item).value))} ${un} no estoque.`
            // CX, FD, PCT: embalagem quase nunca contém uma unidade só.
            + (item.dataset.embalado && ler($("[data-embalagem]", item).value) === 1 ? ` Confira: 1 ${item.dataset.unCompra} contém só 1 ${un}?` : "");
    };
    item.addEventListener("input", atualizar);
    atualizar();
});

/* Conciliação: soma do que foi escolhido contra o valor do banco */
const conciliar = $("[data-conciliar]");
if (conciliar) {
    const alvo = Number(conciliar.dataset.conciliar);
    const atualizar = () => {
        const marcados = $$("[name=titulos]:checked", conciliar), soma = marcados.reduce((s, i) => s + Number(i.dataset.valor), 0);
        const falta = Math.round((alvo - soma) * 100) / 100, aberto = marcados.some(i => i.dataset.aberto);
        $("[data-soma-escolhidos]", conciliar).textContent = moeda(soma);
        $("[data-diferenca]", conciliar).textContent = !marcados.length || falta === 0 ? "" : falta > 0 ? `, ${moeda(falta)} a menos que o banco` : `, ${moeda(-falta)} a mais que o banco`;
        const ajuste = $("[data-ajuste]", conciliar);
        ajuste.hidden = !marcados.length || falta === 0 || !aberto;
        if (ajuste.hidden) $("input[type=checkbox]", ajuste).checked = false;
        $("button.principal", conciliar).disabled = !marcados.length;
    };
    conciliar.addEventListener("change", atualizar);
    atualizar();
}

/* Saída de entregas: conta os pedidos marcados nas colunas */
const saida = $("[data-saida]");
if (saida) {
    const atualizar = () => {
        const marcados = $$("#pedidos [name=pedidos]:checked").length;
        $("[data-contagem]", saida).textContent = marcados ? `${marcados} ${marcados === 1 ? "pedido marcado" : "pedidos marcados"}` : "Marque os pedidos que vão sair";
        $("button", saida).disabled = !marcados;
    };
    document.addEventListener("change", atualizar);
    $("#pedidos").addEventListener("atualizado", atualizar);
    atualizar();
}

/* Acerto com o entregador: o que ele entrega em dinheiro e o que recebe */
const acerto = $("[data-acerto]");
if (acerto) {
    const atualizar = () => {
        const total = { dinheiro: 0, outros: 0, repasse: 0 };
        $$("[data-linha]", acerto).filter(l => $("[name=pedidos]", l).checked).forEach(l => {
            const meio = $("select", l)?.selectedOptions[0];
            if (meio) total[meio.dataset.dinheiro ? "dinheiro" : "outros"] += Number(l.dataset.saldo);
            total.repasse += Number(l.dataset.repasse);
        });
        for (const [nome, valor] of Object.entries(total)) $(`[data-total=${nome}]`, acerto).textContent = moeda(valor);
        const agora = $("[name=pagarDoCaixa]:checked", acerto).value === "true", ganho = total.repasse + ler($("[name=adicional]", acerto).value), fica = total.dinheiro - ganho;
        $("[data-depois]", acerto).hidden = agora;
        $("[data-acerto-final]", acerto).textContent = !agora ? `Ele entrega ${moeda(total.dinheiro)} e recebe ${moeda(ganho)} depois.`
            : fica >= 0 ? `Descontando o que ele ganhou, entram ${moeda(fica)} no caixa.` : `Saem ${moeda(-fica)} do caixa para ele.`;
        $("button.principal", acerto).disabled = !$("[name=pedidos]:checked", acerto);
    };
    acerto.addEventListener("input", atualizar);
    atualizar();
}
