// SPDX-License-Identifier: GPL-3.0-or-later
using Android.OS;
using RaceDock.Core;
using RaceDock.Core.Presentation;
using OperationCanceledException = System.OperationCanceledException;
using SystemClock = Android.OS.SystemClock;

namespace RaceDock.Mobile;

/// <summary>
/// Owns the one <see cref="RaceDockSession"/> in the process. Feeds run while something holds the host and stop
/// shortly after the last holder lets go, so closing the app closes its connections. Main thread only, apart
/// from the session's own notifications.
/// </summary>
internal static class SessionHost
{
    /// <summary>Long enough to survive a rotation or a trip to another app and back without reconnecting.</summary>
    private const long StopDelay = 10_000;
    /// <summary>Switching several series on or off in a row should restart the feeds once.</summary>
    private const long SettingsDelay = 600;

    private static readonly Handler Main = new(Looper.MainLooper!);
    private static readonly SemaphoreSlim Lifecycle = new(1, 1);
    private static readonly Action StopAction = Stop;
    private static readonly Action SettingsAction = () => _ = FlushSettingsAsync();
    private static RaceDockSession? _session;
    private static UserSettings? _draft;
    private static long _startedAt;
    private static int _holders;
    private static int _changePending;

    /// <summary>Raised on the main thread when there is new state to draw.</summary>
    public static event Action? Changed;

    public static RaceDockFlyoutState Flyout => _session?.Flyout ?? new();
    public static IReadOnlyList<RaceDockScheduleItem> Schedule => _session?.Schedule ?? [];
    public static UserSettings Settings => _draft ?? _session?.Settings ?? new UserSettings().Normalize();
    public static bool Scenario => _session?.Scenario is not null;

    /// <summary>Whether the calendars have had time to answer, so an empty schedule can be called empty.</summary>
    public static bool ScheduleSettled => SystemClock.ElapsedRealtime() - _startedAt > 16_000;

#if DEBUG
    /// <summary>A RaceDock.FeedServer address to use instead of the providers.</summary>
    public static Uri? FeedServer { get; set; }
#endif

    public static void Acquire()
    {
        _holders++;
        Main.RemoveCallbacks(StopAction);
        if (_session is not null) return;
        var session = new RaceDockSession();
        _session = session;
        _startedAt = SystemClock.ElapsedRealtime();
        session.StateChanged += NotifyChanged;
        _ = Task.Run(() => StartAsync(session));
    }

    public static void Release()
    {
        if (_holders == 0 || --_holders > 0) return;
        Main.PostDelayed(StopAction, StopDelay);
    }

    /// <summary>Changes the settings now and saves them once the user has stopped changing them.</summary>
    public static void Edit(Func<UserSettings, UserSettings> change)
    {
        _draft = change(Settings);
        Main.RemoveCallbacks(SettingsAction);
        Main.PostDelayed(SettingsAction, SettingsDelay);
        NotifyChanged();
    }

    public static Task CommandAsync(string command, string? argument = null)
    {
        var session = _session;
        return session is null ? Task.CompletedTask : Task.Run(() => session.CommandAsync(command, argument));
    }

    public static async Task SetScenarioAsync(bool enabled)
    {
        await CommandAsync("scenario", enabled ? "true" : "false");
        if (enabled) await CommandAsync("resume");
        NotifyChanged();
    }

    private static async Task StartAsync(RaceDockSession session)
    {
        // A session that is still closing owns the log and the settings file, so the next one waits for it.
        await Lifecycle.WaitAsync();
        try
        {
#if DEBUG
            if (FeedServer is { } server) await session.ConnectFeedServerAsync(server);
#endif
            // A pinned flyout is Core's name for what a phone screen needs: it stays on the series being read and
            // always offers the others, instead of rotating like the taskbar.
            await session.CommandAsync("flyoutPin", "true");
            await session.StartAsync();
        }
        catch (Exception exception) when (exception is ObjectDisposedException or OperationCanceledException) { }
        catch (Exception exception) { AppLog.Error("Android", "The timing session could not start.", exception); }
        finally { Lifecycle.Release(); }
        NotifyChanged();
    }

    private static void Stop()
    {
        if (_holders > 0 || _session is not { } session) return;
        var draft = _draft;
        _draft = null;
        _session = null;
        session.StateChanged -= NotifyChanged;
        Main.RemoveCallbacks(SettingsAction);
        _ = Task.Run(async () =>
        {
            await Lifecycle.WaitAsync();
            try
            {
                if (draft is not null) await session.ApplySettingsAsync(draft);
                await session.DisposeAsync();
            }
            catch (Exception exception) { AppLog.Warning("Android", "The timing session did not close cleanly.", exception); }
            finally { Lifecycle.Release(); }
        });
    }

    /// <summary>Saves a pending edit immediately, for a screen that is about to leave.</summary>
    public static async Task FlushSettingsAsync()
    {
        Main.RemoveCallbacks(SettingsAction);
        if (_draft is not { } draft || _session is not { } session) return;
        try { await Task.Run(() => session.ApplySettingsAsync(draft)); }
        catch (Exception exception) { AppLog.Error("Android", "The settings could not be applied.", exception); }
        // An edit made while this one was being applied is still waiting for its own turn.
        Main.Post(() => { if (ReferenceEquals(_draft, draft)) _draft = null; });
    }

    private static void NotifyChanged()
    {
        if (Interlocked.Exchange(ref _changePending, 1) == 1) return;
        Main.Post(() =>
        {
            Interlocked.Exchange(ref _changePending, 0);
            Changed?.Invoke();
        });
    }
}
