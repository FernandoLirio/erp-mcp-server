using ErpMcp.Server.Security;
using ErpMcp.Server.Tools;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using ModelContextProtocol;

namespace ErpMcp.Tests;

// Não usam banco: as validações precisam barrar a chamada antes de qualquer consulta.
public class ValidacaoTests
{
    private readonly FaturasTools _faturas = new(null!);
    private readonly ConsultasTools _consultas = new(null!);

    [Theory]
    [InlineData(-1, 50)]
    [InlineData(3651, 50)]
    [InlineData(0, 0)]
    [InlineData(0, 201)]
    public Task Faturas_recusa_parametros_fora_da_faixa(int dias, int limite) =>
        Assert.ThrowsAsync<McpException>(() => _faturas.FaturasVencidas(dias, limite));

    [Fact]
    public async Task Estoque_recusa_busca_vazia_ou_longa()
    {
        await Assert.ThrowsAsync<McpException>(() => _consultas.EstoqueDoProduto("  "));
        await Assert.ThrowsAsync<McpException>(() => _consultas.EstoqueDoProduto(new string('a', 101)));
    }

    [Theory]
    [InlineData("2026-02-01", "2026-01-31")]
    [InlineData("2025-01-01", "2026-01-03")]
    public Task Resumo_recusa_periodo_invalido(string inicio, string fim) =>
        Assert.ThrowsAsync<McpException>(() =>
            _consultas.ResumoVendasPeriodo(DateOnly.Parse(inicio), DateOnly.Parse(fim)));
}

public class TokenTests
{
    private const string Token = "token-de-teste-com-mais-de-32-caracteres";

    [Theory]
    [InlineData(null, false)]
    [InlineData("Bearer errado", false)]
    [InlineData("Basic " + Token, false)]
    [InlineData("Bearer " + Token, true)]
    public async Task So_passa_com_o_token_certo(string? header, bool esperado)
    {
        var passou = false;
        var middleware = new TokenMiddleware(_ => { passou = true; return Task.CompletedTask; }, Config(Token));
        var http = new DefaultHttpContext();
        http.Request.Headers.Authorization = header;

        await middleware.InvokeAsync(http);

        Assert.Equal(esperado, passou);
        Assert.Equal(esperado ? 200 : 401, http.Response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("curto")]
    public void Servidor_nao_sobe_sem_token_forte(string? token) =>
        Assert.Throws<InvalidOperationException>(() => new TokenMiddleware(_ => Task.CompletedTask, Config(token)));

    private static IConfiguration Config(string? token) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Mcp:Token"] = token }).Build();
}
