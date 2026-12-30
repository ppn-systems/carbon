// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary>The rig and the speed of each row of a sheet of ADR-179, from the shipped art and <c>monsters.json</c>.</summary>
internal static class MotionFigures
{
    private static readonly MonsterCatalog s_monsters = MonsterCompiler.LoadFromJson(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "resources", "config", "monsters.json")));

    public static MonsterCatalog Monsters => s_monsters;

    public static CompiledVectorRig Rig(SheetSurface surface, int build) =>
        AnimationGrid.TryRig(surface.Art, MotionGrid.Builds[build].RigId, out CompiledVectorRig rig)
            ? rig
            : throw new InvalidOperationException($"the art has no rig for the {MotionGrid.Builds[build].Label} row");

    /// <summary>Gets the chase speed of a row: a monster's own, or the hero's sprint.</summary>
    public static float Speed(int build)
    {
        ushort id = MotionGrid.Builds[build].RigId;
        if (id == 0)
        {
            return 300f;
        }

        foreach (MonsterDefinition monster in s_monsters.Definitions)
        {
            if (monster.ArchetypeId == id)
            {
                return monster.Stats.Speed;
            }
        }

        throw new InvalidOperationException($"monsters.json has no archetype {id}");
    }

    /// <summary>Gets the speed a figure goes about at: the hero's walk, or a monster's patrol.</summary>
    public static float Stroll(int build) => MotionGrid.Builds[build].RigId == 0 ? 180f : Speed(build) * 0.6f;
}
