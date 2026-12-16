namespace Deckle.Install;

// SetEnvironmentVariable at User scope writes HKCU\Environment and broadcasts WM_SETTINGCHANGE.
public static class UserEnvironment
{
    public const string DataRootVariable = "DECKLE_DATA_ROOT";

    public static void SetDataRoot(string path) =>
        Environment.SetEnvironmentVariable(DataRootVariable, path, EnvironmentVariableTarget.User);

    public static string? GetDataRoot() =>
        Environment.GetEnvironmentVariable(DataRootVariable, EnvironmentVariableTarget.User);

    public static void ClearDataRoot() =>
        Environment.SetEnvironmentVariable(DataRootVariable, null, EnvironmentVariableTarget.User);
}
