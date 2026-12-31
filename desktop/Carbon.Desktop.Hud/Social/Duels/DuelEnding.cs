// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Duels;

namespace Carbon.Desktop.Hud.Social.Duels;

/// <summary>How the last duel ended, and when the server said so.</summary>
internal readonly record struct DuelEnding(DuelResult Result, DateTimeOffset At)
{
    /// <summary>Gets whether the duel was fought to an end: a victory, a defeat or a draw.</summary>
    public bool IsFought => this.Result is DuelResult.Victory or DuelResult.Defeat or DuelResult.Draw;
}
