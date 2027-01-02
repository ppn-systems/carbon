// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Reveal;

/// <summary>What lets a player ask for the next draw from the open reveal. The feature that shows it says whether there is one.</summary>
internal interface IRevealRepeat
{
    /// <summary>Gets whether another draw can be asked for now. Read every frame.</summary>
    bool CanRepeat { get; }

    /// <summary>Asks for it; the feature shows the result when the server tells it.</summary>
    void Repeat();
}
