// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;

namespace Carbon.Desktop.Abstractions.Configuration.Launch;

/// <summary>What the client does by itself, for a picture or a measurement.</summary>
public sealed record AutomationOptions
{
    /// <summary>Gets the count of sequential animation frames to capture after frame 20.</summary>
    public int CaptureFrames { get; init; }

    /// <summary>Gets a value indicating whether the runner closes automatically after capture.</summary>
    public bool AutoExit { get; init; }

    /// <summary>
    /// Gets how many in-world frames to sample for the frame-stats log (<c>CARBON_FRAME_STATS=n</c>, 0 = off).
    /// When set, <see cref="AutoExit"/> also waits for these frames.
    /// </summary>
    public int FrameStatsFrames { get; init; }

    /// <summary>
    /// Gets a value indicating whether the scene opens the nearest trader's window once in the world
    /// (<c>CARBON_OPEN_TRADER=1</c>; screenshot tool). The capture waits for the trader's stock to arrive.
    /// </summary>
    public bool OpenTrader { get; init; }

    /// <summary>
    /// Gets a value indicating whether the open trader window stages a sample basket and cart for screenshot
    /// review (<c>CARBON_TRADE_PREVIEW=basket</c>, ADR-025 D18). Visual only: nothing is sent to the server.
    /// </summary>
    public bool TradePreview { get; init; }

    /// <summary>
    /// Gets a value indicating whether the nearest furnace's window opens once the world is ready (<c>CARBON_OPEN_FURNACE=1</c>;
    /// screenshot tool, ADR-053). The capture waits for the furnace state to arrive.
    /// </summary>
    public bool OpenFurnace { get; init; }

    /// <summary>
    /// Gets the venue at which the scene opens the repair window once in the world (ADR-028;
    /// <c>CARBON_OPEN_REPAIR=blacksmith|station</c>; screenshot tool), or <see cref="RepairVenue.None"/>.
    /// </summary>
    public RepairVenue OpenRepair { get; init; }

    /// <summary>
    /// Gets the repair animation to show for screenshot review (<c>CARBON_REPAIR_PREVIEW</c>, e.g.
    /// <c>success:0.4</c>): <c>work</c> or <c>success</c>, with an optional frozen time in seconds. Visual only; nothing is
    /// sent to the server.
    /// </summary>
    public string? RepairPreview { get; init; }

    /// <summary>
    /// Gets the forge animation to show for screenshot review (<c>CARBON_FORGE_PREVIEW</c>, e.g.
    /// <c>success:0.35</c>): <c>charge</c>, <c>success</c>, <c>nochange</c>, <c>downgrade</c> or <c>destroyed</c>, with an
    /// optional frozen time in seconds. It opens the forge window and plays the effect locally; nothing is sent to the
    /// server, which alone rolls real outcomes (ADR-024).
    /// </summary>
    public string? ForgePreview { get; init; }

    /// <summary>
    /// Gets the attempts of a series the screenshot tool presses on the open forge window (<c>CARBON_FORGE_SERIES</c>);
    /// 0 presses none.
    /// </summary>
    public byte ForgeSeries { get; init; }

    /// <summary>
    /// Gets whether the button is pressed once only (<c>CARBON_FORGE_SERIES_ASK</c>), so a series that could break the
    /// piece stays unsent.
    /// </summary>
    public bool ForgeSeriesAsk { get; init; }

    /// <summary>
    /// Gets the attempts at drilling the screenshot tool presses on the open gem tab (<c>CARBON_FORGE_DRILL</c>): 0 only
    /// picks the next socket to drill, null does nothing.
    /// </summary>
    public int? ForgeDrill { get; init; }

    /// <summary>
    /// Gets how many frames after that press the capture is taken (<c>CARBON_FORGE_DRILL_FRAMES</c>), to catch the effect
    /// midway; 0 waits for it to end.
    /// </summary>
    public int ForgeDrillFrames { get; init; }

    /// <summary>
    /// Gets the Enchanting panel screenshot driver (<c>CARBON_ENCHANT_PREVIEW=&lt;count&gt;[:tooltip]</c>, ADR-052):
    /// opens the forge on its Enchant tab and sends <c>count</c> real Minor-scroll enchants for the selected item (the
    /// server validates and rolls each), then with <c>:tooltip</c> hovers the item in the inventory.
    /// </summary>
    public string? EnchantPreview { get; init; }

    /// <summary>
    /// Gets an optional UI state the screenshot tool opens on start (<c>CARBON_UI_PREVIEW</c>):
    /// <c>inventory</c>, or <c>inventory-tooltip:N</c>, <c>inventory-split:N</c>, <c>inventory-destroy:N</c> for slot
    /// <c>N</c>, <c>death</c> (the ADR-031 death screen), <c>paused</c> (a local world's paused screen, ADR-199), or <c>chat</c> / <c>chat-idle</c> (sample chat lines with the
    /// input line open, or the panel faded; ADR-058). Purely visual; nothing is sent to the server.
    /// </summary>
    public string? UiPreview { get; init; }

    /// <summary>
    /// Gets a HUD window to open before the automatic capture (<c>CARBON_CAPTURE_MODAL=settings|controls|inventory|character|skills|crafting|map</c>;
    /// used by the screenshot tool to review localized UI, ADR-023 D8). Empty when unset.
    /// </summary>
    public string CaptureModal { get; init; } = string.Empty;

    /// <summary>Gets whether the run drives itself: it has no player a pause would be for.</summary>
    public bool DrivesItself =>
        this.CaptureFrames > 0 || this.AutoExit || this.AutoWalk.HasValue || this.AutoAttackSeconds > 0f || this.CaptureModal.Length > 0;

    /// <summary>
    /// Gets how the client drives player-to-player trade by itself for screenshots (ADR-059; <c>CARBON_PLAYER_TRADE</c>):
    /// <c>target</c> targets the nearest player and leaves requests on screen, <c>invite</c> does the same and waits for one,
    /// <c>request</c> also asks them to trade,
    /// <c>accept</c> accepts requests; once a trade opens, <c>request</c> and <c>accept</c> offer their first bag stacks and
    /// some gold and lock. Every step is a real request the server checks. <see langword="null"/> when unset.
    /// </summary>
    public string? PlayerTradeAuto { get; init; }

    /// <summary>
    /// Gets how the client drives mail by itself for screenshots (ADR-110; <c>CARBON_MAIL</c>): <c>send</c> mails the nearest
    /// player a letter, <c>inbox</c> opens the first letter received, <c>claim</c> also claims it, <c>write</c> fills in a new
    /// letter to the nearest player. Every step is a real request. <see langword="null"/> when unset.
    /// </summary>
    public string? MailAuto { get; init; }

    /// <summary>
    /// Gets how the client drives a duel by itself for screenshots (ADR-084; <c>CARBON_DUEL</c>): <c>invite</c> challenges
    /// the nearest player, <c>invited</c> waits with their challenge on screen, <c>accept</c> accepts it and waits for the
    /// fight, <c>forfeit</c> accepts, fights a moment, gives up and waits for the result. Every step is a real request the
    /// server checks. <see langword="null"/> when unset.
    /// </summary>
    public string? DuelAuto { get; init; }

    /// <summary>
    /// Gets how the client drives a guild war by itself for screenshots (ADR-097; <c>CARBON_WAR</c>):
    /// <c>challenge:tag</c> challenges that guild, <c>accept</c> accepts a challenge; both sign up when asked, as does
    /// <c>signup</c>. Every step is a real request the server checks. <see langword="null"/> when unset.
    /// </summary>
    public string? GuildWarAuto { get; init; }

    /// <summary>
    /// Gets the war phase a screenshot waits for (<c>CARBON_WAR_SHOT</c>): <c>challenge</c>, <c>fight</c> or <c>result</c>.
    /// </summary>
    public string? GuildWarCapture { get; init; }

    /// <summary>Gets the screenshot automation of parties (<c>CARBON_PARTY=invite:Name|accept</c>).</summary>
    public string? PartyAuto { get; init; }

    /// <summary>
    /// Gets what a capture waits for (<c>CARBON_PARTY_SHOT</c>): <c>invite</c> for an unanswered offer, any other value
    /// for the party to form; <see langword="null"/> does not wait.
    /// </summary>
    public string? PartyCapture { get; init; }

    /// <summary>Gets the screenshot automation of rifts (<c>CARBON_RIFT=open|agree|look</c>).</summary>
    public string? RiftAuto { get; init; }

    /// <summary>
    /// Gets what a capture waits for (<c>CARBON_RIFT_SHOT=keeper|offer|room|boss|farewell|result</c>); <see langword="null"/> does not wait.
    /// </summary>
    public string? RiftCapture { get; init; }

    /// <summary>
    /// Gets an optional constant walk direction applied instead of keyboard movement
    /// (<c>CARBON_AUTO_WALK=x,y</c>; used by the screenshot tool to capture actors in motion).
    /// </summary>
    public (float X, float Y)? AutoWalk { get; init; }

    /// <summary>
    /// Gets how long the automatic walk lasts, the third value of <c>CARBON_AUTO_WALK=x,y,seconds</c>: the hero then
    /// stands, so that a capture sees what follows a walk.
    /// </summary>
    public float AutoWalkSeconds { get; init; } = float.PositiveInfinity;

    /// <summary>
    /// Gets the seconds between automatic primary-action swings at the nearest monster (<c>CARBON_AUTO_ATTACK=s</c>,
    /// 0 = off; used by the screenshot tool to measure and capture combat).
    /// </summary>
    public float AutoAttackSeconds { get; init; }

    /// <summary>Gets whether the hero asks once to rest (<c>CARBON_AUTO_REST=1</c>; used by the screenshot tool).</summary>
    public bool AutoRest { get; init; }
}
