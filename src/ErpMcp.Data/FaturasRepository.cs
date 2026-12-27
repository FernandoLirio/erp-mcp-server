using Npgsql;

namespace ErpMcp.Data;

public record FaturaVencida(
    int FaturaId, int PedidoId, string Cliente, decimal Valor, DateOnly Vencimento, int DiasAtraso);

public class FaturasRepository(NpgsqlDataSource db)
{
    public async Task<List<FaturaVencida>> ListarVencidasAsync(
        int diasMinimos, int limite, CancellationToken ct)
    {
        await using var cmd = db.CreateCommand("""
            SELECT f.id, f.pedido_id, c.nome, f.valor, f.vencimento, current_date - f.vencimento
            FROM faturas f
            JOIN pedidos p ON p.id = f.pedido_id
            JOIN clientes c ON c.id = p.cliente_id
            WHERE f.pago_em IS NULL AND f.vencimento < current_date - $1
            ORDER BY f.vencimento, f.id
            LIMIT $2
            """);
        cmd.Parameters.Add(new() { Value = diasMinimos });
        cmd.Parameters.Add(new() { Value = limite });

        var faturas = new List<FaturaVencida>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            faturas.Add(new(r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetDecimal(3),
                r.GetFieldValue<DateOnly>(4), r.GetInt32(5)));
        return faturas;
    }
}
