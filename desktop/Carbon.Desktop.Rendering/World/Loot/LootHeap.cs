// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Loot;

/// <summary>
/// How a stack lies on the ground: one piece, two from two on and three from ten on, the others half behind the first.
/// The count comes from the amount alone, so it is the same on every screen; currency lies as one pile.
/// </summary>
internal static class LootHeap
{
    /// <summary>How far the pieces behind lie above the first one, in world units, at most.</summary>
    public const float Rise = 4f;

    private const int ManyFrom = 10;

    /// <summary>Gets how many pieces of a stack of <paramref name="amount"/> are drawn; low quality draws one.</summary>
    public static int Shown(int amount, bool plain) => plain || amount < 2 ? 1 : amount < ManyFrom ? 2 : 3;

    /// <summary>Gets where the <paramref name="index"/>th piece behind the first lies: left of it, then right of it.</summary>
    public static Vector2 Behind(int index) => index == 0 ? new Vector2(-6f, -3f) : new Vector2(6f, -Rise);
}
