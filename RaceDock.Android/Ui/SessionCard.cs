// SPDX-License-Identifier: GPL-3.0-or-later
using Android.Views;
using Android.Widget;
using RaceDock.Core.Presentation;

namespace RaceDock.Mobile.Ui;

/// <summary>One published session, on the schedule and on the idle Live screen.</summary>
internal static class SessionCard
{
    public static View Create(ViewGroup parent) =>
        LayoutInflater.From(parent.Context)!.Inflate(Resource.Layout.item_session, parent, false)!;

    public static void Bind(View view, RaceDockScheduleItem item)
    {
        Look.SetChampionship(view.FindViewById<ImageView>(Resource.Id.mark)!, item.Championship);
        view.FindViewById<TextView>(Resource.Id.@event)!.Text = item.Event.Length > 0 ? item.Event : item.ChampionshipName;
        view.FindViewById<TextView>(Resource.Id.details)!.Text = item.Subtitle.Length > 0 ? item.Subtitle : item.ChampionshipName;
        // A calendar can publish a date without a time; the date then takes the prominent line.
        view.FindViewById<TextView>(Resource.Id.time)!.Text = item.Time.Length > 0 ? item.Time : item.Date;
        var second = item.Time.Length > 0 ? item.Date : item.Lead;
        // A date more than a week away is its own lead time, and need not be said twice.
        if (item.Time.Length == 0 && second == item.Date) second = "Time to be confirmed";
        view.FindViewById<TextView>(Resource.Id.date)!.Text = second;
        view.ContentDescription = item.Tooltip;
    }
}
