// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Social.Parties;

/// <summary>Reads an online player's condition from whichever world holds it; false when in no world.</summary>
public delegate bool PartyVitalsReader(ulong connectionId, out PartyVitalsSnapshot vitals);
