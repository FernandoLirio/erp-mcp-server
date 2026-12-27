using System.Net;
using System.Text.Json;
using ModelContextProtocol;

namespace ErpMcp.Server.Reforma;

public record TrechoLei(string Citacao, string? Link, string? DataFonte, bool EhLei, string Texto);

// Chama a API do chatbot da reforma de servidor para servidor. A chave nunca sai daqui.
public class ReformaClient(HttpClient http, ILogger<ReformaClient> log)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public async Task<List<TrechoLei>> BuscarAsync(string pergunta, int quantidade, CancellationToken ct)
    {
        try
        {
            using var resposta = await http.PostAsJsonAsync("buscar", new { pergunta, quantidade }, Json, ct);
            if (!resposta.IsSuccessStatusCode)
            {
                log.LogWarning("O chatbot da reforma respondeu {Codigo}.", (int)resposta.StatusCode);
                throw new McpException(resposta.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "O chatbot da reforma recusou a chave. Confira Reforma:Chave no servidor.",
                    HttpStatusCode.TooManyRequests => "O limite diário de buscas na reforma foi atingido. Tente amanhã.",
                    _ => "O chatbot da reforma não conseguiu responder agora."
                });
            }
            var corpo = await resposta.Content.ReadFromJsonAsync<Resposta>(Json, ct);
            return corpo?.Trechos ?? throw new JsonException("Resposta sem trechos.");
        }
        catch (OperationCanceledException erro) when (!ct.IsCancellationRequested)
        {
            log.LogWarning(erro, "O chatbot da reforma demorou demais.");
            throw new McpException("O chatbot da reforma demorou a responder; ele pode estar acordando. Tente de novo em um minuto.");
        }
        catch (Exception erro) when (erro is HttpRequestException or JsonException)
        {
            log.LogWarning(erro, "Falha ao falar com o chatbot da reforma.");
            throw new McpException("Não foi possível falar com o chatbot da reforma.");
        }
    }

    private record Resposta(List<TrechoLei>? Trechos);
}
