// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Host.Tests.Fakes;

/// <summary>One double for everything the built-in commands ask of the worlds.</summary>
public interface ICommandWorld : IWorldAdminService, IWorldSimulationLoop, IWorldSessionGateway;
