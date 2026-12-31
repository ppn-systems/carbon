// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Identity.Guests;
using Carbon.Application.Permissions;
using Carbon.Host.Lifecycle.Shutdown;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Security;
using Nalix.Rbac.Roles;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>RBAC role compilation, wildcard/deny matching, hierarchy, and runtime override tests (ADR-065, ADR-219).</summary>
public sealed class RoleCatalogTests
{
    [Fact]
    public void CreateDefault_FlattensInheritanceAndWildcardsAccurately()
    {
        RbacCatalog catalog = CarbonRoles.CreateDefault();

        catalog.DefaultRoleSlug().Should().Be("player");

        CompiledRole player = catalog.ResolveOrDefault("player");
        player.Priority.Should().Be(0);
        player.Level.Should().Be(PermissionLevel.USER);
        player.HasGrant("command.help").Should().BeTrue();
        player.HasGrant("command.time.query").Should().BeTrue();
        player.HasGrant("command.tp").Should().BeFalse();
        player.HasGrant("command.ban").Should().BeFalse();

        CompiledRole eventHost = catalog.ResolveOrDefault("event_host");
        eventHost.Priority.Should().Be(20);
        eventHost.HasGrant("command.help").Should().BeTrue("inherited from player");
        eventHost.HasGrant("command.time.set").Should().BeTrue("matched by command.time.*");
        eventHost.HasGrant("command.time.freeze").Should().BeTrue("matched by command.time.*");
        eventHost.HasGrant("command.weather").Should().BeTrue();
        eventHost.HasGrant("command.ban").Should().BeFalse();

        CompiledRole gm = catalog.ResolveOrDefault("gm");
        gm.Priority.Should().Be(30);
        gm.Level.Should().Be(PermissionLevel.TENANT_ADMINISTRATOR);
        gm.HasGrant("command.mute").Should().BeTrue("inherited from moderator");
        gm.HasGrant("command.weather").Should().BeTrue("inherited from event_host");
        gm.HasGrant("command.tp").Should().BeTrue();
        gm.HasGrant("command.god").Should().BeTrue();
        gm.HasGrant("command.role").Should().BeFalse();

        CompiledRole owner = catalog.ResolveOrDefault("owner");
        owner.Priority.Should().Be(100);
        owner.Level.Should().Be(PermissionLevel.OWNER);
        owner.HasGrant("command.stop").Should().BeTrue("wildcard * grants everything");
        owner.HasGrant("future.custom.node").Should().BeTrue();
    }

    [Fact]
    public void CompileFromJson_CyclicInheritanceOrMissingParent_Throws()
    {
        const string cyclic = """
            {
              "defaultRole": "a",
              "roles": {
                "a": { "level": "USER", "priority": 1, "inherits": ["b"], "permissions": [] },
                "b": { "level": "USER", "priority": 2, "inherits": ["a"], "permissions": [] }
              }
            }
            """;

        Action actCycle = static () => RbacCatalog.CompileFromJson(cyclic);
        actCycle.Should().Throw<ValidationException>();

        const string missingParent = """
            {
              "defaultRole": "a",
              "roles": {
                "a": { "level": "USER", "priority": 1, "inherits": ["ghost"], "permissions": [] }
              }
            }
            """;

        Action actMissing = static () => RbacCatalog.CompileFromJson(missingParent);
        actMissing.Should().Throw<ValidationException>();
    }

    [Fact]
    public void CompileFromJson_ExplicitDenyOverridesWildcard()
    {
        const string json = """
            {
              "defaultRole": "event_host",
              "roles": {
                "event_host": { "level": "SUPERVISOR", "priority": 20, "permissions": ["command.time.*", "!command.time.freeze"] }
              }
            }
            """;

        RbacCatalog catalog = RbacCatalog.CompileFromJson(json);
        CompiledRole role = catalog.ResolveOrDefault("event_host");

        role.HasGrant("command.time.set").Should().BeTrue();
        role.HasGrant("command.time.freeze").Should().BeFalse("explicit deny overrides wildcard");
    }

    [Fact]
    public void CommandCaller_CanAssign_BlocksLateralPrivilegeEscalation()
    {
        const string json = """
            {
              "defaultRole": "player",
              "roles": {
                "player": { "level": "USER", "priority": 0, "permissions": [] },
                "builder": { "level": "SUPERVISOR", "priority": 10, "permissions": ["command.tp"] },
                "moderator": { "level": "SUPERVISOR", "priority": 20, "permissions": ["command.mute"] }
              }
            }
            """;

        RbacCatalog catalog = RbacCatalog.CompileFromJson(json);
        CompiledRole moderator = catalog.ResolveOrDefault("moderator");
        CompiledRole builder = catalog.ResolveOrDefault("builder");

        CommandCaller modCaller = new(1UL, Guid.NewGuid(), "Mod", moderator, isConsole: false);
        modCaller.CanManage(catalog, builder).Should().BeTrue("strictly higher priority");
        modCaller.CanAssign(catalog, builder).Should().BeFalse("moderator lacks command.tp held by builder");
    }

    [Fact]
    public void ConnectionRoleTracker_SingleplayerCheatsAndOwnerAccounts_RespectSecurityBoundaries()
    {
        RbacCatalog catalog = CarbonRoles.CreateDefault();
        Guid accountId = Guid.NewGuid();

        ConnectionRoleTracker dedicatedTracker = new(
            catalog,
            singleplayerAllowCheats: false,
            ownerAccountsCsv: "founder, coowner");

        CompiledRole founder = dedicatedTracker.RegisterSession(10UL, accountId, "Founder", "player");
        founder.Slug.Should().Be("owner");
        CompiledRole normal = dedicatedTracker.RegisterSession(11UL, Guid.NewGuid(), "Alice", "player");
        normal.Slug.Should().Be("player");

        List<ulong> affected = [];
        dedicatedTracker.UpdateRoleForAccount(normal.Priority == 0 ? Guid.Empty : accountId, "gm", affected);
        affected.Should().BeEmpty("mismatched account id updates zero sessions");

        ConnectionRoleTracker cheatsTracker = new(catalog, singleplayerAllowCheats: true, door: new WorldDoor(localWorld: true));
        CompiledRole localRole = cheatsTracker.RegisterSession(1UL, Guid.NewGuid(), "local", "player");
        localRole.Slug.Should().Be("owner");
    }

    [Fact]
    public void HostRuntimeOptions_SingleplayerAllowCheats_IgnoredWhenNotSingleplayer()
    {
        ServerLaunch dedicated = LaunchReader.Read(new HostRuntimeOptions(), name => name switch
        {
            "CARBON_SINGLEPLAYER_ALLOW_CHEATS" => "1",
            "CARBON_OWNER_ACCOUNTS" => "alice, bob",
            _ => null,
        });

        dedicated.Singleplayer.Should().BeNull("multiplayer hosts must never honor CARBON_SINGLEPLAYER_ALLOW_CHEATS");
        dedicated.Accounts.Owners.Should().Be("alice, bob");

        ServerLaunch dedicatedCli = LaunchReader.Read(new HostRuntimeOptions(), _ => null, ["--allow-cheats"]);
        dedicatedCli.Singleplayer.Should().BeNull("--allow-cheats requires --singleplayer");

        ServerLaunch singleplayer = LaunchReader.Read(new HostRuntimeOptions(), name => name switch
        {
            "CARBON_SINGLEPLAYER" => "1",
            "CARBON_SINGLEPLAYER_SECRET" => "0123456789abcdef",
            "CARBON_SINGLEPLAYER_ALLOW_CHEATS" => "1",
            _ => null,
        });

        singleplayer.Singleplayer.Should().NotBeNull();
        singleplayer.Singleplayer!.AllowCheats.Should().BeTrue();
    }

    [Fact]
    public void ConnectionRoleTracker_SetSingleplayerAllowCheats_TogglesLiveSessionRole()
    {
        RbacCatalog catalog = CarbonRoles.CreateDefault();
        ConnectionRoleTracker tracker = new(catalog, singleplayerAllowCheats: false, door: new WorldDoor(localWorld: true));

        CompiledRole initial = tracker.RegisterSession(1UL, Guid.NewGuid(), "local", "player");
        initial.Slug.Should().Be("player");

        List<ulong> affected = [];
        int updated = tracker.SetSingleplayerAllowCheats(true, affected);
        updated.Should().Be(1);
        affected.Should().Equal(1UL);
        tracker.ResolveConnectionRole(1UL).Slug.Should().Be("owner");
        tracker.TryGetCaller(1UL, "local", out CommandCaller? boostedCaller).Should().BeTrue();
        boostedCaller!.Role.Slug.Should().Be("owner");

        affected.Clear();
        _ = tracker.SetSingleplayerAllowCheats(false, affected);
        affected.Should().Equal(1UL);
        tracker.ResolveConnectionRole(1UL).Slug.Should().Be("player");
        tracker.TryGetCaller(1UL, "local", out CommandCaller? normalCaller).Should().BeTrue();
        normalCaller!.Role.Slug.Should().Be("player");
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

        _ = await Eventually.HoldsAsync(() => cts.IsCancellationRequested).ConfigureAwait(true);

        cts.IsCancellationRequested.Should().BeTrue("EOF on stdin must still cancel host shutdown");
        received.Should().Equal("CHEATS 1", "CHEATS 0");
    }

    [Fact]
    public void CommandCaller_Outranks_IsStrictAndTheConsoleOutranksAll()
    {
        RbacCatalog catalog = CarbonRoles.CreateDefault();
        CompiledRole player = catalog.ResolveOrDefault("player");
        CompiledRole mod = catalog.ResolveOrDefault("moderator");
        CompiledRole gm = catalog.ResolveOrDefault("gm");
        CompiledRole owner = catalog.ResolveOrDefault("owner");

        CommandCaller modCaller = new(1UL, Guid.NewGuid(), "Mod", mod, isConsole: false);
        CommandCaller consoleCaller = new(0UL, Guid.Empty, "CONSOLE", player, isConsole: true);

        modCaller.Outranks(player).Should().BeTrue();
        modCaller.Outranks(mod).Should().BeFalse("a peer is neither a target nor a role to hand out");
        modCaller.Outranks(gm).Should().BeFalse();
        consoleCaller.Outranks(owner).Should().BeTrue("the console outranks all");
    }
}
