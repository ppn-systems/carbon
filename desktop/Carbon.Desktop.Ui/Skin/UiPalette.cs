// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// Restrained dark-slate RPG UI palette eliminating high-saturation color clutter across HUD and modals.
/// </summary>
public static class UiPalette
{
    /// <summary>Primary modal backdrop fill.</summary>
    public static readonly ColorRgba WindowFill = new(13, 16, 23, 246);

    /// <summary>Secondary inner card fill.</summary>
    public static readonly ColorRgba CardFill = new(18, 22, 31, 238);

    /// <summary>Resting inventory/hotbar socket fill.</summary>
    public static readonly ColorRgba SlotFill = new(11, 14, 21, 242);

    /// <summary>Hovered inventory/hotbar socket fill.</summary>
    public static readonly ColorRgba SlotHoverFill = new(27, 34, 48, 248);

    /// <summary>Selected socket or active tab fill.</summary>
    public static readonly ColorRgba SlotSelectedFill = new(34, 42, 58, 250);

    /// <summary>Restrained steel outer frame border.</summary>
    public static readonly ColorRgba BorderOuter = new(104, 106, 112, 235);

    /// <summary>Subtle muted divider and slot border.</summary>
    public static readonly ColorRgba BorderSubtle = new(62, 60, 62, 220);

    /// <summary>Warm muted brass accent used sparingly on active focus/selection.</summary>
    public static readonly ColorRgba BorderActive = new(190, 156, 98, 255);

    /// <summary>Primary crisp off-white UI text.</summary>
    public static readonly ColorRgba TextPrimary = new(236, 240, 245, 255);

    /// <summary>Secondary muted slate UI text.</summary>
    public static readonly ColorRgba TextMuted = new(152, 163, 180, 255);

    /// <summary>Warm muted brass text accent.</summary>
    public static readonly ColorRgba TextWarm = new(224, 202, 152, 255);

    /// <summary>Dark outline stroke color for crisp bitmap text.</summary>
    public static readonly ColorRgba TextOutline = new(8, 10, 14, 255);

    /// <summary>Health bar fill.</summary>
    public static readonly ColorRgba HpFill = new(160, 32, 44, 255);

    /// <summary>Mana bar fill.</summary>
    public static readonly ColorRgba MpFill = new(52, 108, 194, 255);

    /// <summary>Stamina bar fill.</summary>
    public static readonly ColorRgba StaminaFill = new(58, 152, 104, 255);

    /// <summary>Hunger (food) bar fill while fed.</summary>
    public static readonly ColorRgba HungerFill = new(206, 138, 56, 255);

    /// <summary>Hunger bar fill while hungry or worse.</summary>
    public static readonly ColorRgba HungerWarnFill = new(222, 88, 40, 255);

    /// <summary>Rest bar fill while rested or tired.</summary>
    public static readonly ColorRgba RestFill = new(112, 104, 204, 255);

    /// <summary>Rest bar fill while very tired or exhausted.</summary>
    public static readonly ColorRgba RestWarnFill = new(168, 72, 160, 255);

    /// <summary>Stamina bar fill while exhausted (ADR-033).</summary>
    public static readonly ColorRgba StaminaExhaustedFill = new(150, 128, 70, 255);

    /// <summary>Stamina bar overlay that flashes when an action is refused for lack of stamina (ADR-033).</summary>
    public static readonly ColorRgba StaminaRefusedFlash = new(236, 72, 60, 255);

    /// <summary>Hunger bar fill while food poisoned.</summary>
    public static readonly ColorRgba PoisonFill = new(128, 160, 52, 255);

    /// <summary>Durability bar fill at or below the low warning share (ADR-035).</summary>
    public static readonly ColorRgba DurabilityLowFill = new(234, 179, 8, 255);

    /// <summary>Warm XP bar fill.</summary>
    public static readonly ColorRgba XpFill = new(198, 168, 104, 255);

    /// <summary>Muted crimson fill for close/danger buttons.</summary>
    public static readonly ColorRgba DangerFill = new(126, 36, 42, 238);

    /// <summary>Hovered muted crimson fill for close/danger buttons.</summary>
    public static readonly ColorRgba DangerHoverFill = new(158, 46, 52, 245);

    /// <summary>Muted crimson border for close/danger buttons.</summary>
    public static readonly ColorRgba DangerBorder = new(188, 76, 82, 240);

    /// <summary>Muted forest fill for confirm/positive buttons.</summary>
    public static readonly ColorRgba ConfirmFill = new(34, 96, 68, 240);

    /// <summary>Hovered muted forest fill for confirm/positive buttons.</summary>
    public static readonly ColorRgba ConfirmHoverFill = new(44, 114, 82, 245);

    /// <summary>Muted forest border for confirm/positive buttons.</summary>
    public static readonly ColorRgba ConfirmBorder = new(96, 168, 128, 245);

    /// <summary>Dark recessed track behind meter fills.</summary>
    public static readonly ColorRgba BarTrack = new(6, 8, 12, 235);

    /// <summary>Near-black rim drawn one unit outside meters so they read on bright ground.</summary>
    public static readonly ColorRgba BarRim = new(8, 10, 14, 245);

    /// <summary>Soft top highlight laid over meter fills.</summary>
    public static readonly ColorRgba BarHighlight = new(255, 255, 255, 56);

    /// <summary>Soft bottom shade laid over meter fills.</summary>
    public static readonly ColorRgba BarShade = new(0, 0, 0, 64);

    /// <summary>Progress strip drawn over a meter (meal progress while eating).</summary>
    public static readonly ColorRgba ProgressOverlay = new(255, 255, 255, 200);

    /// <summary>Cool glow on the rest meter while sitting or sleeping.</summary>
    public static readonly ColorRgba RestModeGlow = new(200, 220, 255, 170);

    /// <summary>Warm wash over the upper half of the selected hotbar slot.</summary>
    public static readonly ColorRgba SelectedSlotWash = new(212, 186, 130, 22);

    /// <summary>Faint lower bevel line of an empty socket.</summary>
    public static readonly ColorRgba SocketBevelLight = new(150, 164, 186, 40);

    /// <summary>Silhouette of an empty equipment socket (helmet, chest, legs, boots).</summary>
    public static readonly ColorRgba SocketSilhouette = new(100, 112, 132, 150);

    /// <summary>Muted slot key hint (hotbar 1..9).</summary>
    public static readonly ColorRgba KeyHintText = new(176, 186, 202, 210);

    /// <summary>Mana cost text on skill slots.</summary>
    public static readonly ColorRgba ManaText = new(125, 211, 252, 235);

    /// <summary>Diamond (premium currency) text accent.</summary>
    public static readonly ColorRgba DiamondText = new(103, 232, 249, 255);

    /// <summary>Warning text that something cannot be afforded or done.</summary>
    public static readonly ColorRgba DangerText = new(240, 82, 82, 255);

    /// <summary>Text of a disabled button or entry.</summary>
    public static readonly ColorRgba TextDisabled = new(152, 163, 180, 128);

    /// <summary>Unread-count pill behind chat tab badges.</summary>
    public static readonly ColorRgba BadgeFill = new(150, 40, 46, 240);

    /// <summary>Text of a notice that something good happened (pickups, successful crafts).</summary>
    public static readonly ColorRgba SuccessText = new(168, 226, 186, 255);

    /// <summary>Floating damage number dealt or taken.</summary>
    public static readonly ColorRgba CombatDamage = new(248, 113, 113, 255);

    /// <summary>Floating critical-hit number.</summary>
    public static readonly ColorRgba CombatCritical = new(250, 204, 21, 255);

    /// <summary>Floating heal or gain number (pickups, healing).</summary>
    public static readonly ColorRgba CombatHeal = new(74, 222, 128, 255);

    /// <summary>Floating word label that is not a heal (SLAIN!, Blocked).</summary>
    public static readonly ColorRgba CombatLabel = new(251, 146, 60, 255);

    /// <summary>Floating experience gain.</summary>
    public static readonly ColorRgba CombatXp = new(192, 132, 252, 255);

    /// <summary>Name of a plain item lying on the ground.</summary>
    public static readonly ColorRgba LootName = new(253, 224, 71, 255);

    /// <summary>Name of an enhanced item lying on the ground.</summary>
    public static readonly ColorRgba LootEnhancedName = new(34, 211, 238, 255);

    /// <summary>Gold amounts and coin accents.</summary>
    public static readonly ColorRgba GoldText = new(250, 204, 21, 255);

    /// <summary>Dim over a skill slot while its own cooldown runs.</summary>
    public static readonly ColorRgba CooldownDim = new(8, 10, 16, 145);

    /// <summary>The cooldown veil that drains from the top of a skill slot.</summary>
    public static readonly ColorRgba CooldownVeil = new(12, 16, 26, 185);

    /// <summary>The hand at the leading edge of a cooldown veil.</summary>
    public static readonly ColorRgba CooldownHand = new(125, 211, 252, 255);

    /// <summary>The shared cast-lock (GCD) veil over the other skill slots.</summary>
    public static readonly ColorRgba CastLockVeil = new(56, 189, 248, 55);

    /// <summary>Dim over a skill slot that cannot be cast (cast lock, mana or stamina).</summary>
    public static readonly ColorRgba UnreadyDim = new(10, 12, 22, 128);

    // Direction B, "Kính đêm" (docs/art/hud-ui.md): flat night glass, one ember accent.

    /// <summary>Dim over the world behind a window.</summary>
    public static readonly ColorRgba Scrim = new(4, 6, 12, 138);

    /// <summary>Flat night-glass fill of a window or dialog.</summary>
    public static readonly ColorRgba GlassWindow = new(11, 15, 24, 244);

    /// <summary>Faint fill of a card; cards have no outline, only a lit top edge.</summary>
    public static readonly ColorRgba GlassCard = new(255, 255, 255, 12);

    /// <summary>Fill of a slot or list row.</summary>
    public static readonly ColorRgba GlassCell = new(255, 255, 255, 18);

    /// <summary>Fill of a hovered slot or list row.</summary>
    public static readonly ColorRgba GlassCellHover = new(52, 62, 84, 255);

    /// <summary>Header band of a window.</summary>
    public static readonly ColorRgba HeaderBand = new(26, 34, 51, 255);

    /// <summary>One-unit shade under the header band.</summary>
    public static readonly ColorRgba HeaderShade = new(0, 0, 0, 120);

    /// <summary>Lit upper half of the ember line.</summary>
    public static readonly ColorRgba EmberLight = new(242, 154, 85, 255);

    /// <summary>Shaded lower half of the ember line.</summary>
    public static readonly ColorRgba EmberDark = new(168, 86, 38, 255);

    /// <summary>Lit top edge of a card.</summary>
    public static readonly ColorRgba CardLight = new(255, 255, 255, 22);

    /// <summary>Lit top edge of a button.</summary>
    public static readonly ColorRgba ButtonLight = new(255, 255, 255, 40);

    /// <summary>Shaded bottom lip of a button.</summary>
    public static readonly ColorRgba ButtonLip = new(0, 0, 0, 90);

    /// <summary>Brackets around a hovered slot.</summary>
    public static readonly ColorRgba HoverBracket = new(250, 214, 122, 255);

    /// <summary>One-unit divider and window edge.</summary>
    public static readonly ColorRgba Hairline = new(255, 255, 255, 30);

    /// <summary>Faint outline of an empty slot, so that empty slots can be counted.</summary>
    public static readonly ColorRgba SlotOutline = new(255, 255, 255, 40);

    /// <summary>Ember accent: the line on top of a window and the selection bar.</summary>
    public static readonly ColorRgba Ember = new(214, 122, 62, 255);

    /// <summary>The night glass of a plate over the living world: HUD cards and the glass under a translucent menu button.</summary>
    public static readonly ColorRgba PlateGlass = new(11, 15, 24, 214);

    /// <summary>Secondary button.</summary>
    public static readonly ColorRgba ButtonFill = new(255, 255, 255, 26);

    /// <summary>Hovered secondary button.</summary>
    public static readonly ColorRgba ButtonHoverFill = new(52, 62, 84, 255);

    /// <summary>Held secondary button.</summary>
    public static readonly ColorRgba ButtonPressedFill = new(28, 34, 48, 255);

    /// <summary>Flat grey of a button that cannot be used.</summary>
    public static readonly ColorRgba ButtonDisabledFill = new(128, 128, 128, 28);

    /// <summary>Primary button.</summary>
    public static readonly ColorRgba PrimaryFill = new(168, 86, 38, 255);

    /// <summary>Hovered primary button.</summary>
    public static readonly ColorRgba PrimaryHoverFill = new(196, 108, 52, 255);

    /// <summary>Held primary button.</summary>
    public static readonly ColorRgba PrimaryPressedFill = new(130, 66, 30, 255);

    /// <summary>Held danger button.</summary>
    public static readonly ColorRgba DangerPressedFill = new(96, 26, 32, 255);

    /// <summary>Empty track behind a gauge or scrollbar in a window.</summary>
    public static readonly ColorRgba GaugeTrack = new(255, 255, 255, 24);

    /// <summary>Stock left in a trader's row.</summary>
    public static readonly ColorRgba GaugeFill = new(74, 160, 112, 235);

    /// <summary>Something staged in a basket or an offer.</summary>
    public static readonly ColorRgba ReservedMark = new(96, 190, 250, 255);

    /// <summary>Veil over a bag cell that cannot be used here.</summary>
    public static readonly ColorRgba CellVeil = new(6, 8, 14, 150);

    /// <summary>Gets the nameplate/frame tint and localization badge key for a monster rank (ADR-048).</summary>
    public static (ColorRgba Accent, string TitleKey) ResolveMonsterRankAppearance(MonsterRank rank) => rank switch
    {
        MonsterRank.Veteran => (new ColorRgba(125, 211, 252, 255), "monster.rank.veteran"),
        MonsterRank.Elite => (new ColorRgba(250, 204, 21, 255), "monster.rank.elite"),
        MonsterRank.Champion => (new ColorRgba(192, 132, 252, 255), "monster.rank.champion"),
        MonsterRank.Mythic => (new ColorRgba(244, 63, 94, 255), "monster.rank.mythic"),
        MonsterRank.Boss => (new ColorRgba(251, 146, 60, 255), "monster.rank.boss"),
        MonsterRank.Normal or _ => (new ColorRgba(254, 215, 215, 255), string.Empty),
    };
}
