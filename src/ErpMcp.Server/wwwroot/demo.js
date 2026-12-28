const real = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" });
const numero = new Intl.NumberFormat("pt-BR");
const dia = iso => iso.split("-").reverse().join("/");
const isoLocal = d => new Date(d - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
const plural = (n, um, varios) => `${numero.format(n)} ${n === 1 ? um : varios}`;

// Tudo entra por textContent: nada que venha do banco ou do visitante vira HTML.
function el(tag, props = {}, ...filhos) {
  const no = Object.assign(document.createElement(tag), props);
  no.append(...filhos);
  return no;
}

function tabela(colunas, linhas) {
  const classe = c => [c.num && "num", c.extra && "extra"].filter(Boolean).join(" "); // extra: some no celular
  return el("div", { className: "rolagem", tabIndex: 0 }, el("table", {},
    el("thead", {}, el("tr", {}, ...colunas.map(c => el("th", { className: classe(c), scope: "col" }, c.titulo)))),
    el("tbody", {}, ...linhas.map(l => el("tr", {}, ...colunas.map(c => el("td", { className: classe(c) }, c.valor(l))))))));
}

// Números principais no topo da resposta: [rótulo, valor].
const numeros = (...pares) => el("dl", { className: "numeros" },
  ...pares.map(([rotulo, valor]) => el("div", {}, el("dt", {}, rotulo), el("dd", {}, valor))));

function comBarra(texto, parte) {
  const barra = el("span", { className: "barra" });
  barra.style.width = `${Math.max(2, parte * 100)}%`;
  return el("div", {}, texto, barra);
}

const selo = (texto, ruim) => el("span", { className: ruim ? "selo ruim" : "selo" }, texto);

const resumo = texto => el("p", { className: "resumo" }, texto);

function artigo({ citacao, link, ehLei, texto }) {
  // As linhas "[Referências: ...]" só servem para a busca do chatbot.
  const corpo = texto.split("\n").filter(l => !l.startsWith("[Referências:")).join("\n").trim();
  const inicio = corpo.length > 320 ? `${corpo.slice(0, corpo.lastIndexOf(" ", 280))}…` : corpo;
  const seguro = /^https:\/\//.test(link ?? "");
  return el("article", { className: "artigo" },
    el("h3", {}, seguro ? el("a", { href: link, target: "_blank", rel: "noopener" }, citacao) : citacao),
    ...(ehLei ? [] : [el("p", { className: "aviso" }, "Explicação do Ministério da Fazenda, anterior à lei final.")]),
    inicio === corpo
      ? el("p", { className: "texto" }, corpo)
      : el("details", {}, el("summary", {}, el("span", { className: "texto" }, inicio)), el("p", { className: "texto" }, corpo)));
}

const botaoPedido = id => el("button", { type: "button", onclick: () => abrirPedido(id) }, `Pedido ${id}`);

const respostas = {
  faturas_vencidas(faturas, { diasMinimos }) {
    if (!faturas.length) return [resumo(`Nenhuma fatura com mais de ${diasMinimos} dias de atraso.`)];
    const total = faturas.reduce((s, f) => s + f.valor, 0);
    const clientes = new Set(faturas.map(f => f.cliente)).size;
    const maior = Math.max(...faturas.map(f => f.diasAtraso));
    return [
      ...(faturas.length === 50 ? [resumo("Mostrando as 50 faturas mais antigas.")] : []),
      numeros(["em atraso", real.format(total)], [clientes === 1 ? "cliente" : "clientes", numero.format(clientes)],
        [faturas.length === 1 ? "fatura" : "faturas", numero.format(faturas.length)], ["maior atraso", plural(maior, "dia", "dias")]),
      tabela([
        { titulo: "Cliente", valor: f => f.cliente },
        { titulo: "Pedido", valor: f => botaoPedido(f.pedidoId) },
        { titulo: "Venceu em", extra: true, valor: f => dia(f.vencimento) },
        { titulo: "Atraso", num: true, valor: f => comBarra(plural(f.diasAtraso, "dia", "dias"), f.diasAtraso / maior) },
        { titulo: "Valor", num: true, valor: f => real.format(f.valor) },
      ], faturas),
    ];
  },

  consultar_pedido(p) {
    const vencida = !p.faturaPagaEm && p.faturaVencimento && p.faturaVencimento < isoLocal(new Date());
    const fatura = p.faturaPagaEm ? selo(`Paga em ${dia(p.faturaPagaEm)}`)
      : p.faturaVencimento ? selo(`${vencida ? "Venceu" : "Vence"} em ${dia(p.faturaVencimento)}`, vencida)
      : "Sem fatura";
    return [
      numeros([`pedido de ${dia(p.data)}`, real.format(p.total)], ["cliente", p.cliente], ["situação", p.status], ["fatura", fatura]),
      tabela([
        { titulo: "SKU", extra: true, valor: i => i.sku },
        { titulo: "Produto", valor: i => i.produto },
        { titulo: "Quantidade", num: true, valor: i => numero.format(i.quantidade) },
        { titulo: "Preço", num: true, valor: i => real.format(i.precoUnitario) },
        { titulo: "Subtotal", num: true, valor: i => real.format(i.subtotal) },
      ], p.itens),
    ];
  },

  estoque_produto(produtos, { busca }) {
    if (!produtos.length)
      return [resumo(`Nenhum produto com “${busca}”. O texto foi procurado como nome ou SKU, sem virar comando no banco.`)];
    const baixos = produtos.filter(p => p.abaixoDoMinimo).length;
    return [
      numeros([produtos.length === 1 ? "produto encontrado" : "produtos encontrados", numero.format(produtos.length)],
        ["abaixo do mínimo", numero.format(baixos)]),
      tabela([
        { titulo: "SKU", extra: true, valor: p => p.sku },
        { titulo: "Produto", valor: p => p.produto },
        { titulo: "Preço", num: true, valor: p => real.format(p.preco) },
        { titulo: "Mínimo", num: true, extra: true, valor: p => numero.format(p.minimo) },
        {
          titulo: "Em estoque", num: true,
          valor: p => selo(p.abaixoDoMinimo ? `${numero.format(p.quantidade)}, repor` : numero.format(p.quantidade), p.abaixoDoMinimo),
        },
      ], produtos),
    ];
  },

  resumo_vendas_periodo(r) {
    if (!r.pedidos) return [resumo("Nenhuma venda nesse período.")];
    const maior = Math.max(...r.maisVendidos.map(p => p.total));
    return [
      numeros(["vendidos no período", real.format(r.total)], [r.pedidos === 1 ? "pedido" : "pedidos", numero.format(r.pedidos)],
        ["média por pedido", real.format(r.ticketMedio)]),
      tabela([
        { titulo: "SKU", extra: true, valor: p => p.sku },
        { titulo: "Mais vendidos", valor: p => p.produto },
        { titulo: "Quantidade", num: true, valor: p => numero.format(p.quantidade) },
        { titulo: "Total", num: true, valor: p => comBarra(real.format(p.total), p.total / maior) },
      ], r.maisVendidos),
    ];
  },

  buscar_artigo(trechos) {
    if (!trechos.length) return [resumo("Nenhum artigo encontrado. Tente escrever a pergunta completa.")];
    const leiPrimeiro = [...trechos].sort((a, b) => b.ehLei - a.ehLei);
    return [
      resumo("Trechos mais próximos da pergunta, sem resposta escrita por IA. Não substituem um contador."),
      ...leiPrimeiro.map(artigo),
    ];
  },
};

function registrar(a) {
  const argumentos = Object.entries(a.argumentos).map(([k, v]) => `${k}: ${v}`).join(", ");
  document.querySelector("#registros").prepend(el("li", { className: a.resultado === "ok" ? "" : "falhou" },
    el("strong", {}, a.ferramenta),
    el("span", {}, argumentos),
    el("span", {}, `${new Date(a.quando).toLocaleTimeString("pt-BR")}, ${a.resultado} em ${a.ms} ms`)));
}

const consulta = ferramenta => document.querySelector(`[data-ferramenta=${ferramenta}]`);
const vezes = new WeakMap();

async function consultar(secao) {
  const { ferramenta } = secao.dataset;
  const argumentos = Object.fromEntries(new FormData(secao.querySelector("form")));

  // Só a consulta mais recente aparece: uma resposta atrasada não apaga a nova.
  const vez = (vezes.get(secao) ?? 0) + 1;
  vezes.set(secao, vez);
  const atual = () => vezes.get(secao) === vez;
  const mostrar = (...nos) => { if (atual()) secao.querySelector(".resposta").replaceChildren(...nos); };
  const falhar = texto => mostrar(el("p", { className: "erro" }, texto));

  secao.setAttribute("aria-busy", "true");
  if (ferramenta === "buscar_artigo")
    mostrar(el("p", { className: "vazio" }, "Procurando na lei. A primeira busca pode levar até um minuto."));
  try {
    const http = await fetch(`api/demo/${ferramenta}?${new URLSearchParams(argumentos)}`);
    if (http.status === 429) return falhar("Você chegou ao limite de consultas. Espere um minuto e tente de novo.");
    const corpo = await http.json().catch(() => ({}));
    if (corpo.auditoria) registrar(corpo.auditoria);
    if (http.ok) mostrar(...respostas[ferramenta](corpo.dados, argumentos));
    else falhar(corpo.erro ?? "O servidor não conseguiu fazer a consulta. Tente de novo em instantes.");
  } catch {
    falhar("Sem conexão com o servidor. Confira se ele está ligado.");
  } finally {
    if (atual()) secao.removeAttribute("aria-busy");
  }
}

// Mostra uma pergunta por vez. Na primeira visita já traz a resposta, menos na
// reforma: a cota diária do chatbot é uma só para todos os visitantes.
function abrir(ferramenta) {
  for (const secao of document.querySelectorAll(".consulta")) secao.hidden = secao.dataset.ferramenta !== ferramenta;
  for (const botao of document.querySelectorAll("[data-abrir]")) {
    const ativo = botao.dataset.abrir === ferramenta;
    botao.toggleAttribute("aria-current", ativo);
    if (ativo) {
      botao.setAttribute("aria-current", "true");
      botao.scrollIntoView({ block: "nearest", inline: "nearest" });
    }
  }
  const secao = consulta(ferramenta);
  if (ferramenta !== "buscar_artigo" && !vezes.has(secao)) consultar(secao);
}

function abrirPedido(id) {
  const secao = consulta("consultar_pedido");
  secao.querySelector("input").value = id;
  consultar(secao);
  abrir("consultar_pedido");
  scrollTo({ top: 0 });
  secao.querySelector("input").focus({ preventScroll: true });
}

for (const botao of document.querySelectorAll("[data-abrir]"))
  botao.addEventListener("click", () => abrir(botao.dataset.abrir));

for (const secao of document.querySelectorAll(".consulta"))
  secao.addEventListener("submit", e => { e.preventDefault(); consultar(secao); });

for (const botao of document.querySelectorAll("[data-busca]"))
  botao.addEventListener("click", () => {
    const secao = botao.closest(".consulta");
    secao.querySelector("input").value = botao.dataset.busca;
    consultar(secao);
  });

const hoje = new Date();
const vendas = consulta("resumo_vendas_periodo").querySelector("form").elements;
vendas.fim.value = isoLocal(hoje);
vendas.inicio.value = isoLocal(new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate() - 30));

fetch("api/demo/loja").then(r => r.json()).then(({ nome, reforma }) => {
  document.querySelector("[data-abrir=buscar_artigo]").hidden = !reforma;
  document.querySelector("#loja").textContent = nome;
  document.title = `Pergunte ao ERP da ${nome}`;
}).catch(() => {});

abrir("faturas_vencidas");
