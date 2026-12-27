using System.Text;
using DotNet.Testcontainers.Builders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol.Client;
using Npgsql;
using Testcontainers.PostgreSql;

namespace ErpMcp.Tests;

[CollectionDefinition("servidor")]
public class ServidorCollection : ICollectionFixture<ServidorFixture>;

// Sobe um Postgres descartável e o servidor em memória, sem tocar no banco de desenvolvimento.
public class ServidorFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string Token = "token-de-teste-com-mais-de-32-caracteres";
    private const string Senha = "senha-de-teste";

    private const string Dados = """
        INSERT INTO clientes (nome, email, uf) VALUES
          ('Padaria Sol', 'sol@exemplo.com', 'SP'), ('Mercado Lua', 'lua@exemplo.com', 'RJ');
        INSERT INTO produtos (sku, nome, preco) VALUES
          ('CAFE-1', 'Café torrado', 20.00), ('CHA-1', 'Chá verde', 10.00);
        INSERT INTO estoque VALUES (1, 5, 10), (2, 50, 10);
        INSERT INTO pedidos (cliente_id, data_pedido, status) VALUES
          (1, '2026-01-10', 'faturado'), (2, '2026-01-31', 'faturado'),
          (1, '2026-01-15', 'cancelado'), (2, '2026-02-01', 'faturado');
        INSERT INTO itens_pedido VALUES
          (1, 1, 2, 20.00), (1, 2, 1, 10.00), (2, 2, 3, 10.00), (3, 1, 9, 20.00), (4, 1, 1, 20.00);
        INSERT INTO faturas (pedido_id, valor, vencimento, pago_em) VALUES
          (1, 50.00, current_date - 45, NULL),
          (2, 30.00, current_date - 30, NULL),
          (4, 20.00, current_date - 60, current_date - 50);
        """;

    private readonly string _pasta = Directory.CreateTempSubdirectory("erpmcp-").FullName;
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("erp").WithUsername("erp_admin").WithPassword("admin-de-teste")
        .WithEnvironment("ERP_LEITURA_PASSWORD", Senha)
        .WithResourceMapping(Script("01-schema.sql"), Destino("01-schema.sql"))
        .WithResourceMapping(Encoding.UTF8.GetBytes(Dados), Destino("02-dados.sql"))
        .WithResourceMapping(Script("03-acesso.sql"), Destino("03-acesso.sql"))
        .Build();

    public string ConexaoLeitura => new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
    {
        Username = "erp_leitura", Password = Senha
    }.ConnectionString;

    public string ArquivoAuditoria => Path.Combine(_pasta, "logs", "auditoria.jsonl");

    public Task<McpClient> ConectarAsync() => ConectarAsync(CreateClient());

    public static Task<McpClient> ConectarAsync(HttpClient http) => McpClient.CreateAsync(new HttpClientTransport(
        new HttpClientTransportOptions
        {
            Endpoint = new Uri("http://localhost/mcp"),
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {Token}" }
        }, http));

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
        .UseEnvironment("Testing")
        .UseContentRoot(_pasta)
        .UseSetting("ConnectionStrings:Erp", ConexaoLeitura)
        .UseSetting("Mcp:Token", Token);

    public Task InitializeAsync() => _postgres.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        Directory.Delete(_pasta, recursive: true);
    }

    private static FilePath Destino(string nome) => FilePath.Of($"/docker-entrypoint-initdb.d/{nome}");

    private static byte[] Script(string nome) => File.ReadAllBytes(Caminho("db", nome));

    // Caminho a partir da raiz do repositório.
    public static string Caminho(params string[] partes)
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(pasta.FullName, "ErpMcp.slnx"))) pasta = pasta.Parent!;
        return Path.Combine([pasta.FullName, .. partes]);
    }
}
