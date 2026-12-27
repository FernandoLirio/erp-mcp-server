using System.Text.Json;

namespace ErpMcp.Server.Security;

public class Auditoria(IHostEnvironment ambiente)
{
    private readonly string _arquivo = Path.Combine(ambiente.ContentRootPath, "logs", "auditoria.jsonl");
    private readonly SemaphoreSlim _trava = new(1, 1);

    public async Task RegistrarAsync(string ferramenta, object? argumentos, string resultado, long ms)
    {
        var linha = JsonSerializer.Serialize(
            new { quando = DateTimeOffset.UtcNow, ferramenta, argumentos, resultado, ms });

        await _trava.WaitAsync();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_arquivo)!);
            await File.AppendAllTextAsync(_arquivo, linha + Environment.NewLine);
        }
        finally { _trava.Release(); }
    }
}
