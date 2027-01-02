// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>The lit charges as the server tells of them (ADR-228 D10). The client decides nothing about what they do.</summary>
public interface IChargeSession
{
    /// <summary>Gets whether the charge the hero threw last still burns, as far as the server has told of it.</summary>
    bool IsOwnBurning { get; }

    /// <summary>Takes note that the hero asked to throw a charge, so that the server's word of it is known as their own.</summary>
    /// <param name="from">Where the hero stands.</param>
    void Thrown(Vector2 from);

    /// <summary>Copies the charges that burn or have just gone off.</summary>
    /// <param name="destination">Where they go.</param>
    /// <returns>How many were copied.</returns>
    int Copy(Span<ChargeView> destination);
}
