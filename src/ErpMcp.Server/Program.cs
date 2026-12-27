using System.Diagnostics;
using ErpMcp.Data;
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
            await auditoria.RegistrarAsync(contexto.Params?.Name ?? "?", contexto.Params?.Arguments,
                resultado, relogio.ElapsedMilliseconds);
        }
    }));

var app = builder.Build();
app.UseMiddleware<TokenMiddleware>();
app.MapMcp("/mcp");
app.Run();
