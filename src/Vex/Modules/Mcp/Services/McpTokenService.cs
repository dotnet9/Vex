using System;
using Vex.Core.Services;

namespace Vex.Modules.Mcp.Services;

public static class McpTokenService
{
    private const int MinimumLength = 24;

    public static string Current => AppSettingsStore.Shared.Current.McpAuthorizationToken ?? string.Empty;

    public static bool IsValid(string token)
    {
        return !string.IsNullOrWhiteSpace(token) && token.Trim().Length >= MinimumLength;
    }

    public static bool TrySave(string token)
    {
        var trimmed = token.Trim();
        if (!IsValid(trimmed))
        {
            return false;
        }
        AppSettingsStore.Shared.Update(settings => settings with { McpAuthorizationToken = trimmed });
        return true;
    }

    public static string Regenerate()
    {
        var token = "vx_" + Guid.NewGuid().ToString("N");
        AppSettingsStore.Shared.Update(settings => settings with { McpAuthorizationToken = token });
        return token;
    }
}
