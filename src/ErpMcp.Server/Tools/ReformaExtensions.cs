using ErpMcp.Server.Reforma;

namespace ErpMcp.Server.Tools;

public static class ReformaExtensions
{
    // Sem Reforma:Url, o servidor sobe só com as ferramentas do ERP.
    public static IMcpServerBuilder AddReforma(this IMcpServerBuilder mcp, IConfiguration config)
    {
        var url = config["Reforma:Url"];
        if (string.IsNullOrWhiteSpace(url)) return mcp;

        // A chave vai no cabeçalho, então fora do próprio computador só com HTTPS.
        if (!Uri.TryCreate(url.TrimEnd('/') + "/", UriKind.Absolute, out var endereco)
            || !(endereco.Scheme == Uri.UriSchemeHttps || (endereco.Scheme == Uri.UriSchemeHttp && endereco.IsLoopback)))
            throw new InvalidOperationException("Reforma:Url deve começar com https:// (http:// só em localhost).");

        var chave = config["Reforma:Chave"];
        if (string.IsNullOrWhiteSpace(chave))
            throw new InvalidOperationException("Configure Reforma:Chave (user-secrets ou variável de ambiente).");

        mcp.Services.AddHttpClient<ReformaClient>(http =>
            {
                http.BaseAddress = endereco;
                http.Timeout = TimeSpan.FromSeconds(50);
                http.DefaultRequestHeaders.Add("X-API-Key", chave);
            })
            // Um redirecionamento levaria a chave para outro endereço.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        return mcp.WithTools<ReformaTools>();
    }
}
