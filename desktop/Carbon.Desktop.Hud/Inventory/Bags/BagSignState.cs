// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Inventory.Bags;

/// <summary>What a sign of the title row is like now.</summary>
/// <param name="Enabled">Whether pressing it does its work.</param>
/// <param name="Lit">Whether something waits behind it: Potential to spend, or a skill in training.</param>
internal readonly record struct BagSignState(bool Enabled, bool Lit);
