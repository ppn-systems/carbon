// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;

namespace Carbon.Host.Tests;

/// <summary>Takes the word of a changed character and does with it what the test says.</summary>
internal sealed class RecordingCharacterChanges(Action<PlayerState>? markedDirty = null) : ICharacterChanges
{
    public void MarkDirty(PlayerState state, bool inventoryChanged = true) => markedDirty?.Invoke(state);

    public void MarkExchanged(PlayerState state)
    {
    }
}
