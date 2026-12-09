// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Menu;

/// <summary>An action on the title screen (ADR-064).</summary>
internal enum StartMenuAction
{
    /// <summary>Open the offline Singleplayer World Browser.</summary>
    Singleplayer,

    /// <summary>Open the Multiplayer Server Browser.</summary>
    Multiplayer,

    /// <summary>Cycle client display language on the title screen.</summary>
    Language,

    /// <summary>Open Options, Audio and Controls.</summary>
    Options,

    /// <summary>Close the game.</summary>
    Quit,

    /// <summary>Open the Hero Name and Skin profile editor (ADR-074).</summary>
    Profile,
}
