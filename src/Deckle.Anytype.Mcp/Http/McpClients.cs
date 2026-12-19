namespace Deckle.Anytype.Mcp;

public sealed record McpClientProfile(
    string Id,
    McpSurface Surface,
    string TokenSecretName,
    string TokenEnvVar);

public static class McpClients
{
    private static readonly McpSurface ProjectManagementSurface = new(
        "project-management",
        api => McpToolset.Build(api, ToolProfile.ProjectManagement, management: true));

    private static readonly McpSurface SchemaAdminSurface = new(
        "schema-admin",
        api => McpToolset.Build(api, ToolProfile.SchemaAdmin, management: false));

    public static readonly McpClientProfile Claude = new(
        "claude", ProjectManagementSurface, "mcp-token-claude", "DECKLE_MCP_TOKEN_CLAUDE");

    public static readonly McpClientProfile SchemaAdmin = new(
        "schema-admin", SchemaAdminSurface,
        "mcp-token-schema-admin", "DECKLE_MCP_TOKEN_SCHEMA_ADMIN");

    public static readonly IReadOnlyList<McpClientProfile> All =
        new[] { Claude, SchemaAdmin };
}
