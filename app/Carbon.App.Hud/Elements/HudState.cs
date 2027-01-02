// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Graphics.Batching.Common;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Connection;
using Carbon.App.Abstractions.Singleplayer.Lan;
using Carbon.App.Abstractions.World.Construction;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Abstractions.World.Social;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Chat;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Inventory;
using Carbon.App.Hud.Social.Duels;
using Carbon.App.Hud.Social.Invitations;
using Carbon.App.Hud.Status.Targeting;
using Carbon.Configuration.Modding.Assets;

namespace Carbon.App.Hud.Elements;

/// <summary>
/// What several parts of the HUD read (audit OOP-3): whether it is shown, the windows, the chat, the invitations, duel, war and
/// party, the interact prompt and the screenshot previews. What one window alone shows is on that window. The scene owns it
/// and drives it; <see cref="HudOverlay"/> only reads it. Needs no GL context.
/// </summary>
public sealed class HudState : IInventoryHud
{
    /// <summary>Gets the HUD's windows and which one is open (registered by <see cref="HudOverlay"/>).</summary>
    public WindowRegistry Windows { get; } = new();

    /// <summary>Gets or sets whether the HUD overlay is visible.</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the world played in is this machine's own (ADR-203 D5): what belongs to its
    /// owner, such as save-and-quit, cheats and the game mode, goes by this.
    /// </summary>
    public bool IsOwnWorld { get; set; }

    /// <summary>Gets or sets the door of the local world (ADR-203); closed on a server.</summary>
    public LanStatus Lan { get; set; } = LanStatus.Closed;

    /// <summary>Gets a value indicating whether others on the network may join that world now.</summary>
    public bool IsOpenToOthers => this.Lan.State != LanDoorState.Closed;

    /// <summary>
    /// Gets a value indicating whether nobody else can be in the world (ADR-203 D5): what takes a second player, such as
    /// parties, trades, duels and friends, goes by this.
    /// </summary>
    public bool IsAlone => this.IsOwnWorld && !this.IsOpenToOthers;

    /// <summary>Gets or sets whether the local world is paused (ADR-199): its countdowns stand and the screen says so.</summary>
    public bool IsWorldHeld { get; set; }

    /// <summary>
    /// Gets or sets the game mode a paused world was asked for and has not shown yet (ADR-199 D6), or
    /// <see langword="null"/> once the world's own word counts again.
    /// </summary>
    public Carbon.Contracts.Common.Sidecar.GameMode? AskedGameMode { get; set; }

    /// <summary>Gets or sets how afraid the place the hero stands in is, 0 to 1; only the underworld's look reads it.</summary>
    public float Dread { get; set; }

    /// <summary>Gets or sets a dread shown instead of <see cref="Dread"/> (screenshot tool only).</summary>
    public float? DreadPreview { get; set; }

    /// <summary>Gets or sets whether slash command cheats are currently enabled on the local singleplayer world (ADR-065).</summary>
    public bool LocalCheatsEnabled { get; set; }

    /// <summary>Gets or sets whether the world is one life, which never has cheats (ADR-202).</summary>
    public bool LocalCheatsNever { get; set; }

    /// <summary>Gets or sets whether cheats have ever been activated on the active singleplayer world (ADR-065).</summary>
    public bool LocalCheatsUsed { get; set; }

    /// <summary>Gets the active character's favourite items and pinned recipes.</summary>
    public CharacterMarks Marks { get; } = new();

    /// <summary>Gets or sets the unopened letters the envelope shows.</summary>
    public int MailUnread { get; set; }

    /// <summary>Gets the players targeted recently (ADR-059), the focused one first; at most <see cref="PlayerTargetWidget.MaxTargets"/>.</summary>
    public List<ulong> PlayerTargets { get; } = new(PlayerTargetWidget.MaxTargets);

    /// <summary>
    /// Gets or sets which player target frame icons the local player can use (bit <c>i</c> = <see cref="PlayerTargetWidget.Icons"/>[i]):
    /// Trade and Whisper always, Add friend when the focused player is not a friend, Invite when the local rank may invite
    /// and the focused player is in no guild (ADR-060).
    /// </summary>
    public int PlayerTargetActions { get; set; } = PlayerTargetWidget.TradeOnly;

    /// <summary>Gets or sets the client time of the frame being drawn (one clock read per frame for the trade and duel UI).</summary>
    public DateTimeOffset FrameTime { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Gets or sets the trade requests that wait for an answer (ADR-059).</summary>
    public IReadOnlyList<PlayerTradeInviteView> TradeInvites { get; set; } = [];

    /// <summary>Gets or sets the local player's own trade request that waits, or <see langword="null"/>.</summary>
    internal Invitation? TradeRequest { get; set; }

    /// <summary>Gets the invitation cards above the minimap.</summary>
    internal InvitationStack Invitations { get; } = new();

    /// <summary>Gets what the banner of a running duel shows.</summary>
    internal DuelBoard DuelBoard { get; } = new();

    /// <summary>Gets or sets how the last duel ended, or <see langword="null"/>.</summary>
    internal DuelEnding? DuelEnding { get; set; }

    /// <summary>Gets or sets whether the treasure tracker's Give up waits for its second click (ADR-088).</summary>
    public bool TreasureConfirmingGiveUp { get; set; }

    /// <summary>Gets or sets the duel as last heard: an invitation, a countdown or a fight, or <see langword="null"/> (ADR-084).</summary>
    public DuelView? Duel { get; set; }

    /// <summary>Gets or sets the guild war the local player's guild is in (ADR-097).</summary>
    public GuildWarView? GuildWar { get; set; }

    /// <summary>Gets or sets whether the player's rank may answer a guild war, which the war panel's buttons ask (ADR-097).</summary>
    public bool CanAnswerGuildWar { get; set; }

    /// <summary>Gets or sets the local player's party (ADR-101); null when in none.</summary>
    public PartyView? Party { get; set; }

    /// <summary>Gets or sets the party pings shown now (ADR-122).</summary>
    public IReadOnlyList<PartyPingView> Pings { get; set; } = [];

    /// <summary>Focuses <paramref name="networkId"/> in <see cref="PlayerTargets"/>, adding it (and dropping the oldest) when new.</summary>
    /// <param name="networkId">The player's network id.</param>
    public void FocusPlayerTarget(ulong networkId)
    {
        _ = this.PlayerTargets.Remove(networkId);
        this.PlayerTargets.Insert(0, networkId);
        if (this.PlayerTargets.Count > PlayerTargetWidget.MaxTargets)
        {
            this.PlayerTargets.RemoveAt(this.PlayerTargets.Count - 1);
        }
    }

    /// <summary>Moves the focus to the next player in <see cref="PlayerTargets"/> (the focused one goes last).</summary>
    public void CyclePlayerTarget()
    {
        if (this.PlayerTargets.Count > 1)
        {
            ulong focused = this.PlayerTargets[0];
            this.PlayerTargets.RemoveAt(0);
            this.PlayerTargets.Add(focused);
        }
    }

    /// <summary>Gets whether a stack hangs on the pointer in the open window.</summary>
    internal bool IsCarryingStack => this.Windows.Current?.IsCarryingStack == true;

    /// <summary>Gets or sets whether the left button is held, which draws a window button as pressed.</summary>
    public bool PointerDown { get; set; }

    /// <summary>Gets the Architect Build Palette drawer state (<c>[B]</c>, ADR-046).</summary>
    public BuildPaletteState BuildPalette { get; } = new();

    /// <summary>
    /// Gets whether the build palette is on screen: it gives way to a window, and to the chat line while the player types,
    /// so that it is never drawn under the chat.
    /// </summary>
    public bool IsBuildPaletteShown => this.BuildPalette.IsOpen && !this.Windows.HasOpen && !this.Chat.InputLine.IsTyping;

    /// <summary>Gets the answers of the hotbar and skill slots.</summary>
    internal SlotReactions Reactions { get; } = new();

    /// <summary>Lets a hotbar slot answer its key or a click.</summary>
    public void PressHotbarSlot(int slot)
    {
        if (slot < SlotReactions.HotbarSlots)
        {
            this.Reactions.Press(slot);
        }
    }

    /// <summary>
    /// Gets or sets a death shown instead of the session's (screenshot preview only, <c>CARBON_UI_PREVIEW=death</c>).
    /// Visual only: nothing is sent to the server.
    /// </summary>
    public DeathView? DeathPreview { get; set; }

    /// <summary>
    /// Gets or sets a server link state shown instead of the session's (screenshot preview only,
    /// <c>CARBON_UI_PREVIEW=offline|reconnecting|signed-out</c>).
    /// </summary>
    public SessionLinkState? LinkPreview { get; set; }

    /// <summary>Optional preview override for testing resource-pack download progress banners.</summary>
    internal ModAssetSyncProgress? ModSyncPreview { get; set; }

    /// <summary>Gets or sets the interact-key prompt to draw this frame (hidden while a window is open).</summary>
    public InteractionPrompt? InteractPrompt { get; set; }

    /// <summary>Gets or sets the box of the hero's own name plate, in window pixels; empty when there is none.</summary>
    public RectangleF HeroPlate { get; set; }

    /// <summary>Gets or sets the hint at a bed this frame, or <see langword="null"/>.</summary>
    public RestPrompt? RestPrompt { get; set; }

    /// <summary>Gets the chat panel's state (ADR-058).</summary>
    public ChatPanelState Chat { get; } = new();

    /// <summary>Gets or sets whether the local player is currently in Creative Mode (ADR-078).</summary>
    public bool IsCreativeMode { get; set; }

    /// <summary>Gets whether the keyboard types text (a field of the open window, or the chat line): movement and hotkeys are off.</summary>
    public bool IsCapturingText => this.Windows.Current?.IsCapturingText == true || this.Chat.InputLine.IsTyping;
}
