// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Tracking;

/// <summary>The open window and the answers the hero was given. A serial that changes is something new.</summary>
/// <param name="Open">Whether a window is open.</param>
/// <param name="Trader">Whether the open window is the trader's.</param>
/// <param name="WindowSerial">Changes of the open window.</param>
/// <param name="PingSerial">Party pings received (ADR-122).</param>
/// <param name="EnchantSerial">Enchant results.</param>
/// <param name="Enchanted">Whether the latest enchant succeeded.</param>
/// <param name="RepairSerial">Repair results.</param>
/// <param name="Repaired">Whether the latest repair succeeded.</param>
public readonly record struct WindowResults(
    bool Open,
    bool Trader,
    uint WindowSerial,
    uint PingSerial,
    uint EnchantSerial,
    bool Enchanted,
    uint RepairSerial,
    bool Repaired);
