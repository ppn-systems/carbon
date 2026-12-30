// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.AI.Components;
using Carbon.AI.Steering;

namespace Carbon.AI.States;

/// <summary>What an actor does in one <see cref="AiState"/> on one tick.</summary>
internal interface IAiState
{
    void Step(in AiStepContext context, ref AiBrainComponent brain);
}
