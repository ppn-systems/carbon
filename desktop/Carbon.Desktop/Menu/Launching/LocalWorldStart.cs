// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;

namespace Carbon.Desktop.Menu.Launching;

/// <summary>
/// One start of a local world (ADR-064): the host, the sign-in and the hero, in that order. A start that ends without a
/// world, cancelled or failed, signs out of a host it signed in to, stops the host once and names the failure.
/// </summary>
/// <param name="host">The sidecar that serves the world.</param>
/// <param name="lastPlayed">Marks the world as the last one played.</param>
/// <param name="session">Signs in to the host.</param>
/// <param name="hero">Takes the saved hero into the world.</param>
/// <param name="heroes">Names the hero.</param>
/// <param name="leaving">Gives the sign-out still running behind a screen that was left; the sign-in waits for it.</param>
/// <param name="modsDirectory">Gives the folder to look in when the host does not start and says no reason.</param>
internal sealed class LocalWorldStart(
    ILocalWorld host,
    LastPlayedMark lastPlayed,
    IAuthenticationGateway session,
    HeroWorldEntry hero,
    HeroStore heroes,
    Func<Task> leaving,
    Func<string?> modsDirectory) : IDisposable
{
    private readonly CancellationTokenSource _cancellation = new();
    private Task<LocalStartOutcome>? _run;
    private volatile int _phase;
    private bool _taken;
    private bool _mayBeSignedIn;
    private bool _disposed;

    public LocalStartPhase Phase => (LocalStartPhase)_phase;

    /// <summary>Gets the world the hero is in, once <see cref="Phase"/> is <see cref="LocalStartPhase.Entered"/>.</summary>
    public LocalWorldEntry? World { get; private set; }

    /// <summary>Gets whether the world is served and its owner has several heroes to choose from (ADR-204 D2).</summary>
    public bool MustChoose { get; private set; }

    /// <summary>Gets why the start failed, or an empty string.</summary>
    public string ErrorMessage { get; private set; } = string.Empty;

    /// <summary>Gets the running start; completed when none was begun.</summary>
    public Task Running => _run ?? Task.CompletedTask;

    /// <summary>Starts <paramref name="world"/>; a second call does nothing.</summary>
    public void Begin(LocalWorldEntry world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _run ??= this.RunAsync(world, _cancellation.Token);
    }

    public void Cancel()
    {
        if (!_disposed)
        {
            _cancellation.Cancel();
        }
    }

    /// <summary>
    /// Takes the outcome of a start that has ended, once, moving <see cref="Phase"/> on. Returns whether it just did; a
    /// cancelled start has no outcome to take.
    /// </summary>
    public bool Take()
    {
        if (_run is not { IsCompleted: true } completed || _taken)
        {
            return false;
        }

        _taken = true;
        if (completed.Exception is { } fault)
        {
            Console.Error.WriteLine($"[Singleplayer] Launch task faulted: {fault.GetBaseException().Message}");
        }

        LocalStartOutcome outcome = completed.IsFaulted
            ? LocalStartOutcome.Failed(GameText.Get("singleplayer.error.start_failed"))
            : completed.Result;
        if (outcome.IsCanceled)
        {
            return false;
        }

        this.World = outcome.World;
        this.MustChoose = outcome.MustChoose;
        this.ErrorMessage = outcome.ErrorMessage;
        _phase = (int)(outcome.World is null ? LocalStartPhase.Failed : LocalStartPhase.Entered);
        return true;
    }

    /// <summary>Cancels the start; what it still runs is let finish.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cancellation.Cancel();
        if (_run is null || _run.IsCompleted)
        {
            _cancellation.Dispose();
        }
        else
        {
            _ = _run.ContinueWith(
                static (_, state) => ((CancellationTokenSource)state!).Dispose(),
                _cancellation,
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }

    private async Task<LocalStartOutcome> RunAsync(LocalWorldEntry world, CancellationToken ct)
    {
        LocalStartOutcome outcome = default;
        Exception? failure = null;
        try
        {
            outcome = await this.StepsAsync(world, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            outcome = LocalStartOutcome.Canceled;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            failure = ex;
        }

        if (outcome.World is null)
        {
            if (_mayBeSignedIn)
            {
                await this.SignOutAsync().ConfigureAwait(false);
            }

            _ = await host.StopAsync().ConfigureAwait(false);
        }

        return failure is null ? outcome : LocalStartOutcome.Failed(await this.NameAsync(failure).ConfigureAwait(false));
    }

    private async Task<LocalStartOutcome> StepsAsync(LocalWorldEntry world, CancellationToken ct)
    {
        LocalWorldEndpoint endpoint = await host.StartAsync(world, ct).ConfigureAwait(false);
        await leaving().WaitAsync(ct).ConfigureAwait(false);
        LocalWorldEntry marked = lastPlayed.Put(world);
        _phase = (int)LocalStartPhase.SigningIn;

        // Until the host answers, a sign-in that is cut off may have been accepted.
        _mayBeSignedIn = true;
        AuthenticationOutcome auth = await session.LoginAsync(endpoint.Host, endpoint.TcpPort, endpoint.Username, endpoint.Secret, ct).ConfigureAwait(false);
        if (!auth.Succeeded)
        {
            _mayBeSignedIn = false;
            return LocalStartOutcome.Failed(SignInWording.Of(in auth));
        }

        _phase = (int)LocalStartPhase.EnteringWorld;
        WorldEntryOutcome entry = await hero.EnterAsync(heroes.Profile.Name, ct).ConfigureAwait(false);
        return entry.Succeeded || entry.MustChoose
            ? LocalStartOutcome.Entered(marked, entry.MustChoose)
            : LocalStartOutcome.Failed(entry.Message);
    }

    // Before the host stops: the session would keep the account's secret and stay signed in to a host that is gone.
    private async Task SignOutAsync()
    {
        try
        {
            await session.LogoutAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await Console.Error.WriteLineAsync($"[Singleplayer] Could not sign out of the local world: {ex.Message}").ConfigureAwait(false);
        }
    }

    private async Task<string> NameAsync(Exception failure)
    {
        switch (failure)
        {
            case LocalWorldInUseException:
                return GameText.Get("singleplayer.error.world_open");
            case LocalWorldOutdatedException:
                return GameText.Get("singleplayer.error.world_outdated");
            case FileNotFoundException:
                return GameText.Get("singleplayer.error.host_missing");
            default:
                await Console.Error.WriteLineAsync($"[Singleplayer] Failed to launch local world: {failure.Message}").ConfigureAwait(false);
                return LocalStartFailure.Describe(modsDirectory());
        }
    }
}
