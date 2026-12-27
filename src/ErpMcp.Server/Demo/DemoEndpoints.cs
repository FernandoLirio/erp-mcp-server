using System.Diagnostics;
using System.Threading.RateLimiting;
using ErpMcp.Server.Reforma;
using ErpMcp.Server.Security;
using ErpMcp.Server.Tools;
using ModelContextProtocol;

namespace ErpMcp.Server.Demo;

// Página pública de demonstração. Usa as mesmas classes de ferramentas do /mcp, então as
// validações são as mesmas. Só ligue (Demo:Ativa) com dados fictícios: ela não pede login.
public static class DemoEndpoints
{
    public const string Prefixo = "/api/demo";
    private const string Limite = "demo";
    private const string LimiteReforma = "demo-reforma";

    public static void AddDemo(this IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<FaturasTools>();
        services.AddScoped<ConsultasTools>();

        var porMinuto = config.GetValue("Demo:ConsultasPorMinuto", 30);
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(Limite, PorVisitante(porMinuto));
            // Menor que o das outras: a cota diária do chatbot é uma só para todos os visitantes.
            o.AddPolicy(LimiteReforma, PorVisitante(config.GetValue("Demo:BuscasReformaPorMinuto", 6)));
        });

        static Func<HttpContext, RateLimitPartition<string>> PorVisitante(int limite) =>
            http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
                _ => new() { PermitLimit = limite, Window = TimeSpan.FromMinutes(1) });
    }

    public static void UsePaginaDemo(this WebApplication app)
    {
        app.Use((http, next) =>
        {
            var h = http.Response.Headers;
            h.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data:; base-uri 'none'; frame-ancestors 'none'; form-action 'self'";
            h.XContentTypeOptions = "nosniff";
            h["Referrer-Policy"] = "no-referrer";
            return next(http);
        });
        app.UseDefaultFiles();
        app.UseStaticFiles();
    }

    public static void MapDemo(this WebApplication app)
    {
        var demo = app.MapGroup(Prefixo).RequireRateLimiting(Limite);
        var loja = app.Configuration["Loja:Nome"] ?? "Loja Exemplo";

        // Só existe com Reforma:Url configurada; a página esconde a pergunta quando não há.
        var temReforma = app.Services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(ReformaClient));

        demo.MapGet("/loja", () => new { nome = loja, reforma = temReforma });

        // O navegador fala só com este servidor, que guarda a chave e chama o chatbot.
        if (temReforma)
            demo.MapGet("/buscar_artigo", (string pergunta, ReformaClient reforma, Auditoria a, CancellationToken ct) =>
                ResponderAsync(a, "buscar_artigo", new { pergunta },
                    () => new ReformaTools(reforma).BuscarArtigo(pergunta, quantidade: 3, ct)))
                .RequireRateLimiting(LimiteReforma);

        demo.MapGet("/faturas_vencidas", (int diasMinimos, FaturasTools t, Auditoria a, CancellationToken ct) =>
            ResponderAsync(a, "faturas_vencidas", new { diasMinimos },
                () => t.FaturasVencidas(diasMinimos, ct: ct)));

        demo.MapGet("/consultar_pedido", (int pedidoId, ConsultasTools t, Auditoria a, CancellationToken ct) =>
            ResponderAsync(a, "consultar_pedido", new { pedidoId }, () => t.ConsultarPedido(pedidoId, ct)));

        demo.MapGet("/estoque_produto", (string busca, ConsultasTools t, Auditoria a, CancellationToken ct) =>
            ResponderAsync(a, "estoque_produto", new { busca }, () => t.EstoqueDoProduto(busca, ct)));

        demo.MapGet("/resumo_vendas_periodo",
            (DateOnly inicio, DateOnly fim, ConsultasTools t, Auditoria a, CancellationToken ct) =>
                ResponderAsync(a, "resumo_vendas_periodo", new { inicio, fim },
                    () => t.ResumoVendasPeriodo(inicio, fim, ct)));
    }

    // Devolve ao visitante só o registro da própria chamada, nunca o arquivo de auditoria.
    private static async Task<IResult> ResponderAsync<T>(
        Auditoria auditoria, string ferramenta, object argumentos, Func<Task<T>> consultar)
    {
        var relogio = Stopwatch.StartNew();
        var resultado = "erro";
        T? dados = default;
        string? erro = null;
        RegistroAuditoria registro;
        try
        {
            dados = await consultar();
            resultado = "ok";
        }
        catch (McpException e) { erro = e.Message; }
        finally
        {
            registro = await auditoria.RegistrarAsync(
                "demo", ferramenta, argumentos, resultado, relogio.ElapsedMilliseconds);
        }
        return erro is null
            ? Results.Ok(new { dados, auditoria = registro })
            : Results.BadRequest(new { erro, auditoria = registro });
    }
}
