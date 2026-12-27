using System.ComponentModel;
using ErpMcp.Server.Reforma;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace ErpMcp.Server.Tools;

[McpServerToolType]
public class ReformaTools(ReformaClient reforma)
{
    [McpServerTool(Name = "buscar_artigo", ReadOnly = true, OpenWorld = true)]
    [Description("Busca trechos da reforma tributária (LC 214/2025 e EC 132/2023) sobre IBS, CBS e Imposto Seletivo. "
        + "Devolve o texto, a citação e o link de cada trecho; cite o artigo ao responder. "
        + "Trechos com ehLei=false são explicações da Fazenda anteriores à lei final: a lei tem prioridade.")]
    public async Task<List<TrechoLei>> BuscarArtigo(
        [Description("Pergunta completa, com acentos e o nome do tributo, ou o número do artigo. Termos soltos trazem artigos errados. "
            + "Não inclua dados de clientes. Ex.: \"Como funciona o crédito de IBS e CBS na compra de insumos?\" ou \"art. 47\".")] string pergunta,
        [Description("Quantos trechos trazer, de 1 a 10.")] int quantidade = 5,
        CancellationToken ct = default)
    {
        pergunta = pergunta?.Trim() ?? "";
        if (pergunta.Length is < 3 or > 500) throw new McpException("pergunta deve ter de 3 a 500 caracteres.");
        if (quantidade is < 1 or > 10) throw new McpException("quantidade deve estar entre 1 e 10.");
        return await reforma.BuscarAsync(pergunta, quantidade, ct);
    }
}
