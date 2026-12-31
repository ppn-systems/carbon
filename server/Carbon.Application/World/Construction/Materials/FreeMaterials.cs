// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;

namespace Carbon.Application.World.Construction.Materials;

/// <summary>The materials of creative mode: always enough, and nothing comes back (ADR-078).</summary>
internal sealed class FreeMaterials : IMaterialSource
{
    public static readonly FreeMaterials Instance = new();

    public int CountOf(string itemId) => int.MaxValue;

    public int Take(string itemId, int quantity) => quantity;

    public void Add(string itemId, int quantity)
    {
    }
}
