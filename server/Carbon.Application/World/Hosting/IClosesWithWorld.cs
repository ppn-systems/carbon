// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Hosting;

/// <summary>
/// What a stopping world closes, so that no caller is left waiting (ADR-017 D4). Every part is told both phases; one has
/// nothing to do in a phase that does not apply to it.
/// </summary>
internal interface IClosesWithWorld
{
    /// <summary>Fails what is queued and waiting. Called first, outside the world lock.</summary>
    void FailPending();

    /// <summary>Finishes and closes what needs the world. Called after every <see cref="FailPending"/>, under the world lock.</summary>
    void CloseLocked();
}
