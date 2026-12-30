// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.Identity.Guests;

/// <summary>Whom shutting a world lets go.</summary>
/// <param name="Seats">The guests who are connected now.</param>
/// <param name="Visitors">Every account that came in while the door was open, those who lost their line among them.</param>
public sealed record GuestDeparture(IReadOnlyList<GuestSeat> Seats, IReadOnlyList<Guid> Visitors);
