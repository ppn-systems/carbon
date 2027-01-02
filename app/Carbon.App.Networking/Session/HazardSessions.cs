// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Exploration;

namespace Carbon.App.Networking.Session;

/// <summary>Hands out the sessions of the warned blows on the ground.</summary>
internal sealed record HazardSessions(ILightningSession Lightning, IChargeSession Charges) : IHazardSessions;
