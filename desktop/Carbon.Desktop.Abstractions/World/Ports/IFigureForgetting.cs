// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>
/// A world that can forget every figure at once: a link lost, a way into a world, a journey. What vanishes then has not
/// ended, so nothing shows an end for it.
/// </summary>
public interface IFigureForgetting
{
    /// <summary>Gets how often every figure was forgotten.</summary>
    int TimesForgotten { get; }
}
