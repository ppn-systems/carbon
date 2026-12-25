// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;

namespace Carbon.Desktop.Menu.Joining;

/// <summary>The order Tab walks each join card, its buttons and the other remembered account included.</summary>
internal static class JoinTabRing
{
    private static readonly ServerJoinFocus[] s_login =
    [
        ServerJoinFocus.Password, ServerJoinFocus.ShowPassword, ServerJoinFocus.RememberMe,
        ServerJoinFocus.Submit, ServerJoinFocus.Back, ServerJoinFocus.ChangeName,
    ];
    private static readonly ServerJoinFocus[] s_loginRemembered = [.. s_login, ServerJoinFocus.Continue, ServerJoinFocus.Forget];
    private static readonly ServerJoinFocus[] s_register =
    [
        ServerJoinFocus.Password, ServerJoinFocus.ShowPassword, ServerJoinFocus.Confirm, ServerJoinFocus.RememberMe,
        ServerJoinFocus.Submit, ServerJoinFocus.Back, ServerJoinFocus.ChangeName,
    ];
    private static readonly ServerJoinFocus[] s_registerRemembered = [.. s_register, ServerJoinFocus.Continue, ServerJoinFocus.Forget];
    private static readonly ServerJoinFocus[] s_changeName = [ServerJoinFocus.Name, ServerJoinFocus.Submit, ServerJoinFocus.Back];
    private static readonly ServerJoinFocus[] s_error = [ServerJoinFocus.Submit, ServerJoinFocus.Back];
    private static readonly ServerJoinFocus[] s_waiting = [ServerJoinFocus.Back];

    public static ServerJoinFocus Next(ServerJoinMode step, bool hasOtherAccount, ServerJoinFocus focus, bool reverse) =>
        FocusRing.Next(Of(step, hasOtherAccount), focus, reverse);

    private static ServerJoinFocus[] Of(ServerJoinMode step, bool hasOtherAccount) => step switch
    {
        ServerJoinMode.Login => hasOtherAccount ? s_loginRemembered : s_login,
        ServerJoinMode.Register => hasOtherAccount ? s_registerRemembered : s_register,
        ServerJoinMode.ChangeName => s_changeName,
        ServerJoinMode.Error => s_error,
        ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld or _ => s_waiting,
    };
}
