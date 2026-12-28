// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Sleep;

/// <summary>The sleepers of the host, counted world by world.</summary>
/// <param name="Abed">How many lie abed with nothing against it.</param>
/// <param name="Dozing">How many are falling asleep.</param>
/// <param name="IsDisturbed">Whether one who was falling asleep no longer lies so.</param>
internal readonly record struct NightCount(int Abed, int Dozing, bool IsDisturbed);
