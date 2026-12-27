using System.Net;
using System.Text;
using System.Text.Json;
using ErpMcp.Server.Reforma;
using ErpMcp.Server.Tools;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace ErpMcp.Tests;

// O chatbot é trocado por um de mentira: os testes não usam rede nem a chave de verdade.
[Collection("servidor")]
public class ReformaTests(ServidorFixture servidor)
{
    private const string Chave = "chave-de-teste-do-chatbot";
    private const string UmTrecho = """
        {"trechos":[{"citacao":"LC 214/2025, art. 47","link":"https://exemplo","data_fonte":"2026-12-11","eh_lei":true,"texto":"Art. 47."}]}
        """;

    [Fact]
    public async Task Busca_no_chatbot_com_a_chave_no_cabecalho()
    {
        var chatbot = new ChatbotDeMentira(HttpStatusCode.OK, UmTrecho);
        var resposta = await ChamarAsync(chatbot);
        var trecho = Assert.Single(JsonSerializer.Deserialize<JsonElement>(Texto(resposta)).EnumerateArray());

        Assert.Equal("LC 214/2025, art. 47", trecho.GetProperty("citacao").GetString());
        Assert.Equal("2026-12-11", trecho.GetProperty("dataFonte").GetString());
        Assert.True(trecho.GetProperty("ehLei").GetBoolean());

        Assert.Equal("https://chatbot.exemplo/buscar", chatbot.Url);
        Assert.Equal(Chave, chatbot.ChaveRecebida);
        Assert.Equal("crédito nas compras", chatbot.Corpo.GetProperty("pergunta").GetString());
        Assert.Equal(2, chatbot.Corpo.GetProperty("quantidade").GetInt32());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "recusou a chave")]
    [InlineData(HttpStatusCode.TooManyRequests, "limite diário")]
    [InlineData(HttpStatusCode.InternalServerError, "não conseguiu responder")]
    [InlineData(HttpStatusCode.OK, "Não foi possível falar")]
    public async Task Falha_do_chatbot_vira_erro_claro_sem_mostrar_a_chave(HttpStatusCode codigo, string esperado)
    {
        var resposta = await ChamarAsync(new ChatbotDeMentira(codigo, $"<html>{Chave}</html>"));

        Assert.True(resposta.IsError);
        Assert.Contains(esperado, Texto(resposta));
        Assert.DoesNotContain(Chave, Texto(resposta));
        Assert.DoesNotContain(Chave, await File.ReadAllTextAsync(servidor.ArquivoAuditoria));
    }

    [Theory]
    [InlineData("  a ", 5)]
    [InlineData("split payment", 0)]
    [InlineData("split payment", 11)]
    public Task Recusa_parametros_invalidos(string pergunta, int quantidade) =>
        Assert.ThrowsAsync<McpException>(() => new ReformaTools(null!).BuscarArtigo(pergunta, quantidade));

    [Theory]
    [InlineData("http://chatbot.exemplo", Chave)]
    [InlineData("chatbot.exemplo", Chave)]
    [InlineData("https://chatbot.exemplo", null)]
    public void Nao_sobe_sem_https_ou_sem_chave(string url, string? chave)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Reforma:Url"] = url, ["Reforma:Chave"] = chave
        }).Build();
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddMcpServer().AddReforma(config));
    }

    [Fact]
    public async Task Pagina_busca_pelo_servidor_sem_entregar_a_chave_ao_navegador()
    {
        var chatbot = new ChatbotDeMentira(HttpStatusCode.OK, UmTrecho);
        using var ligado = Ligar(chatbot, demo: true);
        using var http = ligado.CreateClient();

        Assert.Contains("\"reforma\":true", await http.GetStringAsync("/api/demo/loja"));
        var resposta = await http.GetAsync("/api/demo/buscar_artigo?pergunta=O%20que%20diz%20o%20art.%2047%3F");
        var texto = await resposta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Contains("LC 214/2025, art. 47", texto);
        Assert.Equal(Chave, chatbot.ChaveRecebida);
        foreach (var caminho in new[] { "/", "/demo.js", "/api/demo/loja" })
            texto += await http.GetStringAsync(caminho);
        Assert.DoesNotContain(Chave, texto + resposta.Headers);
        Assert.DoesNotContain("chatbot.exemplo", texto);

        // Limite próprio, menor que o das outras consultas.
        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await http.GetAsync("/api/demo/buscar_artigo?pergunta=split%20payment")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/demo/estoque_produto?busca=cha")).StatusCode);
    }

    private WebApplicationFactory<Program> Ligar(ChatbotDeMentira chatbot, bool demo = false) =>
        servidor.WithWebHostBuilder(b => b
            .UseWebRoot(ServidorFixture.Caminho("src", "ErpMcp.Server", "wwwroot"))
            .UseSetting("Demo:Ativa", demo.ToString())
            .UseSetting("Demo:BuscasReformaPorMinuto", "1")
            .UseSetting("Reforma:Url", "https://chatbot.exemplo")
            .UseSetting("Reforma:Chave", Chave)
            .ConfigureTestServices(s => s.AddHttpClient<ReformaClient>()
                .ConfigurePrimaryHttpMessageHandler(() => chatbot)));

    private async Task<CallToolResult> ChamarAsync(ChatbotDeMentira chatbot)
    {
        using var ligado = Ligar(chatbot);
        await using var cliente = await ServidorFixture.ConectarAsync(ligado.CreateClient());
        return await cliente.CallToolAsync("buscar_artigo",
            new Dictionary<string, object?> { ["pergunta"] = "crédito nas compras", ["quantidade"] = 2 });
    }

    private static string Texto(CallToolResult resposta) =>
        string.Concat(resposta.Content.OfType<TextContentBlock>().Select(c => c.Text));

    private class ChatbotDeMentira(HttpStatusCode codigo, string corpo) : HttpMessageHandler
    {
        public string? Url { get; private set; }
        public string? ChaveRecebida { get; private set; }
        public JsonElement Corpo { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
        {
            Url = pedido.RequestUri!.ToString();
            ChaveRecebida = pedido.Headers.GetValues("X-API-Key").Single();
            Corpo = JsonSerializer.Deserialize<JsonElement>(await pedido.Content!.ReadAsStringAsync(ct));
            return new HttpResponseMessage(codigo) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
        }
    }
}
