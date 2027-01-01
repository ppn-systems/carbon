// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Commands;
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Runtime.Composition;
using Carbon.Runtime.Composition.Network;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Composition.Steps;
using Carbon.Runtime.Launch;
using Carbon.Runtime.Lifecycle.Singleplayer;
using Carbon.Runtime.Lifecycle;
using Carbon.Runtime.Lifecycle.Ticking;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;
using Nalix.Hosting;

namespace Carbon.Runtime;

/// <summary>
/// A server as an object (ADR-221 D8): started with what it is handed, steered by calls, stopped in order. A process runs
/// one at a time; another may be started once <see cref="Completion"/> has ended.
/// </summary>
public sealed class CarbonServer : ILocalWorldRequests
{
    private readonly ServerSetup _setup;
    private readonly TaskCompletionSource<ServerPorts> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CancellationTokenSource _stop;
    private volatile ServerCommands? _commands;
    private volatile StopCountdown? _countdown;
    private bool _networkBuilt;

    private CarbonServer(ServerSetup setup, CancellationToken stop)
    {
        _setup = setup;
        _stop = CancellationTokenSource.CreateLinkedTokenSource(stop);
    }

    /// <summary>
    /// Gets the ports, once the server listens. A start that fails, a refusal included, fails it with the same exception as
    /// <see cref="Completion"/>. It is cancelled when the server ends without failing and without having listened: after a
    /// boot check, or when a port is taken, which <see cref="Completion"/> says with its code.
    /// </summary>
    public Task<ServerPorts> Ready => _ready.Task;

    /// <summary>
    /// Gets the end of the server: by then the world is saved and the stores are closed. It fails with
    /// <see cref="RefusedStartException"/> when the server refuses to start, and with what went wrong otherwise.
    /// </summary>
    public Task<ServerExitCode> Completion { get; private set; } = null!;

    /// <summary>Gets what every part of the run stops on.</summary>
    internal CancellationToken Stopping { get; private set; }

    internal CommandDispatcher Dispatcher => _commands!.Dispatcher;

    internal IConnectionRoleTracker Roles => _commands!.Roles;

    /// <summary>
    /// Starts a server. Cancelling <paramref name="stop"/> stops it, saving the world. It returns before the server is
    /// built: wait for <see cref="Ready"/> before asking anything of a local world, as a call made earlier does nothing.
    /// </summary>
    public static CarbonServer Start(ServerSetup setup, CancellationToken stop)
    {
        ArgumentNullException.ThrowIfNull(setup);
        CarbonServer server = new(setup, stop);
        server.Stopping = server._stop.Token;
        server.Completion = server.RunAsync();
        return server;
    }

    /// <summary>Asks for the stop and waits for it.</summary>
    public async Task<ServerExitCode> StopAsync()
    {
        this.RequestStop();
        return await this.Completion.ConfigureAwait(false);
    }

    /// <summary>
    /// Warns the players for <paramref name="noticeSeconds"/> and then stops; <see langword="false"/> when there is nothing
    /// to warn with, or a warning runs already, and the caller has to stop the server itself.
    /// </summary>
    public bool TryBeginStop(int noticeSeconds) => _countdown?.TryTerminate(noticeSeconds) == true;

    /// <inheritdoc/>
    public void SetPaused(bool paused) => _commands?.Controls?.SetPaused(paused);

    /// <inheritdoc/>
    public void SetCheats(bool allowed) => _commands?.Controls?.SetCheats(allowed);

    /// <inheritdoc/>
    public void SetGameMode(GameMode mode) => _commands?.Controls?.SetGameMode(mode);

    /// <inheritdoc/>
    public void SetLanOpen(bool open) => _commands?.Controls?.SetLanOpen(open);

    /// <inheritdoc/>
    public void SendOut(string guest) => _commands?.Controls?.SendOut(guest);

    private void RequestStop()
    {
        try
        {
            _stop.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The server has ended already.
        }
    }

    private async Task<ServerExitCode> RunAsync()
    {
        try
        {
            return await this.StartPartsAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (_ready.TrySetException(ex))
            {
                // Completion carries the same failure; a caller that only waits for that one leaves this one unread.
                _ = _ready.Task.Exception;
            }

            throw;
        }
        finally
        {
            _ = _ready.TrySetCanceled();
            _commands = null;
            _countdown = null;
            _stop.Dispose();

            // After the stores are closed. Only for a server that built a network: a start refused earlier, as by the lock
            // of a world in use, has nothing of its own to take out.
            if (_networkBuilt)
            {
                ServerLeftovers.Remove();
            }
        }
    }

    // The steps of the start in their order. What a step opens is closed here, last opened first.
    private async Task<ServerExitCode> StartPartsAsync()
    {
        ILoggerFactory loggers = _setup.Loggers;
        ILogger logger = loggers.CreateLogger("Carbon.Host");

        // The limits Carbon depends on, whoever starts the server: Nalix reads them from its one configuration.
        _ = NetworkApplication.CreateBuilder();
        NetworkComposition.SeedDefaultNetworkOptions(ConfigurationManager.Instance);
        ServerSettings settings = Checked(_setup);

        using ServerStores stores = await StoreStep.OpenAsync(settings.Launch).ConfigureAwait(false);
        ServerContent content = ContentStep.Load(settings.Launch, logger);
        await WorldSettingsStep.CheckAsync(stores.Database.WorldSettings, content.Worlds, settings.Launch.WorldSeed).ConfigureAwait(false);
        GameplayEntropy entropy = await EntropyStep.LoadAsync(stores, settings.Launch).ConfigureAwait(false);
        ServerWorlds worlds = WorldStep.Create(settings, content, stores, entropy, WireStep.Create(loggers), logger);
        using ServerCommunity community = await CommunityStep.CreateAsync(content, stores, worlds, logger).ConfigureAwait(false);
        using ServerAccounts accounts = AccountStep.Create(settings, stores, worlds, logger);
        await WorldBootStep.LoadAsync(settings, worlds, community, logger).ConfigureAwait(false);

        if (settings.Launch.VerifyBoot)
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Boot verification succeeded (Database={Database}, Seed={Seed}, GeneratorVersion={Version}).",
                    settings.Launch.Database.Directory,
                    settings.Launch.WorldSeed,
                    AuthoritativeWorld.GeneratorVersion);
            }

            return ServerExitCode.Stopped;
        }

        await OwnerStep.ProvisionAsync(settings, stores, accounts, _setup.Folders.Settings, logger).ConfigureAwait(false);
        _setup.OnBooted?.Invoke(this);
        ServerMonitoring monitoring = MonitoringStep.Create(
            settings, stores, worlds, community, _stop, _setup.Folders.HeartbeatFile, logger);
        _countdown = monitoring.Countdown;
        using ServerCommands commands = CommandStep.Create(
            settings, worlds, community, accounts, monitoring, _setup.OnDoorChanged, logger);
        _commands = commands;

        try
        {
            _networkBuilt = true;
            ServerNetwork network = NetworkStep.Build(
                settings, worlds, community, accounts, commands,
                new ServerHandover(_setup.Folders, this.Stopping, this.AnnounceAsync), logger);
            await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable scope = network.ConfigureAwait(false);
            WorldTickRunner ticks = TickStep.Create(
                _setup.TickLoop, worlds, community, monitoring, commands.Pause, _stop, loggers);
            commands.Attendant = _setup.OnServing?.Invoke(this);
            return await RunStep.RunAsync(network, ticks, monitoring, _stop, logger).ConfigureAwait(false);
        }
        finally
        {
            _commands = null;
        }
    }

    private async Task AnnounceAsync(ServerPorts ports)
    {
        _ = _ready.TrySetResult(ports);
        if (_setup.OnReady is { } told)
        {
            await told(ports).ConfigureAwait(false);
        }
    }

    // What the shell has checked already is checked again: a program that embeds the server has no shell.
    private static ServerSettings Checked(ServerSetup setup)
    {
        try
        {
            ServerLaunch launch = LaunchCheck.Apply(LaunchCheck.AsWhatItIs(setup.Launch));
            if (LaunchCheck.LacksSecret(launch))
            {
                throw new RefusedStartException(LaunchCheck.SecretRequired);
            }

            return new ServerSettings(launch, setup.Operations);
        }
        catch (RefusedSettingException refused)
        {
            throw new RefusedStartException(refused.Message, refused);
        }
    }
}
