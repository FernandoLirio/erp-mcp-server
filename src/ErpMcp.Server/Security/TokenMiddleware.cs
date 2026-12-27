using System.Security.Cryptography;
using System.Text;

namespace ErpMcp.Server.Security;

public class TokenMiddleware(RequestDelegate next, IConfiguration config)
{
    private readonly byte[] _esperado = Hash(config["Mcp:Token"] is { Length: >= 32 } token
        ? token
        : throw new InvalidOperationException("Configure Mcp:Token com pelo menos 32 caracteres."));

    public async Task InvokeAsync(HttpContext http)
    {
        const string prefixo = "Bearer ";
        var header = http.Request.Headers.Authorization.ToString();

        if (!header.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase)
            || !CryptographicOperations.FixedTimeEquals(Hash(header[prefixo.Length..].Trim()), _esperado))
        {
            http.Response.StatusCode = StatusCodes.Status401Unauthorized;
            http.Response.Headers.WWWAuthenticate = "Bearer";
            return;
        }
        await next(http);
    }

    private static byte[] Hash(string valor) => SHA256.HashData(Encoding.UTF8.GetBytes(valor));
}
