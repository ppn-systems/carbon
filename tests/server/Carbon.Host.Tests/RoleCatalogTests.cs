// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Permissions;
using Carbon.Host.Lifecycle;
using Carbon.Infrastructure.Configuration;
using FluentAssertions;
using Nalix.Abstractions.Security;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>RBAC role compilation, wildcard matching, hierarchy, and runtime override tests (ADR-065).</summary>
public sealed class RoleCatalogTests
{
    [Theory]
    [InlineData(32, true)]
    [InlineData(33, false)]
    public void CompileFromJson_RoleIdLength_IsLimitedToWhatEveryDatabaseStores(int length, bool accepted)
    {
        string id = new('r', length);
        string json = $$"""
            {"schemaVersion":1,"defaultRole":"{{id}}","singleplayerCheatsRole":"{{id}}","roles":{"{{id}}":{"priority":0,"permissions":[]} } }
            """;

        Func<RoleCatalog> compile = () => RoleCatalogCompiler.CompileFromJson(json);

        if (accepted)
        {
            compile.Should().NotThrow();
        }
        else
        {
            compile.Should().Throw<InvalidDataException>().WithMessage($"*'{id}'*32*");
        }
    }

    [Fact]
    public void CreateDefault_FlattensInheritanceAndWildcardsAccurately()
    {
        RoleCatalog catalog = RoleCatalog.CreateDefault();

        catalog.DefaultRoleId.Should().Be("player");
        catalog.SingleplayerCheatsRoleId.Should().Be("owner");

        CompiledRole player = catalog.ResolveRoleOrDefault("player");
        player.Priority.Should().Be(0);
        player.TransportLevel.Should().Be(PermissionLevel.USER);
        player.HasPermission("command.help").Should().BeTrue();
        player.HasPermission("command.time.query").Should().BeTrue();
        player.HasPermission("command.tp").Should().BeFalse();
        player.HasPermission("command.ban").Should().BeFalse();

        CompiledRole eventHost = catalog.ResolveRoleOrDefault("event_host");
        eventHost.Priority.Should().Be(20);
        eventHost.HasPermission("command.help").Should().BeTrue("inherited from player");
        eventHost.HasPermission("command.time.set").Should().BeTrue("matched by command.time.*");
        eventHost.HasPermission("command.time.freeze").Should().BeTrue("matched by command.time.*");
        eventHost.HasPermission("command.weather").Should().BeTrue();
        eventHost.HasPermission("command.ban").Should().BeFalse();

        CompiledRole gm = catalog.ResolveRoleOrDefault("gm");
        gm.Priority.Should().Be(30);
        gm.TransportLevel.Should().Be(PermissionLevel.TENANT_ADMINISTRATOR);
        gm.HasPermission("command.mute").Should().BeTrue("inherited from moderator");
        gm.HasPermission("command.weather").Should().BeTrue("inherited from event_host");
        gm.HasPermission("command.tp").Should().BeTrue();
        gm.HasPermission("command.god").Should().BeTrue();
        gm.HasPermission("command.role").Should().BeFalse();

        CompiledRole owner = catalog.ResolveRoleOrDefault("owner");
        owner.Priority.Should().Be(100);
        owner.TransportLevel.Should().Be(PermissionLevel.OWNER);
        owner.HasPermission("command.stop").Should().BeTrue("wildcard * grants everything");
        owner.HasPermission("future.custom.node").Should().BeTrue();
    }

    [Fact]
    public void Parse_CyclicInheritanceOrMissingParent_ThrowsInvalidDataException()
    {
        const string cyclic = """
            {
              "schemaVersion": 1,
              "defaultRole": "a",
              "singleplayerCheatsRole": "a",
              "roles": {
                "a": { "priority": 1, "inherits": ["b"], "permissions": [] },
                "b": { "priority": 2, "inherits": ["a"], "permissions": [] }
              }
            }
            """;

        Action actCycle = static () => RoleCatalog.Parse(cyclic);
        actCycle.Should().Throw<InvalidDataException>();

        const string missingParent = """
            {
              "schemaVersion": 1,
              "defaultRole": "a",
              "singleplayerCheatsRole": "a",
              "roles": {
                "a": { "priority": 1, "inherits": ["ghost"], "permissions": [] }
              }
            }
            """;

        Action actMissing = static () => RoleCatalog.Parse(missingParent);
        actMissing.Should().Throw<InvalidDataException>();

        const string badSchema = """
            {
              "schemaVersion": 2,
              "defaultRole": "a",
              "singleplayerCheatsRole": "a",
              "roles": {
                "a": { "priority": 1, "inherits": [], "permissions": [] }
              }
            }
            """;

        Action actSchema = static () => RoleCatalog.Parse(badSchema);
        actSchema.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void ConnectionRoleTracker_SingleplayerCheatsAndOwnerAccounts_RespectSecurityBoundaries()
    {
        RoleCatalog catalog = RoleCatalog.CreateDefault();
        RoleCommandAuthorization auth = new(catalog);
        Guid accountId = Guid.NewGuid();

        ConnectionRoleTracker dedicatedTracker = new(
            auth,
            singleplayerAllowCheats: false,
            ownerAccountsCsv: "founder, coowner");

        CompiledRole founder = dedicatedTracker.RegisterSession(10UL, accountId, "Founder", "player");
        founder.Id.Should().Be("owner");
        CompiledRole normal = dedicatedTracker.RegisterSession(11UL, Guid.NewGuid(), "Alice", "player");
        normal.Id.Should().Be("player");

        List<ulong> affected = [];
        dedicatedTracker.UpdateRoleForAccount(normal.Priority == 0 ? Guid.Empty : accountId, "gm", affected);
        affected.Should().BeEmpty("mismatched account id updates zero sessions");

        ConnectionRoleTracker cheatsTracker = new(auth, singleplayerAllowCheats: true);
        CompiledRole localRole = cheatsTracker.RegisterSession(1UL, Guid.NewGuid(), "local", "player");
        localRole.Id.Should().Be("owner");
    }

    [Fact]
    public void HostRuntimeOptions_SingleplayerAllowCheats_IgnoredWhenNotSingleplayer()
    {
        HostRuntimeOptions dedicated = HostRuntimeOptions.FromEnvironment(name => name switch
        {
            "CARBON_SINGLEPLAYER_ALLOW_CHEATS" => "1",
            "CARBON_OWNER_ACCOUNTS" => "alice, bob",
            _ => null,
        });

        dedicated.Singleplayer.Should().BeFalse();
        dedicated.SingleplayerAllowCheats.Should().BeFalse("multiplayer hosts must never honor CARBON_SINGLEPLAYER_ALLOW_CHEATS");
        dedicated.OwnerAccounts.Should().Be("alice, bob");

        HostRuntimeOptions dedicatedCli = HostRuntimeOptions.FromEnvironment(_ => null);
        dedicatedCli.ApplyCommandLineArgs(["--allow-cheats"]);
        dedicatedCli.SingleplayerAllowCheats.Should().BeFalse("--allow-cheats requires --singleplayer");

        HostRuntimeOptions singleplayer = HostRuntimeOptions.FromEnvironment(name => name switch
        {
            "CARBON_SINGLEPLAYER" => "1",
            "CARBON_SINGLEPLAYER_SECRET" => "0123456789abcdef",
            "CARBON_SINGLEPLAYER_ALLOW_CHEATS" => "1",
            _ => null,
        });

        singleplayer.Singleplayer.Should().BeTrue();
        singleplayer.SingleplayerAllowCheats.Should().BeTrue();
    }

    [Fact]
    public void ConnectionRoleTracker_SetSingleplayerAllowCheats_TogglesLiveSessionRole()
    {
        RoleCatalog catalog = RoleCatalog.CreateDefault();
        RoleCommandAuthorization auth = new(catalog);
        ConnectionRoleTracker tracker = new(auth, singleplayerAllowCheats: false);

        CompiledRole initial = tracker.RegisterSession(1UL, Guid.NewGuid(), "local", "player");
        initial.Id.Should().Be("player");

        List<ulong> affected = [];
        int updated = tracker.SetSingleplayerAllowCheats(true, affected);
        updated.Should().Be(1);
        affected.Should().Equal(1UL);
        tracker.ResolveConnectionRole(1UL).Id.Should().Be("owner");
        tracker.TryGetCaller(1UL, "local", out CommandCaller? boostedCaller).Should().BeTrue();
        boostedCaller!.Role.Id.Should().Be("owner");

        affected.Clear();
        _ = tracker.SetSingleplayerAllowCheats(false, affected);
        affected.Should().Equal(1UL);
        tracker.ResolveConnectionRole(1UL).Id.Should().Be("player");
        tracker.TryGetCaller(1UL, "local", out CommandCaller? normalCaller).Should().BeTrue();
        normalCaller!.Role.Id.Should().Be("player");
    }

    [Fact]
    public async Task ParentProcessWatchdog_InvokesControlLineCallbackBeforeEof()
    {
        using CancellationTokenSource cts = new();
        List<string> received = [];
        using StringReader reader = new("CHEATS 1\nCHEATS 0\n");

        using ParentProcessWatchdog watchdog = new(
            parentPid: null,
            stdinReader: reader,
            isProcessAlive: null,
            cts,
            onControlLine: received.Add);

        DateTime deadline = DateTime.UtcNow.AddSeconds(2);
        while (!cts.IsCancellationRequested && DateTime.UtcNow < deadline)
        {
            await Task.Delay(15).ConfigureAwait(true);
        }

        cts.IsCancellationRequested.Should().BeTrue("EOF on stdin must still cancel host shutdown");
        received.Should().Equal("CHEATS 1", "CHEATS 0");
    }

    [Fact]
    public void CommandCaller_CanActOnAndCanAssign_RespectsPriorityAndConsoleBypass()
    {
        RoleCatalog catalog = RoleCatalog.CreateDefault();
        CompiledRole player = catalog.ResolveRoleOrDefault("player");
        CompiledRole mod = catalog.ResolveRoleOrDefault("moderator");
        CompiledRole gm = catalog.ResolveRoleOrDefault("gm");
        CompiledRole owner = catalog.ResolveRoleOrDefault("owner");

        CommandCaller modCaller = new(1UL, Guid.NewGuid(), "Mod", mod, isConsole: false);
        CommandCaller consoleCaller = new(0UL, Guid.Empty, "CONSOLE", player, isConsole: true);

        modCaller.CanActOn(player).Should().BeTrue();
        modCaller.CanActOn(mod).Should().BeFalse("same priority peer must be protected");
        modCaller.CanActOn(gm).Should().BeFalse("higher priority target must be protected");

        modCaller.CanAssign(player).Should().BeTrue();
        modCaller.CanAssign(mod).Should().BeTrue("caller can assign up to its own priority");
        modCaller.CanAssign(gm).Should().BeFalse();
        modCaller.CanAssign(owner).Should().BeFalse();

        consoleCaller.CanActOn(owner).Should().BeTrue("console caller bypasses peer hierarchy");
        consoleCaller.CanAssign(owner).Should().BeTrue("console caller can assign any role");
    }
}
