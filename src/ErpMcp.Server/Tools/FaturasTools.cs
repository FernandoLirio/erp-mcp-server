using System.ComponentModel;
using ErpMcp.Data;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace ErpMcp.Server.Tools;

[McpServerToolType]
public class FaturasTools(FaturasRepository faturas)
{
    [McpServerTool(Name = "faturas_vencidas", ReadOnly = true, OpenWorld = false)]
    [Description("Lista faturas vencidas e não pagas, da mais antiga para a mais recente, com cliente, valor e dias de atraso.")]
    public async Task<List<FaturaVencida>> FaturasVencidas(
        [Description("Traz só faturas com mais de N dias de atraso. Use 0 para todas as vencidas.")] int diasMinimos = 0,
        [Description("Máximo de faturas retornadas, de 1 a 200.")] int limite = 50,
        CancellationToken ct = default)
    {
        if (diasMinimos is < 0 or > 3650) throw new McpException("diasMinimos deve estar entre 0 e 3650.");
        if (limite is < 1 or > 200) throw new McpException("limite deve estar entre 1 e 200.");
        return await faturas.ListarVencidasAsync(diasMinimos, limite, ct);
    }
}
