// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;

namespace Carbon.Application.World.Construction.Materials;

/// <summary>Keeps nothing of what a piece would give back: a battle's ruin and an operator's blow drop nothing.</summary>
internal sealed class NoDrops : IMaterialSink
{
    public static readonly NoDrops Instance = new();

    public void Add(string itemId, int quantity)
    {
    }
}
