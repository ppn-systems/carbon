// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Views;

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>The lit charges as the server tells of them (ADR-228 D10). The client decides nothing about what they do.</summary>
public interface IChargeSession
{
    /// <summary>Copies the charges that burn or have just gone off.</summary>
    /// <param name="destination">Where they go.</param>
    /// <returns>How many were copied.</returns>
    int Copy(Span<ChargeView> destination);
}
