// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Sidecar;

namespace Carbon.Hosting.Lifecycle.Singleplayer;

/// <summary>
/// What the owner of a local world asks of it (ADR-064, ADR-199, ADR-203). A server that is not a local world, and one
/// that is not yet built, takes none of it.
/// </summary>
public interface ILocalWorldRequests
{
    /// <summary>Asks for the pause, or ends it.</summary>
    void SetPaused(bool paused);

    /// <summary>Allows cheats, or forbids them; a world of one life never allows them.</summary>
    void SetCheats(bool allowed);

    /// <summary>Switches the game mode; only while cheats are allowed.</summary>
    void SetGameMode(GameMode mode);

    /// <summary>Opens the door to the local network, or shuts it and lets every guest go.</summary>
    void SetLanOpen(bool open);

    /// <summary>Sends one guest out.</summary>
    void SendOut(string guest);
}
