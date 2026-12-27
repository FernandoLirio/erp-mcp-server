using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace ErpMcp.Tests;

[Collection("servidor")]
public class DemoTests(ServidorFixture servidor)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/api/demo/faturas_vencidas?diasMinimos=0")]
    public async Task Desligada_por_padrao(string caminho)
    {
        var resposta = await servidor.CreateClient().GetAsync(caminho);
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Ligada_abre_a_pagina_mas_o_mcp_continua_exigindo_token()
    {
        using var http = Ligar();
        Assert.Contains("Pergunte ao ERP", await http.GetStringAsync("/"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsync("/mcp", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/outra")).StatusCode);
        Assert.Contains("\"reforma\":false", await http.GetStringAsync("/api/demo/loja")); // sem Reforma:Url
    }

    [Fact]
    public async Task Consulta_traz_os_dados_e_o_registro_da_propria_chamada()
    {
        using var http = Ligar();
        var corpo = await http.GetFromJsonAsync<JsonElement>("/api/demo/consultar_pedido?pedidoId=1");

        Assert.Equal(50m, corpo.GetProperty("dados").GetProperty("total").GetDecimal());
        var registro = corpo.GetProperty("auditoria");
        Assert.Equal("demo", registro.GetProperty("origem").GetString());
        Assert.Equal(1, registro.GetProperty("argumentos").GetProperty("pedidoId").GetInt32());

        var ultima = (await File.ReadAllLinesAsync(servidor.ArquivoAuditoria)).Last();
        Assert.Equal(registro.GetRawText(), ultima);
    }

    [Theory]
    [InlineData("faturas_vencidas?diasMinimos=-1")]
    [InlineData("consultar_pedido?pedidoId=999")]
    [InlineData("estoque_produto?busca=%20")]
    [InlineData("resumo_vendas_periodo?inicio=2026-02-01&fim=2026-01-01")]
    public async Task Usa_as_mesmas_validacoes_das_ferramentas(string consulta)
    {
        using var http = Ligar();
        var resposta = await http.GetAsync($"/api/demo/{consulta}");
        var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.NotEmpty(corpo.GetProperty("erro").GetString()!);
        Assert.Equal("erro", corpo.GetProperty("auditoria").GetProperty("resultado").GetString());
    }

    [Fact]
    public async Task Limita_as_consultas_por_minuto()
    {
        using var http = Ligar(porMinuto: 2);
        var codigos = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
            codigos.Add((await http.GetAsync("/api/demo/estoque_produto?busca=cha")).StatusCode);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], codigos);
    }

    private HttpClient Ligar(int porMinuto = 100) => servidor.WithWebHostBuilder(b => b
        .UseWebRoot(ServidorFixture.Caminho("src", "ErpMcp.Server", "wwwroot"))
        .UseSetting("Demo:Ativa", "true")
        .UseSetting("Demo:ConsultasPorMinuto", porMinuto.ToString())).CreateClient();
}
