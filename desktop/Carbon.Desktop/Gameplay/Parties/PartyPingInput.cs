// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Parties;

/// <summary>Which kind of ping a click asks for (ADR-122): plain is go, Shift is danger, Ctrl is loot.</summary>
internal static class PartyPingInput
{
    /// <summary>Gets the kind the held keys ask for.</summary>
    public static PartyPingKind KindOf(in DesktopInputFrame input) =>
        input.ShiftHeld ? PartyPingKind.Danger
        : input.CtrlHeld ? PartyPingKind.Loot
        : PartyPingKind.Go;
}
