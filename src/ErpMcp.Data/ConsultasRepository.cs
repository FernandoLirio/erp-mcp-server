using Npgsql;

namespace ErpMcp.Data;

public record ItemPedido(string Sku, string Produto, int Quantidade, decimal PrecoUnitario, decimal Subtotal);
public record Pedido(int PedidoId, string Cliente, DateOnly Data, string Status, decimal Total,
    DateOnly? FaturaVencimento, DateOnly? FaturaPagaEm, List<ItemPedido> Itens);
public record EstoqueProduto(string Sku, string Produto, decimal Preco, int Quantidade, int Minimo, bool AbaixoDoMinimo);
public record ProdutoVendido(string Sku, string Produto, long Quantidade, decimal Total);
public record ResumoVendas(DateOnly Inicio, DateOnly Fim, long Pedidos, decimal Total, decimal TicketMedio,
    List<ProdutoVendido> MaisVendidos);

public class ConsultasRepository(NpgsqlDataSource db)
{
    public async Task<Pedido?> ObterPedidoAsync(int pedidoId, CancellationToken ct)
    {
        var itens = await ListarAsync("""
            SELECT pr.sku, pr.nome, i.quantidade, i.preco_unitario, i.quantidade * i.preco_unitario
            FROM itens_pedido i JOIN produtos pr ON pr.id = i.produto_id
            WHERE i.pedido_id = $1 ORDER BY pr.sku
            """,
            r => new ItemPedido(r.GetString(0), r.GetString(1), r.GetInt32(2), r.GetDecimal(3), r.GetDecimal(4)),
            ct, pedidoId);

        var pedidos = await ListarAsync("""
            SELECT p.id, c.nome, p.data_pedido, p.status, f.vencimento, f.pago_em
            FROM pedidos p
            JOIN clientes c ON c.id = p.cliente_id
            LEFT JOIN faturas f ON f.pedido_id = p.id
            WHERE p.id = $1
            """,
            r => new Pedido(r.GetInt32(0), r.GetString(1), r.GetFieldValue<DateOnly>(2), r.GetString(3),
                itens.Sum(i => i.Subtotal), r.GetFieldValue<DateOnly?>(4), r.GetFieldValue<DateOnly?>(5), itens),
            ct, pedidoId);
        return pedidos.SingleOrDefault();
    }

    public Task<List<EstoqueProduto>> BuscarEstoqueAsync(string busca, CancellationToken ct) =>
        ListarAsync("""
            SELECT p.sku, p.nome, p.preco, e.quantidade, e.minimo, e.quantidade < e.minimo
            FROM produtos p JOIN estoque e ON e.produto_id = p.id
            WHERE lower(p.sku) = lower($1) OR strpos(lower(p.nome), lower($1)) > 0
            ORDER BY p.sku LIMIT 20
            """,
            r => new EstoqueProduto(r.GetString(0), r.GetString(1), r.GetDecimal(2), r.GetInt32(3), r.GetInt32(4), r.GetBoolean(5)),
            ct, busca);

    public async Task<ResumoVendas> ResumirVendasAsync(DateOnly inicio, DateOnly fim, CancellationToken ct)
    {
        var maisVendidos = await ListarAsync("""
            SELECT pr.sku, pr.nome, sum(i.quantidade), sum(i.quantidade * i.preco_unitario)
            FROM pedidos p
            JOIN itens_pedido i ON i.pedido_id = p.id
            JOIN produtos pr ON pr.id = i.produto_id
            WHERE p.status <> 'cancelado' AND p.data_pedido BETWEEN $1 AND $2
            GROUP BY pr.id ORDER BY 4 DESC, pr.sku LIMIT 5
            """,
            r => new ProdutoVendido(r.GetString(0), r.GetString(1), r.GetInt64(2), r.GetDecimal(3)),
            ct, inicio, fim);

        var resumo = await ListarAsync("""
            SELECT count(DISTINCT p.id), coalesce(sum(i.quantidade * i.preco_unitario), 0)
            FROM pedidos p JOIN itens_pedido i ON i.pedido_id = p.id
            WHERE p.status <> 'cancelado' AND p.data_pedido BETWEEN $1 AND $2
            """,
            r => (Pedidos: r.GetInt64(0), Total: r.GetDecimal(1)), ct, inicio, fim);

        var (pedidos, total) = resumo[0];
        return new(inicio, fim, pedidos, total, pedidos == 0 ? 0 : Math.Round(total / pedidos, 2), maisVendidos);
    }

    private async Task<List<T>> ListarAsync<T>(
        string sql, Func<NpgsqlDataReader, T> mapear, CancellationToken ct, params object[] valores)
    {
        await using var cmd = db.CreateCommand(sql);
        foreach (var valor in valores) cmd.Parameters.Add(new() { Value = valor });

        var linhas = new List<T>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct)) linhas.Add(mapear(r));
        return linhas;
    }
}
