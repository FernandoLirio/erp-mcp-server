using System.Diagnostics;
using ErpMcp.Data;
using ErpMcp.Server.Demo;
using ErpMcp.Server.Security;
using ErpMcp.Server.Tools;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var conexao = builder.Configuration.GetConnectionString("Erp")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Erp.");

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(conexao));
builder.Services.AddSingleton<FaturasRepository>();
builder.Services.AddSingleton<ConsultasRepository>();
builder.Services.AddSingleton<Auditoria>();
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<FaturasTools>()
    .WithTools<ConsultasTools>()
    .AddReforma(builder.Configuration)
    .WithRequestFilters(filtros => filtros.AddCallToolFilter(next => async (contexto, ct) =>
    {
        var auditoria = contexto.Services!.GetRequiredService<Auditoria>();
        var relogio = Stopwatch.StartNew();
        var resultado = "erro";
        try
        {
            var resposta = await next(contexto, ct);
            resultado = resposta.IsError == true ? "erro" : "ok";
            return resposta;
        }
        finally
        {
            await auditoria.RegistrarAsync("mcp", contexto.Params?.Name ?? "?", contexto.Params?.Arguments,
                resultado, relogio.ElapsedMilliseconds);
        }
    }));

// Desligada por padrão: a página não pede login, então só serve para dados fictícios.
var demoAtiva = builder.Configuration.GetValue("Demo:Ativa", false);
if (demoAtiva) builder.Services.AddDemo(builder.Configuration);

var app = builder.Build();
if (demoAtiva) app.UsePaginaDemo();

// Tudo o que não é da página de demonstração exige token.
app.UseWhen(http => !demoAtiva || !http.Request.Path.StartsWithSegments(DemoEndpoints.Prefixo),
    protegido => protegido.UseMiddleware<TokenMiddleware>());

if (demoAtiva)
{
    app.UseRateLimiter();
    app.MapDemo();
}
app.MapMcp("/mcp");
app.Run();
