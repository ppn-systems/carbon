// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Rendering.Common;

/// <summary>What the own character's body is doing: alive, fallen, flying, hungry, swinging.</summary>
/// <param name="Combat">The hero's state.</param>
/// <param name="Rift">The run that says whether the hero lies down in a rift.</param>
public readonly record struct HeroViews(IWorldCombatView Combat, IRiftSession Rift);
