// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Abstractions.World.Exploration;

/// <summary>The lightning of a storm as the server announces it (ADR-078).</summary>
public interface ILightningSession
{
    /// <summary>Copies the strikes that are about to land or still flash.</summary>
    /// <param name="destination">Where they go.</param>
    /// <returns>How many were copied.</returns>
    int Copy(Span<LightningView> destination);

    /// <summary>Gets how many strikes have landed so far and where the latest one did.</summary>
    /// <returns>The count and the position.</returns>
    (uint Count, Vector2 Position) Landed();
}
