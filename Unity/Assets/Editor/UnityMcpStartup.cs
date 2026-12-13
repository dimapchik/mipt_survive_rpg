using MCPForUnity.Editor.Services;
using MCPForUnity.Editor.Services.Transport.Transports;
using UnityEditor;
using UnityEngine;

// Match this project's local Codex stdio connection without changing the
// transport preference used by other Unity projects.
[InitializeOnLoad]
internal static class UnityMcpStartup
{
    static UnityMcpStartup()
    {
        if (Application.isBatchMode || AssetDatabase.IsAssetImportWorkerProcess())
            return;

        // Codex is configured explicitly; prevent a duplicate MCP server entry.
        SessionState.SetBool(StartupConfigRewrite.SESSION_GUARD_KEY, true);

        EditorConfigurationCache.Instance.PinStdioForSession();
        EditorApplication.delayCall += StartBridge;
    }

    private static void StartBridge()
    {
        if (!StdioBridgeHost.IsRunning)
            StdioBridgeHost.StartAutoConnect();
    }
}
