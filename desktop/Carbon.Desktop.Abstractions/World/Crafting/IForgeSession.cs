// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;

namespace Carbon.Desktop.Abstractions.World.Crafting;

/// <summary>Upgrading, enchanting and socketing at the anvil.</summary>
public interface IForgeSession
{
    /// <summary>
    /// Asks for at most <paramref name="attempts"/> upgrade attempts on the item in a bag slot, guarded by a protection item
    /// unless it is zero (ADR-197).
    /// </summary>
    bool TryUpgrade(ushort slotIndex, ushort protectionItemId = 0, byte attempts = 1);

    /// <summary>Asks for an enchanting action on the item in a bag slot (ADR-052).</summary>
    bool TryEnchant(ushort slotIndex, EnchantAction action, ushort scrollItemId, byte lineIndex);

    /// <summary>Asks for a socketing action on the item in a bag slot (ADR-093).</summary>
    bool TrySocket(SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex);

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
