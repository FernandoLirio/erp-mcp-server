using System.Text.Json;

namespace ErpMcp.Server.Security;

public record RegistroAuditoria(
    DateTimeOffset Quando, string Origem, string Ferramenta, object? Argumentos, string Resultado, long Ms);

public class Auditoria(IHostEnvironment ambiente)
{
    private readonly string _arquivo = Path.Combine(ambiente.ContentRootPath, "logs", "auditoria.jsonl");
    private readonly SemaphoreSlim _trava = new(1, 1);

    public async Task<RegistroAuditoria> RegistrarAsync(
        string origem, string ferramenta, object? argumentos, string resultado, long ms)
    {
        var registro = new RegistroAuditoria(DateTimeOffset.UtcNow, origem, ferramenta, argumentos, resultado, ms);
        var linha = JsonSerializer.Serialize(registro, JsonSerializerOptions.Web);

        await _trava.WaitAsync();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_arquivo)!);
            await File.AppendAllTextAsync(_arquivo, linha + Environment.NewLine);
        }
        finally { _trava.Release(); }
        return registro;
    }
}
