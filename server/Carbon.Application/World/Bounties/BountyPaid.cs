// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Bounties;

/// <summary>Everything one claim paid (ADR-224): what is zero was not paid.</summary>
internal readonly record struct BountyPaid(int Gold, int Diamonds, int Tickets, int TrainingMinutes, bool TrainingDone);
