using System.ComponentModel;
using ErpMcp.Data;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace ErpMcp.Server.Tools;

[McpServerToolType]
public class ConsultasTools(ConsultasRepository consultas)
{
    [McpServerTool(Name = "consultar_pedido", ReadOnly = true, OpenWorld = false)]
    [Description("Mostra um pedido pelo número: cliente, data, status, itens, total e situação da fatura.")]
    public async Task<Pedido> ConsultarPedido(
        [Description("Número do pedido.")] int pedidoId, CancellationToken ct = default) =>
        await consultas.ObterPedidoAsync(pedidoId, ct)
            ?? throw new McpException($"Pedido {pedidoId} não encontrado.");

    [McpServerTool(Name = "estoque_produto", ReadOnly = true, OpenWorld = false)]
    [Description("Consulta preço e estoque de produtos e avisa quais estão abaixo do mínimo. Retorna até 20 produtos.")]
    public async Task<List<EstoqueProduto>> EstoqueDoProduto(
        [Description("SKU exato (ex.: SKU-001) ou parte do nome do produto.")] string busca,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(busca) || busca.Length > 100)
            throw new McpException("busca deve ter de 1 a 100 caracteres.");
        return await consultas.BuscarEstoqueAsync(busca.Trim(), ct);
    }

    [McpServerTool(Name = "resumo_vendas_periodo", ReadOnly = true, OpenWorld = false)]
    [Description("Resume as vendas de um período pela data do pedido, sem os cancelados: quantidade de pedidos, total, ticket médio e os 5 produtos com maior valor vendido.")]
    public async Task<ResumoVendas> ResumoVendasPeriodo(
        [Description("Primeiro dia, no formato AAAA-MM-DD.")] DateOnly inicio,
        [Description("Último dia, incluído no resumo, no formato AAAA-MM-DD.")] DateOnly fim,
        CancellationToken ct = default)
    {
        if (fim < inicio) throw new McpException("fim não pode ser anterior a inicio.");
        if (fim.DayNumber - inicio.DayNumber > 366) throw new McpException("O período máximo é de 366 dias.");
        return await consultas.ResumirVendasAsync(inicio, fim, ct);
    }
}
