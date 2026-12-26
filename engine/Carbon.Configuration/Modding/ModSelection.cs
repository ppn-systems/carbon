// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>What <c>mods.json</c> chose: which packs are on, and in which order they come (ADR-069, ADR-071).</summary>
internal sealed class ModSelection
{
    private readonly ModToggleDocument _toggle;

    private ModSelection(ModToggleDocument toggle)
    {
        _toggle = toggle;
        this.Priorities = ModToggleStore.BuildPriorityOverrides(toggle);
    }

    /// <summary>Gets the places the load order gives, or <see langword="null"/> when it names none.</summary>
    public IReadOnlyDictionary<string, int>? Priorities { get; }

    /// <summary>
    /// Reads the choice made in <paramref name="modsDirectory"/>. When <c>mods.json</c> cannot be read, the fault is told and
    /// every pack uses its own default.
    /// </summary>
    public static ModSelection Read(string modsDirectory, Action<ModScanFault> onFault)
    {
        ModToggleDocument toggle;
        try
        {
            toggle = ModToggleStore.Read(modsDirectory);
        }
        catch (Exception ex) when (ModScanFault.IsBadFile(ex))
        {
            onFault(new ModScanFault(ModPackFormat.ToggleFileName, ModLeftOutReason.UnreadableSettings, ex));
            toggle = new ModToggleDocument();
        }

        return new ModSelection(toggle);
    }

    /// <summary>Parts <paramref name="packs"/> into those that are on and those that are off.</summary>
    public (List<ModPack> On, List<ModPack> Off) Part(List<ModPack> packs)
    {
        List<ModPack> on = new(packs.Count);
        List<ModPack> off = new(packs.Count);
        for (int i = 0; i < packs.Count; i++)
        {
            (_toggle.IsOn(packs[i].Manifest) ? on : off).Add(packs[i]);
        }

        return (on, off);
    }

    /// <summary>Sorts <paramref name="packs"/> by the chosen order, without regard to their dependencies.</summary>
    public void Sort(List<ModPack> packs) => packs.Sort((a, b) => ModDependencySorter.CompareByPriority(a, b, this.Priorities));
}
