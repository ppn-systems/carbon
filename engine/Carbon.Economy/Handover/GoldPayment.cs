// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Currency;

namespace Carbon.Economy.Handover;

/// <summary>Gold that leaves a purse, as one line of its ledger.</summary>
/// <param name="Amount">How much.</param>
/// <param name="Reason">Why.</param>
/// <param name="CounterpartyId">Whom it is for; 0 for nobody.</param>
public readonly record struct GoldPayment(long Amount, CurrencyReason Reason, ulong CounterpartyId = 0UL);
