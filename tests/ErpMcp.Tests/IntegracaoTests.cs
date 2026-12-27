using System.Net;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Npgsql;

namespace ErpMcp.Tests;

// Cliente MCP do SDK -> HTTP -> servidor -> Postgres.
[Collection("servidor")]
public class IntegracaoTests(ServidorFixture servidor)
{
    [Fact]
    public async Task Publica_as_quatro_ferramentas_como_somente_leitura()
    {
        await using var cliente = await servidor.ConectarAsync();
        var ferramentas = await cliente.ListToolsAsync();

        Assert.Equal(["consultar_pedido", "estoque_produto", "faturas_vencidas", "resumo_vendas_periodo"],
            ferramentas.Select(f => f.Name).Order());
        Assert.All(ferramentas, f => Assert.True(f.ProtocolTool.Annotations?.ReadOnlyHint));
    }

    [Fact]
    public async Task Sem_token_responde_401()
    {
        var resposta = await servidor.CreateClient().PostAsync("/mcp", null);
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Faturas_vencidas_ignora_pagas_e_respeita_o_corte_de_dias()
    {
        var todas = await JsonAsync("faturas_vencidas", new());
        Assert.Equal([1, 2], todas.EnumerateArray().Select(f => f.GetProperty("pedidoId").GetInt32()));

        // A fatura do pedido 2 tem exatamente 30 dias de atraso, então não entra em "mais de 30".
        var mais30 = await JsonAsync("faturas_vencidas", new() { ["diasMinimos"] = 30 });
        var fatura = Assert.Single(mais30.EnumerateArray());
        Assert.Equal("Padaria Sol", fatura.GetProperty("cliente").GetString());
        Assert.Equal(45, fatura.GetProperty("diasAtraso").GetInt32());
    }

    [Fact]
    public async Task Consultar_pedido_traz_itens_e_total()
    {
        var pedido = await JsonAsync("consultar_pedido", new() { ["pedidoId"] = 1 });
        Assert.Equal(50m, pedido.GetProperty("total").GetDecimal());
        Assert.Equal(2, pedido.GetProperty("itens").GetArrayLength());
    }

    [Fact]
    public async Task Pedido_inexistente_volta_como_erro_da_ferramenta()
    {
        var resposta = await ChamarAsync("consultar_pedido", new() { ["pedidoId"] = 999 });
        Assert.True(resposta.IsError);
        Assert.Contains("999", Texto(resposta));
    }

    [Theory]
    [InlineData("cafe-1", 1)]
    [InlineData("verde", 1)]
    [InlineData("' OR 1=1 --", 0)]
    [InlineData("%", 0)]
    public async Task Estoque_busca_por_sku_ou_nome_sem_aceitar_injecao(string busca, int esperado)
    {
        var produtos = await JsonAsync("estoque_produto", new() { ["busca"] = busca });
        Assert.Equal(esperado, produtos.GetArrayLength());
    }

    [Fact]
    public async Task Estoque_avisa_quando_esta_abaixo_do_minimo()
    {
        var cafe = (await JsonAsync("estoque_produto", new() { ["busca"] = "CAFE-1" }))[0];
        var cha = (await JsonAsync("estoque_produto", new() { ["busca"] = "CHA-1" }))[0];
        Assert.True(cafe.GetProperty("abaixoDoMinimo").GetBoolean());
        Assert.False(cha.GetProperty("abaixoDoMinimo").GetBoolean());
    }

    [Fact]
    public async Task Resumo_inclui_o_ultimo_dia_e_exclui_cancelados()
    {
        var resumo = await JsonAsync("resumo_vendas_periodo",
            new() { ["inicio"] = "2026-01-01", ["fim"] = "2026-01-31" });

        Assert.Equal(2, resumo.GetProperty("pedidos").GetInt32());
        Assert.Equal(80m, resumo.GetProperty("total").GetDecimal());
        Assert.Equal(40m, resumo.GetProperty("ticketMedio").GetDecimal());
    }

    [Fact]
    public async Task Auditoria_registra_sucesso_e_erro()
    {
        await ChamarAsync("consultar_pedido", new() { ["pedidoId"] = 4 });
        await ChamarAsync("consultar_pedido", new() { ["pedidoId"] = 888 });

        var linhas = (await File.ReadAllLinesAsync(servidor.ArquivoAuditoria))
            .Select(l => JsonSerializer.Deserialize<JsonElement>(l)).TakeLast(2).ToList();

        Assert.Equal(["ok", "erro"], linhas.Select(l => l.GetProperty("resultado").GetString()));
        Assert.Equal([4, 888], linhas.Select(l => l.GetProperty("argumentos").GetProperty("pedidoId").GetInt32()));
    }

    [Theory]
    [InlineData("DELETE FROM faturas", PostgresErrorCodes.ReadOnlySqlTransaction)]
    [InlineData("SET default_transaction_read_only = off; DELETE FROM faturas", PostgresErrorCodes.InsufficientPrivilege)]
    public async Task Usuario_do_servidor_nao_altera_dados(string sql, string codigo)
    {
        await using var banco = NpgsqlDataSource.Create(servidor.ConexaoLeitura);
        await using var conexao = await banco.OpenConnectionAsync();
        var erro = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            foreach (var comando in sql.Split(';'))
                await new NpgsqlCommand(comando, conexao).ExecuteNonQueryAsync();
        });
        Assert.Equal(codigo, erro.SqlState);
    }

    private async Task<CallToolResult> ChamarAsync(string ferramenta, Dictionary<string, object?> argumentos)
    {
        await using var cliente = await servidor.ConectarAsync();
        return await cliente.CallToolAsync(ferramenta, argumentos);
    }

    private async Task<JsonElement> JsonAsync(string ferramenta, Dictionary<string, object?> argumentos)
    {
        var resposta = await ChamarAsync(ferramenta, argumentos);
        Assert.False(resposta.IsError == true, Texto(resposta));
        return JsonSerializer.Deserialize<JsonElement>(Texto(resposta));
    }

    private static string Texto(CallToolResult resposta) =>
        string.Concat(resposta.Content.OfType<TextContentBlock>().Select(c => c.Text));
}
