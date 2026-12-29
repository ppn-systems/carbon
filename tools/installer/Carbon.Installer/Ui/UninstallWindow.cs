// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Installer.Deployment;
using Carbon.Installer.Localization;

namespace Carbon.Installer.Ui;

/// <summary>Custom-rendered 3-step Per-Monitor-V2 DPI-aware Fluent Win32 uninstaller wizard.</summary>
[SupportedOSPlatform("windows")]
internal sealed partial class UninstallWindow : IDisposable
{
    private const int StepConfirm = 0;
    private const int StepUninstalling = 1;
    private const int StepFinish = 2;

    private const int HitNone = 0;
    private const int HitCheckPurgeMods = 101;
    private const int HitCheckPurgePlayerData = 102;
    private const int HitBtnLang = 900;
    private const int HitBtnUninstall = 901;
    private const int HitBtnCancel = 902;

    private const uint WmAppProgress = 0x8022;
    private const uint WmAppFinished = 0x8023;
    private const uint WmAppFailed = 0x8024;

    private readonly InstallerWorkflow _workflow;
    private readonly CommandArguments _initialArgs;
    private readonly Lock _stateLock = new();
    private readonly TaskbarBadge _taskbar = new();

    private UiLanguage _language;
    private int _currentStep;
    private int _exitCode;
    private bool _isUninstalling;
    private bool _purgeMods;
    private bool _purgePlayerData;

    private int _hoveredId;
    private int _pressedId;
    private int _focusedId;
    private bool _trackingLeave;

    private nint _hwnd;
    private nint _brandIcon;
    private nint _surfaceBrush;
    private nint _titleFont;
    private nint _subtitleFont;
    private nint _bodyFont;
    private nint _boldFont;
    private nint _smallFont;
    private uint _fontDpi;
    private SystemTheme _theme;

    private DeploymentStage _stage = DeploymentStage.Preparing;
    private string _statusText = string.Empty;
    private string _detailText = string.Empty;
    private double _progress;
    private string? _errorMessage;
    private CancellationTokenSource? _cts;

    private UninstallWindow(InstallerWorkflow workflow, CommandArguments arguments, UiLanguage language)
    {
        _workflow = workflow;
        _initialArgs = arguments;
        _language = language;
        _purgeMods = arguments.PurgeMods;
        _purgePlayerData = arguments.PurgePlayerData;
        _currentStep = arguments.Confirmed ? StepUninstalling : StepConfirm;
        _isUninstalling = arguments.Confirmed;
        _focusedId = HitBtnCancel;
        _progress = arguments.Confirmed ? 0.05 : 0d;
        _statusText = arguments.Confirmed ? LocalizedText.Preparing(language) : string.Empty;
        _theme = SystemTheme.Detect();
    }

    internal static void FocusExisting()
    {
        nint existing = NativeMethods.FindWindowW(GetWindowClassName(), null);
        if (existing != 0)
        {
            _ = NativeMethods.ShowWindow(existing, NativeMethods.SwRestore);
            _ = NativeMethods.SetForegroundWindow(existing);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Wizard entry surfaces uninstall errors safely.")]
    internal static int Run(InstallerWorkflow workflow, CommandArguments arguments, UiLanguage language)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        ArgumentNullException.ThrowIfNull(arguments);

        _ = NativeMethods.CoInitializeEx(0, NativeMethods.CoinitApartmentThreaded);
        NativeMethods.EnableDarkModeForApp();
        try
        {
            using UninstallWindow wizard = new(workflow, arguments, language);
            return wizard.RunCore();
        }
        finally
        {
            NativeMethods.CoUninitialize();
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _taskbar.Dispose();
        this.DestroyFonts();
        if (_surfaceBrush != 0)
        {
            _ = NativeMethods.DeleteObject(_surfaceBrush);
            _surfaceBrush = 0;
        }
    }

    private static string GetWindowClassName() => $"CarbonUninstallWizard_{ProductIdentity.Slug}";

    private int RunCore()
    {
        _surfaceBrush = NativeMethods.CreateSolidBrush(_theme.Surface);

        GCHandle selfHandle = GCHandle.Alloc(this);
        try
        {
            _hwnd = this.CreateWizardWindow(GCHandle.ToIntPtr(selfHandle));
            if (_hwnd == 0)
            {
                return 1;
            }

            _taskbar.Attach();
            if (_initialArgs.Confirmed)
            {
                UninstallOptions options = new(_initialArgs.InstallDir, _initialArgs.PurgeMods, _initialArgs.PurgePlayerData);
                this.BeginExecute(options);
            }

            this.RunMessageLoop();
            return _exitCode;
        }
        finally
        {
            if (selfHandle.IsAllocated)
            {
                selfHandle.Free();
            }
        }
    }

    private nint CreateWizardWindow(nint selfPtr)
    {
        nint hInstance = NativeMethods.GetModuleHandleW(null);
        string className = GetWindowClassName();
        string windowTitle = $"{ProductIdentity.DisplayName} Uninstaller";
        _brandIcon = NativeMethods.LoadAppIcon(hInstance);

        unsafe
        {
            fixed (char* pClassName = className)
            {
                NativeMethods.WNDCLASSEXW wc = new()
                {
                    cbSize = (uint)sizeof(NativeMethods.WNDCLASSEXW),
                    lpfnWndProc = (nint)(delegate* unmanaged[Stdcall]<nint, uint, nint, nint, nint>)&WndProc,
                    hInstance = hInstance,
                    hIcon = _brandIcon,
                    hIconSm = _brandIcon,
                    hCursor = NativeMethods.LoadCursorW(0, (nint)NativeMethods.IdcArrow),
                    hbrBackground = _surfaceBrush,
                    lpszClassName = (nint)pClassName,
                };

                _ = NativeMethods.RegisterClassExW((nint)(&wc));
            }

            int width = NativeMethods.ScaleDpi(660, 96);
            int height = NativeMethods.ScaleDpi(470, 96);
            NativeMethods.RECT workArea;
            int x = 100;
            int y = 100;
            if (NativeMethods.SystemParametersInfoW(NativeMethods.SpiGetWorkArea, 0, (nint)(&workArea), 0) != 0)
            {
                x = workArea.left + Math.Max(0, (workArea.right - workArea.left - width) / 2);
                y = workArea.top + Math.Max(0, (workArea.bottom - workArea.top - height) / 2);
            }

            nint hwnd = NativeMethods.CreateWindowExW(
                0,
                className,
                windowTitle,
                NativeMethods.WsOverlapped | NativeMethods.WsCaption | NativeMethods.WsSysMenu | NativeMethods.WsMinimizeBox | NativeMethods.WsVisible,
                x,
                y,
                width,
                height,
                0,
                0,
                hInstance,
                selfPtr);

            if (hwnd != 0)
            {
                NativeMethods.ApplyWindowTheme(hwnd, _theme.IsDark);
                uint actualDpi = NativeMethods.GetDpiForWindow(hwnd);
                if (actualDpi > 0 && actualDpi != 96)
                {
                    int scaledW = NativeMethods.ScaleDpi(660, actualDpi);
                    int scaledH = NativeMethods.ScaleDpi(470, actualDpi);
                    int newX = workArea.right > workArea.left
                        ? workArea.left + Math.Max(0, (workArea.right - workArea.left - scaledW) / 2)
                        : x;
                    int newY = workArea.bottom > workArea.top
                        ? workArea.top + Math.Max(0, (workArea.bottom - workArea.top - scaledH) / 2)
                        : y;
                    _ = NativeMethods.SetWindowPos(hwnd, 0, newX, newY, scaledW, scaledH, 0x0004 | 0x0010);
                }
            }

            return hwnd;
        }
    }

    private void RunMessageLoop()
    {
        unsafe
        {
            NativeMethods.MSG msg;
            while (NativeMethods.GetMessageW((nint)(&msg), 0, 0, 0) > 0)
            {
                _ = NativeMethods.TranslateMessage((nint)(&msg));
                _ = NativeMethods.DispatchMessageW((nint)(&msg));
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == NativeMethods.WmNcCreate)
        {
            NativeMethods.CREATESTRUCTW* cs = (NativeMethods.CREATESTRUCTW*)lParam;
            _ = NativeMethods.SetWindowLongPtrW(hwnd, NativeMethods.GwlpUserData, cs->lpCreateParams);
            return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        nint userPtr = NativeMethods.GetWindowLongPtrW(hwnd, NativeMethods.GwlpUserData);
        if (userPtr == 0)
        {
            return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        GCHandle handle = GCHandle.FromIntPtr(userPtr);
        if (handle.Target is not UninstallWindow self)
        {
            return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        return self.HandleMessage(hwnd, msg, wParam, lParam);
    }

    private unsafe nint HandleMessage(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        switch (msg)
        {
            case NativeMethods.WmEraseBkgnd:
                return 1;

            case NativeMethods.WmSettingChange:
                _theme = SystemTheme.Detect();
                if (_surfaceBrush != 0)
                {
                    _ = NativeMethods.DeleteObject(_surfaceBrush);
                }

                _surfaceBrush = NativeMethods.CreateSolidBrush(_theme.Surface);
                NativeMethods.ApplyWindowTheme(hwnd, _theme.IsDark);
                this.InvalidateWindow();
                return 0;

            case NativeMethods.WmDpiChanged:
                if (lParam != 0)
                {
                    NativeMethods.RECT* suggested = (NativeMethods.RECT*)lParam;
                    _ = NativeMethods.SetWindowPos(
                        hwnd,
                        0,
                        suggested->left,
                        suggested->top,
                        suggested->right - suggested->left,
                        suggested->bottom - suggested->top,
                        0x0004 | 0x0014);
                    this.InvalidateWindow();
                }

                return 0;

            case NativeMethods.WmSetCursor:
                if ((lParam & 0xFFFF) == 1)
                {
                    nint cursor = NativeMethods.LoadCursorW(
                        0,
                        (nint)(_hoveredId != HitNone ? NativeMethods.IdcHand : NativeMethods.IdcArrow));
                    _ = NativeMethods.SetCursor(cursor);
                    return 1;
                }

                return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);

            case NativeMethods.WmMouseMove:
                if (!_trackingLeave)
                {
                    NativeMethods.TrackMouseLeave(hwnd);
                    _trackingLeave = true;
                }

                int mx = NativeMethods.SignedLowWord(lParam);
                int my = NativeMethods.SignedHighWord(lParam);
                int hit = this.HitTest(hwnd, mx, my);
                if (hit != _hoveredId)
                {
                    _hoveredId = hit;
                    this.InvalidateWindow();
                }

                return 0;

            case NativeMethods.WmMouseLeave:
                _trackingLeave = false;
                if (_hoveredId != HitNone)
                {
                    _hoveredId = HitNone;
                    this.InvalidateWindow();
                }

                return 0;

            case NativeMethods.WmLButtonDown:
                int dx = NativeMethods.SignedLowWord(lParam);
                int dy = NativeMethods.SignedHighWord(lParam);
                _pressedId = this.HitTest(hwnd, dx, dy);
                if (_pressedId != HitNone)
                {
                    _focusedId = _pressedId;
                    _ = NativeMethods.SetCapture(hwnd);
                    this.InvalidateWindow();
                }

                return 0;

            case NativeMethods.WmLButtonUp:
                int ux = NativeMethods.SignedLowWord(lParam);
                int uy = NativeMethods.SignedHighWord(lParam);
                int releasedOver = this.HitTest(hwnd, ux, uy);
                int clickedId = _pressedId;
                _pressedId = HitNone;
                _ = NativeMethods.ReleaseCapture();
                this.InvalidateWindow();

                if (clickedId != HitNone && clickedId == releasedOver)
                {
                    this.ActivateHitTarget(hwnd, clickedId);
                }

                return 0;

            case NativeMethods.WmCaptureChanged:
                if (_pressedId != HitNone)
                {
                    _pressedId = HitNone;
                    this.InvalidateWindow();
                }

                return 0;

            case NativeMethods.WmKeyDown:
                this.HandleKeyDown(hwnd, (int)wParam);
                return 0;

            case WmAppProgress:
                double progress;
                lock (_stateLock)
                {
                    progress = _progress;
                }

                _taskbar.SetProgress(hwnd, progress);
                this.InvalidateWindow();
                return 0;

            case WmAppFinished:
                _isUninstalling = false;
                _taskbar.Clear(hwnd);
                _currentStep = StepFinish;
                _hoveredId = HitNone;
                _pressedId = HitNone;
                _focusedId = HitBtnUninstall;
                this.InvalidateWindow();
                return 0;

            case WmAppFailed:
                _isUninstalling = false;
                _taskbar.SetError(hwnd);
                string? err;
                lock (_stateLock)
                {
                    err = _errorMessage;
                }

                if (!string.IsNullOrEmpty(err))
                {
                    _ = NativeMethods.MessageBoxW(hwnd, err, $"{ProductIdentity.DisplayName} Uninstaller", NativeMethods.MbIconError);
                }

                _taskbar.Clear(hwnd);
                _currentStep = StepConfirm;
                _hoveredId = HitNone;
                _pressedId = HitNone;
                this.InvalidateWindow();
                return 0;

            case NativeMethods.WmClose:
                this.HandleCloseRequest(hwnd);
                return 0;

            case NativeMethods.WmPaint:
                this.PaintWizard(hwnd);
                return 0;

            case NativeMethods.WmDestroy:
                _hwnd = 0;
                NativeMethods.PostQuitMessage(0);
                return 0;

            default:
                return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
        }
    }

    private void HandleKeyDown(nint hwnd, int vk)
    {
        if (vk == NativeMethods.VkEscape)
        {
            this.HandleCloseRequest(hwnd);
            return;
        }

        if (vk == NativeMethods.VkReturn && _currentStep != StepUninstalling)
        {
            int target = _currentStep == StepConfirm
                ? (_focusedId != HitNone ? _focusedId : HitBtnCancel)
                : HitBtnUninstall;
            this.ActivateHitTarget(hwnd, target);
            return;
        }

        if (vk == NativeMethods.VkSpace && _focusedId != HitNone)
        {
            this.ActivateHitTarget(hwnd, _focusedId);
            return;
        }

        if (vk == NativeMethods.VkTab)
        {
            int[] order = _currentStep switch
            {
                StepConfirm => [HitCheckPurgeMods, HitCheckPurgePlayerData, HitBtnLang, HitBtnUninstall, HitBtnCancel],
                StepUninstalling => [HitBtnCancel],
                _ => [HitBtnUninstall],
            };
            bool shift = (NativeMethods.GetKeyState(NativeMethods.VkShift) & 0x8000) != 0;
            int idx = Array.IndexOf(order, _focusedId);
            int nextIdx = idx < 0
                ? 0
                : (shift ? (idx - 1 + order.Length) % order.Length : (idx + 1) % order.Length);
            _focusedId = order[nextIdx];
            this.InvalidateWindow();
        }
    }

    private void HandleCloseRequest(nint hwnd)
    {
        if (_isUninstalling)
        {
            int choice = NativeMethods.MessageBoxW(
                hwnd,
                LocalizedText.UninstallCancelConfirmMessage(_language),
                $"{ProductIdentity.DisplayName} Uninstaller",
                NativeMethods.MbYesNo | NativeMethods.MbIconWarning | NativeMethods.MbDefButton2);
            if (choice != NativeMethods.IdYes)
            {
                return;
            }

            _exitCode = 1;
            _cts?.Cancel();
        }

        _ = NativeMethods.DestroyWindow(hwnd);
    }

    private void ActivateHitTarget(nint hwnd, int hitId)
    {
        switch (hitId)
        {
            case HitBtnLang:
                _language = _language == UiLanguage.Vietnamese
                    ? UiLanguage.English
                    : UiLanguage.Vietnamese;
                this.InvalidateWindow();
                break;

            case HitCheckPurgeMods:
                _purgeMods = !_purgeMods;
                this.InvalidateWindow();
                break;

            case HitCheckPurgePlayerData:
                _purgePlayerData = !_purgePlayerData;
                this.InvalidateWindow();
                break;

            case HitBtnUninstall:
                if (_currentStep == StepConfirm)
                {
                    this.StartUninstallation();
                }
                else if (_currentStep == StepFinish)
                {
                    _ = NativeMethods.DestroyWindow(hwnd);
                }

                break;

            case HitBtnCancel:
                this.HandleCloseRequest(hwnd);
                break;

            default:
                break;
        }
    }

    private void StartUninstallation()
    {
        if (_purgePlayerData)
        {
            string playerDataDir = InstallPaths.PlayerDataDirectory();
            int confirmPurge = NativeMethods.MessageBoxW(
                _hwnd,
                LocalizedText.PurgePlayerDataWarning(_language, playerDataDir),
                $"{ProductIdentity.DisplayName} Uninstaller",
                NativeMethods.MbYesNo | NativeMethods.MbIconWarning | NativeMethods.MbDefButton2);
            if (confirmPurge != NativeMethods.IdYes)
            {
                return;
            }
        }
        else
        {
            int confirmUninstall = NativeMethods.MessageBoxW(
                _hwnd,
                LocalizedText.UninstallConfirmPrompt(_language, _initialArgs.InstallDir, _purgeMods),
                $"{ProductIdentity.DisplayName} Uninstaller",
                NativeMethods.MbYesNo | NativeMethods.MbIconWarning | NativeMethods.MbDefButton2);
            if (confirmUninstall != NativeMethods.IdYes)
            {
                return;
            }
        }

        UninstallOptions options = new(_initialArgs.InstallDir, _purgeMods, _purgePlayerData);
        this.BeginExecute(options);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Background uninstall errors are surfaced in the Win32 wizard.")]
    private void BeginExecute(UninstallOptions options)
    {
        _isUninstalling = true;
        _currentStep = StepUninstalling;
        _hoveredId = HitNone;
        _pressedId = HitNone;
        _focusedId = HitBtnCancel;
        lock (_stateLock)
        {
            _stage = DeploymentStage.Preparing;
            _statusText = LocalizedText.Preparing(_language);
            _detailText = string.Empty;
            _progress = 0.05;
            _errorMessage = null;
        }

        this.InvalidateWindow();
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        CancellationToken ct = _cts.Token;

        Progress<DeploymentProgress> progress = new(update =>
        {
            lock (_stateLock)
            {
                _stage = update.Stage;
                _statusText = update.Status;
                _detailText = update.Detail;
                _progress = Math.Clamp(update.Fraction, 0d, 1d);
            }

            if (_hwnd != 0)
            {
                _ = NativeMethods.PostMessageW(_hwnd, WmAppProgress, 0, 0);
            }
        });

        _ = Task.Run(async () =>
        {
            try
            {
                await _workflow.UninstallAsync(options, _language, progress, ct).ConfigureAwait(false);
                if (_hwnd != 0)
                {
                    _ = NativeMethods.PostMessageW(_hwnd, WmAppFinished, 0, 0);
                }
            }
            catch (OperationCanceledException)
            {
                _exitCode = 1;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                lock (_stateLock)
                {
                    _errorMessage = LocalizedText.FormatError(ex, _language);
                }

                if (_hwnd != 0)
                {
                    _ = NativeMethods.PostMessageW(_hwnd, WmAppFailed, 0, 0);
                }
            }
        }, CancellationToken.None);
    }

    private void DestroyFonts()
    {
        DeleteFont(ref _titleFont);
        DeleteFont(ref _subtitleFont);
        DeleteFont(ref _bodyFont);
        DeleteFont(ref _boldFont);
        DeleteFont(ref _smallFont);
        _fontDpi = 0;
    }

    private static void DeleteFont(ref nint font)
    {
        if (font != 0)
        {
            _ = NativeMethods.DeleteObject(font);
            font = 0;
        }
    }

    private void InvalidateWindow()
    {
        if (_hwnd != 0)
        {
            _ = NativeMethods.InvalidateRect(_hwnd, 0, bErase: 0);
        }
    }
}
