// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Identity;

namespace Carbon.Desktop.Menu.Joining;

/// <summary>
/// Carries out what <see cref="JoinState"/> asks, one request at a time: it holds the running task and the cancel, and
/// hands a result, an exception or a cancellation back as one answer.
/// </summary>
internal sealed class JoinRunner : IDisposable
{
    private readonly PlayEntrance _entrance;
    private readonly PlayerFiles _files;
    private readonly JoinState _state;
    private readonly CancellationTokenSource _cts = new();
    private JoinRequest? _asked;
    private Task? _running;
    private Task? _revoke;

    public JoinRunner(PlayEntrance entrance, PlayerFiles files, JoinState state)
    {
        _entrance = entrance ?? throw new ArgumentNullException(nameof(entrance));
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _state = state ?? throw new ArgumentNullException(nameof(state));
    }

    /// <summary>Gets the running request (tests wait for it).</summary>
    public Task PendingTask => _running ?? Task.CompletedTask;

    public void Cancel() => _cts.Cancel();

    public void Dispose() => _cts.Dispose();

    /// <summary>Takes the answer that has arrived, if one has, at most one a frame. A screen already left acts on none.</summary>
    public JoinExit Poll()
    {
        if (_revoke is { IsCompleted: true } revoke)
        {
            _ = revoke.Exception;
            _revoke = null;
        }

        if (_cts.IsCancellationRequested || _running is not { IsCompleted: true } done || _asked is not { } asked)
        {
            return JoinExit.Stay;
        }

        _running = null;
        _asked = null;
        return this.Run(this.Answer(asked, done));
    }

    public JoinExit Run(JoinRequest request)
    {
        while (true)
        {
            switch (request)
            {
                case JoinRequest.SaveHeroName save:
                    HeroStore heroes = _files.Heroes;
                    heroes.Profile.Name = save.Name;
                    _ = heroes.Save(heroes.Profile); // a name that is not written is used all the same, and said nowhere
                    request = _state.NameSaved(save.Name);
                    break;
                case JoinRequest.ClearRemembered clear:
                    _ = _entrance.SignIns.TryClearRemembered(clear.Account);
                    request = _state.Answers.RememberedCleared(_entrance.Notice.Take());
                    break;
                case JoinRequest.Forget forget:
                    _revoke = _entrance.SignIns.ForgetAsync(forget.Account);
                    request = _state.Answers.Forgot(_entrance.Notice.Take());
                    break;
                case JoinRequest.ForgetSignIn forget:
                    _revoke = _entrance.SignIns.ForgetSignInAsync(forget.Server);
                    request = _state.Answers.SignInForgotten();
                    break;
                case JoinRequest.SignOut:
                    _ = _entrance.Gateway.LogoutAsync();
                    return JoinExit.Stay;
                case JoinRequest.ServerList list:
                    return this.Leave(list);
                case JoinRequest.World:
                    return JoinExit.World;
                default:
                    this.Start(request);
                    return JoinExit.Stay;
            }
        }
    }

    private JoinExit Leave(JoinRequest.ServerList list)
    {
        if (_cts.IsCancellationRequested)
        {
            return JoinExit.Stay;
        }

        _cts.Cancel();
        if (list.EndsSignIn)
        {
            _entrance.EndSignIn(list.AfterRunning ? this.PendingTask : Task.CompletedTask);
        }

        return JoinExit.ServerList;
    }

    private void Start(JoinRequest request)
    {
        CancellationToken ct = _cts.Token;
        IAuthenticationGateway session = _entrance.Gateway;
        Task? task = request switch
        {
            JoinRequest.AwaitSignOut => _entrance.Leaving,
            JoinRequest.Probe probe => session.CheckProfileStatusAsync(probe.Server.Host, probe.Server.Port, probe.Name, ct),
            JoinRequest.TokenSignIn token => session.LoginWithTokenAsync(token.Host, token.Port, token.Token, ct),
            JoinRequest.PasswordSignIn { Registers: true } it => session.RegisterAsync(it.Server.Host, it.Server.Port, it.Name, it.Password, ct),
            JoinRequest.PasswordSignIn it => session.LoginAsync(it.Server.Host, it.Server.Port, it.Name, it.Password, ct),
            JoinRequest.Remember remember => _entrance.SignIns.RememberAsync(remember.Name, remember.Server),
            JoinRequest.EnterWorld enter => _entrance.Hero.EnterAsync(enter.Name, ct),
            _ => null,
        };

        if (task is not null)
        {
            _asked = request;
            _running = task;
        }
    }

    private JoinRequest Answer(JoinRequest asked, Task done) => asked switch
    {
        JoinRequest.Probe => this.AnswerProbe((Task<ProfileStatusOutcome>)done),
        JoinRequest.TokenSignIn or JoinRequest.PasswordSignIn => this.AnswerSignIn((Task<AuthenticationOutcome>)done),
        JoinRequest.Remember => this.AnswerRemember((Task<bool>)done),
        JoinRequest.EnterWorld => this.AnswerWorld((Task<WorldEntryOutcome>)done),
        _ => _state.SignOutEnded(),
    };

    private JoinRequest AnswerProbe(Task<ProfileStatusOutcome> done)
    {
        if (done.IsCanceled)
        {
            return _state.Answers.ProfileFailed();
        }

        try
        {
            ProfileStatusOutcome outcome = done.GetAwaiter().GetResult();
            return _state.Answers.ProfileAnswered(in outcome);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"[Auth] Profile status failed: {ex.Message}");
            return _state.Answers.ProfileFailed();
        }
    }

    private JoinRequest AnswerSignIn(Task<AuthenticationOutcome> done)
    {
        if (done.IsCanceled)
        {
            return _state.Answers.SignInCancelled();
        }

        AuthenticationOutcome result;
        try
        {
            result = done.GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"[Auth] Sign-in failed: {ex.Message}");
            return _state.Answers.SignInFailed();
        }

        return _state.Answers.SignInAnswered(in result);
    }

    // The world is entered whether or not the sign-in could be kept.
    private JoinRequest AnswerRemember(Task<bool> done)
    {
        try
        {
            if (!done.GetAwaiter().GetResult())
            {
                Console.Error.WriteLine("[Auth] The server did not issue a remember-me token.");
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"[Auth] Could not remember the sign-in: {ex.Message}");
        }

        return _state.Answers.RememberEnded();
    }

    private JoinRequest AnswerWorld(Task<WorldEntryOutcome> done)
    {
        if (done.IsCanceled)
        {
            return _state.Answers.WorldFailed();
        }

        try
        {
            WorldEntryOutcome outcome = done.GetAwaiter().GetResult();
            return _state.Answers.WorldAnswered(in outcome);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"[Auth] World entry failed: {ex.Message}");
            return _state.Answers.WorldFailed();
        }
    }
}
