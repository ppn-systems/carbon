// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Sidecar;

namespace Carbon.Progression.Modes;

/// <summary>
/// Who may be creative (ADR-078): on entry into a world, and when the singleplayer cheat lock moves or a mode is asked for.
/// In singleplayer the lock decides; in multiplayer the role does.
/// </summary>
public static class CreativeModeRule
{
    /// <summary>Decides how an entering player stands.</summary>
    /// <param name="singleplayer">Whether the host runs a singleplayer world.</param>
    /// <param name="cheatsAllowed">Whether cheats are allowed there; read only in singleplayer.</param>
    /// <param name="worldMode">The mode of the singleplayer world; read only in singleplayer.</param>
    /// <param name="roleAllows">Whether the player's role may change the mode; read only in multiplayer.</param>
    /// <param name="saved">The traits saved on the character.</param>
    public static CreativeStanding OnEntry(bool singleplayer, bool cheatsAllowed, GameMode worldMode, bool roleAllows, CharacterTraits saved)
    {
        bool savedFlying = (saved & CharacterTraits.CreativeFlying) != 0;
        if (singleplayer)
        {
            if (!cheatsAllowed)
            {
                bool forced = worldMode == GameMode.Creative;
                return new CreativeStanding(forced, forced && savedFlying);
            }

            // A character that has not been in the world yet takes the world's mode.
            if ((saved & CharacterTraits.StarterLoadoutGranted) == 0 && worldMode == GameMode.Creative)
            {
                return new CreativeStanding(true, false);
            }
        }
        else if (!roleAllows)
        {
            return default;
        }

        bool creative = (saved & CharacterTraits.CreativeMode) != 0;
        return new CreativeStanding(creative, creative && savedFlying);
    }

    /// <summary>
    /// Decides how a guest of a local world stands (ADR-203 D4): as the world's mode says. The cheats and the mode asked for
    /// are the owner's alone.
    /// </summary>
    /// <param name="worldMode">The mode of the world.</param>
    /// <param name="wasFlying">Whether the guest flew, or saved a flight, and may go on.</param>
    public static CreativeStanding OfGuest(GameMode worldMode, bool wasFlying) => OnSwitch(worldMode == GameMode.Creative, wasFlying);

    /// <summary>Decides how a player stands after a switch of mode: only one who stays creative goes on flying.</summary>
    /// <param name="creative">The mode switched to.</param>
    /// <param name="wasFlying">Whether the player flew before it, and may go on.</param>
    public static CreativeStanding OnSwitch(bool creative, bool wasFlying) => new(creative, creative && wasFlying);

    /// <summary>Decides what a move of the cheat lock, or a mode asked for, does to the players of a world.</summary>
    /// <param name="cheatsAllowed">Whether cheats are allowed from now on.</param>
    /// <param name="worldMode">The mode of the world from now on.</param>
    /// <param name="requested">The mode asked for, or <see langword="null"/> when only the lock moved.</param>
    public static CreativeChange OnChange(bool cheatsAllowed, GameMode worldMode, GameMode? requested)
    {
        if (!cheatsAllowed)
        {
            return requested is { } asked && asked != worldMode
                ? new CreativeChange(CreativeChangeKind.Forbidden, false, false, false)
                : new CreativeChange(CreativeChangeKind.Apply, worldMode == GameMode.Creative, KeepsFlight: true, EndsGodMode: true);
        }

        return requested is { } mode
            ? new CreativeChange(CreativeChangeKind.Apply, mode == GameMode.Creative, KeepsFlight: false, EndsGodMode: false)
            : new CreativeChange(CreativeChangeKind.Unchanged, false, false, false);
    }
}
