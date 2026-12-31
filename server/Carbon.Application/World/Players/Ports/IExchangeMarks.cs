// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Players.Ports;

/// <summary>What an exchange between bags marks.</summary>
internal interface IExchangeMarks
{
    /// <summary>Marks the character as part of an exchange.</summary>
    void MarkExchanged(Guid characterId);
}
