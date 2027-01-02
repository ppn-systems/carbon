// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Views;
using Carbon.Contracts.Items.Forge;
using Carbon.Items.Containers;

namespace Carbon.App.Abstractions.World.Economy;

/// <summary>Upgrading, enchanting and socketing at the anvil.</summary>
public interface IForgeSession
{
    /// <summary>
    /// Asks for at most <paramref name="attempts"/> upgrade attempts on the item in a bag slot, guarded by a protection item
    /// unless it is zero (ADR-197).
    /// </summary>
    bool TryUpgrade(ushort slotIndex, ushort protectionItemId = 0, byte attempts = 1);

    /// <summary>Asks to enchant the item in a bag slot with a scroll (ADR-052).</summary>
    bool TryEnchant(ushort slotIndex, ushort scrollItemId);

    /// <summary>Asks to take one enchant line off the item (ADR-052).</summary>
    bool TryCleanse(ushort slotIndex, ushort scrollItemId, byte lineIndex);

    /// <summary>Asks to roll one enchant line of the item again (ADR-052).</summary>
    bool TryReroll(ushort slotIndex, ushort scrollItemId, byte lineIndex);

    /// <summary>Asks to set a gem of the bag into a socket of the item (ADR-093).</summary>
    bool TrySetGem(ushort slotIndex, byte socketIndex, ushort gemSlotIndex);

    /// <summary>Asks to take the gem out of a socket (ADR-093).</summary>
    bool TryRemoveGem(ushort slotIndex, byte socketIndex);

    /// <summary>Asks to cut the rough gem in a bag slot (ADR-093).</summary>
    bool TryCutGem(ushort slotIndex);

    /// <summary>Asks to combine gems equal to the one in a bag slot (ADR-099).</summary>
    bool TryCombineGems(ushort slotIndex);

    /// <summary>Asks to combine every gem of one kind that can be, level upon level (ADR-226).</summary>
    bool TryCombineAllGems(GemKind kind);

    /// <summary>
    /// Asks for at most <paramref name="attempts"/> attempts at drilling the next socket of the item in a slot (ADR-197).
    /// </summary>
    bool TryDrill(ushort slotIndex, byte attempts);

    /// <summary>Gets what the last series of drilling did and cost.</summary>
    DrillSeriesView LastDrill { get; }

    /// <summary>Gets a number that changes with every drill reply.</summary>
    uint DrillResultSerial { get; }

    /// <summary>Gets the seconds the last upgrade result still shows.</summary>
    float FeedbackTimer { get; }

    /// <summary>Gets what the last series of upgrades did and cost.</summary>
    ForgeSeriesView LastSeries { get; }

    /// <summary>Gets what the last series did to the item, as one outcome.</summary>
    EnhancementOutcome LastOutcome { get; }

    /// <summary>Gets the level the last upgrade left.</summary>
    byte LastNewLevel { get; }

    /// <summary>Gets a number that changes with every upgrade reply.</summary>
    uint ForgeResultSerial { get; }

    /// <summary>Gets the last enchanting reply.</summary>
    EnchantOutcomeView LastEnchantResult { get; }

    /// <summary>Gets a number that changes with every enchanting reply.</summary>
    uint EnchantResultSerial { get; }
}
