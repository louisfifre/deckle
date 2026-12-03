using Microsoft.Extensions.Configuration;

namespace PenpotMcp.Hosting;

/// <summary>Settings of the host. The tokens live here only; ToString never shows them.</summary>
public sealed class PenpotMcpSettings
{
    public string BaseUrl { get; init; } = "http://penpot-frontend:8080";
    public required string PenpotToken { get; init; }
    public required string SessionToken { get; init; }
    public required string ManagerToken { get; init; }
    public bool DrawThroughApi { get; init; }
    public bool ExportThroughApi { get; init; }

    public override string ToString() => $"PenpotMcpSettings(BaseUrl={BaseUrl})";

    /// <summary>Reads the three token files named by environment variables, PENPOT_BASE_URL, and the Penpot:* options.</summary>
    public static PenpotMcpSettings FromEnvironment(IConfiguration configuration) => new()
    {
        BaseUrl = Environment.GetEnvironmentVariable("PENPOT_BASE_URL") is { Length: > 0 } url ? url : "http://penpot-frontend:8080",
        PenpotToken = ReadTokenFile("PENPOT_ACCESS_TOKEN_FILE"),
        SessionToken = ReadTokenFile("PENPOT_MCP_SESSION_TOKEN_FILE"),
        ManagerToken = ReadTokenFile("PENPOT_MCP_MANAGER_TOKEN_FILE"),
        DrawThroughApi = configuration.GetValue("Penpot:DrawThroughApi", false),
        ExportThroughApi = configuration.GetValue("Penpot:ExportThroughApi", false),
    };

    private static string ReadTokenFile(string variable)
    {
        var path = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException($"{variable} is not set: it must name a file that holds the token.");
        if (!File.Exists(path))
            throw new InvalidOperationException($"{variable} names a file that does not exist: {path}");
        var token = File.ReadAllText(path).Trim();
        return token.Length > 0 ? token : throw new InvalidOperationException($"The file named by {variable} is empty.");
    }
}
