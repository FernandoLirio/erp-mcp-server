const real = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" });
const numero = new Intl.NumberFormat("pt-BR");
const dia = iso => iso.split("-").reverse().join("/");
const plural = (n, um, varios) => `${numero.format(n)} ${n === 1 ? um : varios}`;

// Tudo entra por textContent: nada que venha do banco ou do visitante vira HTML.
function el(tag, props = {}, ...filhos) {
  const no = Object.assign(document.createElement(tag), props);
  no.append(...filhos);
  return no;
}

function tabela(colunas, linhas) {
  const classe = c => (c.num ? "num" : "");
  return el("div", { className: "rolagem", tabIndex: 0 }, el("table", {},
    el("thead", {}, el("tr", {}, ...colunas.map(c => el("th", { className: classe(c), scope: "col" }, c.titulo)))),
    el("tbody", {}, ...linhas.map(l => el("tr", {}, ...colunas.map(c => el("td", { className: classe(c) }, c.valor(l))))))));
}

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
    const corte = faturas.length === 50 ? " A lista mostra as 50 mais antigas." : "";
    return [
      resumo(`${plural(clientes, "cliente deve", "clientes devem")} ${real.format(total)} em ${plural(faturas.length, "fatura", "faturas")}.${corte}`),
      tabela([
        { titulo: "Cliente", valor: f => f.cliente },
        { titulo: "Pedido", valor: f => botaoPedido(f.pedidoId) },
        { titulo: "Venceu em", valor: f => dia(f.vencimento) },
        { titulo: "Atraso", num: true, valor: f => plural(f.diasAtraso, "dia", "dias") },
        { titulo: "Valor", num: true, valor: f => real.format(f.valor) },
      ], faturas),
    ];
  },

  consultar_pedido(p) {
    const fatura = p.faturaPagaEm ? `Fatura paga em ${dia(p.faturaPagaEm)}.`
      : p.faturaVencimento ? `Fatura em aberto, com vencimento em ${dia(p.faturaVencimento)}.`
      : "Sem fatura.";
    return [
      resumo(`${p.cliente} comprou ${real.format(p.total)} em ${dia(p.data)}. Pedido ${p.status}. ${fatura}`),
      tabela([
        { titulo: "SKU", valor: i => i.sku },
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
      resumo(`${plural(produtos.length, "produto encontrado", "produtos encontrados")}, ${baixos ? `${baixos} abaixo do estoque mínimo` : "nenhum abaixo do estoque mínimo"}.`),
      tabela([
        { titulo: "SKU", valor: p => p.sku },
        { titulo: "Produto", valor: p => p.produto },
        { titulo: "Preço", num: true, valor: p => real.format(p.preco) },
        { titulo: "Mínimo", num: true, valor: p => numero.format(p.minimo) },
        {
          titulo: "Em estoque", num: true,
          valor: p => p.abaixoDoMinimo
            ? el("span", { className: "baixo" }, `${numero.format(p.quantidade)} (baixo)`)
            : numero.format(p.quantidade),
        },
      ], produtos),
    ];
  },

  resumo_vendas_periodo(r) {
    if (!r.pedidos) return [resumo("Nenhuma venda nesse período.")];
    return [
      resumo(`${real.format(r.total)} em ${plural(r.pedidos, "pedido", "pedidos")}, média de ${real.format(r.ticketMedio)} por pedido. Os mais vendidos em valor:`),
      tabela([
        { titulo: "SKU", valor: p => p.sku },
        { titulo: "Produto", valor: p => p.produto },
        { titulo: "Quantidade", num: true, valor: p => numero.format(p.quantidade) },
        { titulo: "Total", num: true, valor: p => real.format(p.total) },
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

function imprimir(a) {
  const argumentos = Object.entries(a.argumentos).map(([k, v]) => `${k}: ${v}`).join(", ");
  document.querySelector("#registros").prepend(el("li", { className: "novo" },
    el("strong", {}, a.ferramenta),
    el("span", {}, argumentos),
    el("span", { className: "pe" },
      el("span", {}, new Date(a.quando).toLocaleTimeString("pt-BR")),
      el("span", { className: a.resultado === "ok" ? "" : "falhou" }, `${a.resultado}, ${a.ms} ms`))));
}

// Só a consulta mais recente aparece: uma resposta atrasada não apaga a nova.
let ultimaConsulta = 0;

async function consultar(form) {
  const vez = ++ultimaConsulta;
  const { ferramenta } = form.dataset;
  const argumentos = Object.fromEntries(new FormData(form));
  const mostrar = (...nos) => {
    if (vez !== ultimaConsulta) return;
    document.querySelectorAll(".resposta").forEach(r => r.replaceChildren());
    form.querySelector(".resposta").replaceChildren(...nos);
  };
  const falhar = texto => mostrar(el("p", { className: "erro" }, texto));

  form.setAttribute("aria-busy", "true");
  if (ferramenta === "buscar_artigo") mostrar(resumo("Procurando na lei. A primeira busca pode levar até um minuto."));
  try {
    const http = await fetch(`api/demo/${ferramenta}?${new URLSearchParams(argumentos)}`);
    if (http.status === 429) return falhar("Você chegou ao limite de consultas. Espere um minuto e tente de novo.");
    const corpo = await http.json().catch(() => ({}));
    if (corpo.auditoria) imprimir(corpo.auditoria);
    if (http.ok) mostrar(...respostas[ferramenta](corpo.dados, argumentos));
    else falhar(corpo.erro ?? "O servidor não conseguiu consultar o banco. Tente de novo em instantes.");
  } catch {
    falhar("Sem conexão com o servidor. Confira se ele está ligado.");
  } finally {
    form.removeAttribute("aria-busy");
  }
}

const formulario = ferramenta => document.querySelector(`[data-ferramenta=${ferramenta}]`);

async function abrirPedido(id) {
  const form = formulario("consultar_pedido");
  form.elements.pedidoId.value = id;
  await consultar(form);
  form.scrollIntoView({ block: "nearest" });
  form.elements.pedidoId.focus({ preventScroll: true });
}

for (const form of document.querySelectorAll(".pergunta"))
  form.addEventListener("submit", e => { e.preventDefault(); consultar(form); });

for (const botao of document.querySelectorAll("[data-busca]"))
  botao.addEventListener("click", () => {
    const form = botao.closest("form");
    form.querySelector("input[type=text]").value = botao.dataset.busca;
    consultar(form);
  });

const isoLocal = d => new Date(d - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
const hoje = new Date();
const vendas = formulario("resumo_vendas_periodo").elements;
vendas.fim.value = isoLocal(hoje);
vendas.inicio.value = isoLocal(new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate() - 30));

fetch("api/demo/loja").then(r => r.json()).then(({ nome, reforma }) => {
  document.querySelector("#reforma").hidden = !reforma;
  document.querySelector("#loja").textContent = nome;
  document.title = `Pergunte ao ERP da ${nome}`;
}).catch(() => {});

consultar(formulario("faturas_vencidas"));
