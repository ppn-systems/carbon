// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Economy.Repair;

/// <summary>Why the full repair is off: the first requirement the player does not meet.</summary>
internal static class RepairReason
{
    public static string? KeyOf(ReadOnlySpan<RepairRequirement> requirements)
    {
        foreach (RepairRequirement requirement in requirements)
        {
            if (!requirement.IsMet)
            {
                return requirement.Kind switch
                {
                    RepairRequirementKind.Material => "repair.error.materials",
                    RepairRequirementKind.Gold => "repair.error.gold",
                    RepairRequirementKind.Station or _ => "repair.error.station_tier",
                };
            }
        }

        return null;
    }
}
