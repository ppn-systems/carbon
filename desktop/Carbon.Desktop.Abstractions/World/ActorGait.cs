// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>How an actor is drawn moving. Only what is seen; the server knows nothing of it.</summary>
public static class ActorGait
{
    /// <summary>Gets whether an actor this fast is drawn walking.</summary>
    /// <param name="velocity">World units a second.</param>
    public static bool IsDrawnWalking(Vector2 velocity) => velocity.LengthSquared() > 9f;
}
