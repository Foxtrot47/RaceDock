// SPDX-License-Identifier: GPL-3.0-or-later
using Android.OS;
using Android.Views;
using Android.Widget;

namespace RaceDock.Mobile.Ui;

public sealed class ScheduleFragment : PageFragment
{
    private readonly Handler _clock = new(Looper.MainLooper!);
    private readonly List<View> _cards = [];
    private TextView? _message;

    protected override string Title => "Schedule";

    protected override void Build()
    {
        _cards.Clear();
        _message = Look.Label(Context!, Resource.Style.TextAppearance_Material3_BodyMedium, GravityFlags.Start);
        _message.SetMaxLines(10);
        _message.SetPadding(Context!.Dp(16), Context!.Dp(8), Context!.Dp(16), Context!.Dp(8));
        Page.AddView(_message);
    }

    public override void OnStart()
    {
        base.OnStart();
        SessionHost.Changed += Draw;
        _ = SessionHost.CommandAsync("refreshSchedule");
        Tick();
    }

    public override void OnStop()
    {
        SessionHost.Changed -= Draw;
        _clock.RemoveCallbacksAndMessages(null);
        base.OnStop();
    }

    /// <summary>Lead times count down even when nothing else changes.</summary>
    private void Tick()
    {
        Draw();
        _clock.PostDelayed(Tick, 30_000);
    }

    private void Draw()
    {
        if (View is null || _message is null) return;
        var schedule = SessionHost.Schedule;
        _message.Visibility = schedule.Count == 0 ? ViewStates.Visible : ViewStates.Gone;
        _message.SetText(SessionHost.ScheduleSettled ? Resource.String.schedule_empty : Resource.String.schedule_loading);
        while (_cards.Count > schedule.Count)
        {
            Page.RemoveView(_cards[^1]);
            _cards.RemoveAt(_cards.Count - 1);
        }
        for (var index = 0; index < schedule.Count; index++)
        {
            if (index == _cards.Count)
            {
                var card = SessionCard.Create(Page);
                var margins = (ViewGroup.MarginLayoutParams)card.LayoutParameters!;
                margins.SetMargins(Context!.Dp(16), Context!.Dp(4), Context!.Dp(16), Context!.Dp(4));
                Page.AddView(card);
                _cards.Add(card);
            }
            SessionCard.Bind(_cards[index], schedule[index]);
        }
    }
}
