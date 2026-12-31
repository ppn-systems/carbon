// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Progression.Modes;

namespace Carbon.Application.World.Creative;

/// <summary>Who plays in Creative Mode in one world (ADR-078): on entry, by command and when the cheat lock moves.</summary>
internal sealed class CreativeModes(Lock gate, PlayerRegistry players, CreativeAccess access, CreativeSwitch change) : IModeEntry
{
    /// <summary>Puts an entering player where the policy says. Called under the world lock.</summary>
    public void EnterLocked(ulong connectionId, PlayerState state) =>
        change.ApplyLocked(state, access.OnEntry(connectionId, state.SourceCharacter.Flags));

    /// <summary>Switches one player, who goes on flying where the mode stays creative. Called under the world lock.</summary>
    public void SetCreativeLocked(PlayerState state, bool creative) =>
        change.ApplyLocked(state, CreativeModeRule.OnSwitch(creative, state.IsCreativeFlying));

    /// <summary>Whether the connection's player is in creative mode or cannot be hurt.</summary>
    public bool IsCreativeOrGodMode(ulong connectionId)
    {
        lock (gate)
        {
            return players.TryGetByConnection(connectionId, out PlayerState? state) && (state.IsCreative || state.IsGodMode);
        }
    }

    /// <summary>Applies the singleplayer cheat lock and default game mode to everyone in this world.</summary>
    public OpStatus EnforceSingleplayerPolicy(bool allowCheats, GameMode defaultMode, GameMode? requestedMode)
    {
        lock (gate)
        {
            CreativeChange answer = access.OnChange(allowCheats, defaultMode, requestedMode);
            if (answer.Kind == CreativeChangeKind.Forbidden)
            {
                return OpStatus.Forbidden;
            }

            if (answer.Kind == CreativeChangeKind.Apply)
            {
                foreach (KeyValuePair<ulong, PlayerState> player in players)
                {
                    PlayerState state = player.Value;
                    if (access.IsGuest(player.Key))
                    {
                        state.IsGodMode = false;
                        change.ApplyLocked(state, access.OfGuest(state.IsCreativeFlying));
                        continue;
                    }

                    if (answer.EndsGodMode)
                    {
                        state.IsGodMode = false;
                    }

                    change.ApplyLocked(state, answer.StandingOf(state.IsCreativeFlying));
                }
            }

            return OpStatus.Ok;
        }
    }
}
