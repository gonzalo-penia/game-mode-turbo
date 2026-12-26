using System.Text.RegularExpressions;
using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Platform;

public static partial class PowerPlanParser
{
    [GeneratedRegex(@"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\s*\(([^)]+)\)\s*(\*)?", RegexOptions.CultureInvariant)]
    private static partial Regex PowerPlanLineRegex();

    public static IReadOnlyList<PowerPlanInfo> ParseListOutput(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        var plansByGuid = new Dictionary<string, PowerPlanInfo>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in PowerPlanLineRegex().Matches(output))
        {
            var rawGuid = match.Groups[1].Value;
            if (!System.Guid.TryParse(rawGuid, out var parsedGuid))
            {
                continue;
            }

            var canonicalGuid = parsedGuid.ToString("D");
            var name = match.Groups[2].Value.Trim();
            var isActive = match.Groups[3].Success;

            if (plansByGuid.TryGetValue(canonicalGuid, out var existing))
            {
                if (isActive && !existing.IsActive)
                {
                    plansByGuid[canonicalGuid] = existing with { IsActive = true };
                }
            }
            else
            {
                plansByGuid[canonicalGuid] = new PowerPlanInfo(canonicalGuid, name, isActive);
            }
        }

        return [.. plansByGuid.Values];
    }

    public static PowerPlanInfo? ParseActiveSchemeOutput(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        var match = PowerPlanLineRegex().Match(output);
        if (!match.Success || !System.Guid.TryParse(match.Groups[1].Value, out var parsedGuid))
        {
            return null;
        }

        var name = match.Groups[2].Value.Trim();
        return new PowerPlanInfo(parsedGuid.ToString("D"), name, true);
    }

    public static bool IsValidGuid(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && System.Guid.TryParse(value.Trim(), out _);
    }
}
