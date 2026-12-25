// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;

namespace Carbon.Economy.LuckyWheel;

/// <summary>
/// A wheel that exists and what so many spins of it cost: the answer of <see cref="LuckyWheelPayment.Quote"/>, from which
/// <see cref="LuckyWheelPayment.Pay"/> starts.
/// </summary>
/// <param name="Items">The item rules that hold the wheel and describe its prizes.</param>
/// <param name="Odds">The server-only weights of the wheel's wedges.</param>
/// <param name="Spins">Rolls asked for.</param>
/// <param name="TicketCost">Tickets the rolls cost together.</param>
public readonly record struct LuckyWheelQuote(ItemRules Items, LuckyWheelOddsTable Odds, byte Spins, int TicketCost);
