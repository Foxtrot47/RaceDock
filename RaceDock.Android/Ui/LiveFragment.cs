// SPDX-License-Identifier: GPL-3.0-or-later
using Android.OS;
using Android.Views;
using Android.Widget;
using AndroidX.RecyclerView.Widget;
using Google.Android.Material.Tabs;
using RaceDock.Core.Presentation;
using Fragment = AndroidX.Fragment.App.Fragment;

namespace RaceDock.Mobile.Ui;

/// <summary>The live classification, or the next session while nothing is on track.</summary>
public sealed class LiveFragment : Fragment
{
    private ClassificationAdapter? _adapter;
    private ColumnPlan? _plan;
    private string _feeds = "";
    private bool _bindingFeeds;
    private NetworkWatch? _network;

    // Not passed to the base constructor: Android recreates a fragment through its Java constructor, which would
    // lose the layout and leave the screen blank after a rotation.
    public override View? OnCreateView(LayoutInflater inflater, ViewGroup? container, Bundle? savedInstanceState) =>
        inflater.Inflate(Resource.Layout.fragment_live, container, false);

    public override void OnViewCreated(View view, Bundle? savedInstanceState)
    {
        base.OnViewCreated(view, savedInstanceState);
        Look.InsetTop(Find<View>(Resource.Id.app_bar));
        // A sideways phone is short, so the event scrolls away there and leaves the room to the classification.
        if (Resources.Configuration!.Orientation == Android.Content.Res.Orientation.Landscape)
            ((Google.Android.Material.AppBar.AppBarLayout.LayoutParams)Find<View>(Resource.Id.header).LayoutParameters!).ScrollFlags =
                Google.Android.Material.AppBar.AppBarLayout.LayoutParams.ScrollFlagScroll |
                Google.Android.Material.AppBar.AppBarLayout.LayoutParams.ScrollFlagEnterAlways;
        _adapter = new ClassificationAdapter();
        _plan = null;
        _feeds = "";
        var list = Find<RecyclerView>(Resource.Id.list);
        list.SetLayoutManager(new LinearLayoutManager(Context));
        // Live values change in place; animating every change would make the list flicker.
        list.SetItemAnimator(null);
        list.SetAdapter(_adapter);
        list.HasFixedSize = true;
        list.LayoutChange += (_, e) => { if (e.Right - e.Left != e.OldRight - e.OldLeft) list.Post(Draw); };
        Find<TabLayout>(Resource.Id.feeds).TabSelected += (_, e) =>
        {
            if (_bindingFeeds || e.Tab?.Tag is not Java.Lang.String championship) return;
            _ = SessionHost.CommandAsync("flyoutFeed", championship.ToString());
            Find<RecyclerView>(Resource.Id.list).ScrollToPosition(0);
        };
    }

    public override void OnStart()
    {
        base.OnStart();
        SessionHost.Changed += Draw;
        _network = new NetworkWatch(RequireContext(), Draw);
        _network.Start();
        Draw();
    }

    public override void OnStop()
    {
        SessionHost.Changed -= Draw;
        _network?.Stop();
        _network = null;
        base.OnStop();
    }

    private T Find<T>(int id) where T : View => View!.FindViewById<T>(id)!;

    private void Draw()
    {
        if (View is null || _adapter is null) return;
        var state = SessionHost.Flyout;
        var live = state.Mode == "live";
        DrawHeader(state, live);
        DrawFeeds(state, live);

        var list = Find<RecyclerView>(Resource.Id.list);
        list.Visibility = live ? ViewStates.Visible : ViewStates.Gone;
        Find<View>(Resource.Id.columns).Visibility = live ? ViewStates.Visible : ViewStates.Gone;
        Find<View>(Resource.Id.idle).Visibility = live ? ViewStates.Gone : ViewStates.Visible;
        if (!live)
        {
            DrawIdle();
            return;
        }
        // The list has no width until its first layout, which draws again.
        if (View.Width == 0) { View.Post(Draw); return; }
        var plan = ColumnPlan.Create(Context!, state, View.Width);
        if (_plan?.Key != plan.Key) DrawColumns(state, plan);
        _plan = plan;
        _adapter.Show(state, plan);
    }

    private void DrawHeader(RaceDockFlyoutState state, bool live)
    {
        var mark = Find<ImageView>(Resource.Id.series_mark);
        mark.Visibility = live && state.Championship is not null ? ViewStates.Visible : ViewStates.Gone;
        if (state.Championship is { } championship) Look.SetChampionship(mark, championship);
        Find<TextView>(Resource.Id.title).Text = live
            ? state.Event is { Length: > 0 } name ? name : state.Title
            : GetString(Resource.String.nothing_live);
        var subtitle = Find<TextView>(Resource.Id.subtitle);
        subtitle.Text = live
            ? string.Join(" · ", new[] { state.Session, state.Circuit == state.Event ? null : state.Circuit, state.Progress }
                .Where(part => !string.IsNullOrWhiteSpace(part)).Distinct())
            : "";
        subtitle.Visibility = subtitle.Text!.Length > 0 ? ViewStates.Visible : ViewStates.Gone;

        var (text, background, foreground) = Badge(state, live);
        var badge = Find<TextView>(Resource.Id.badge);
        badge.Visibility = text.Length > 0 ? ViewStates.Visible : ViewStates.Gone;
        if (text.Length == 0 || badge.Text == text) return;
        badge.Text = text;
        badge.SetTextColor(Look.Parse(foreground));
        badge.Background = Look.Rounded(Look.Parse(background), Context!.Dp(100));
    }

    /// <summary>One badge, for the most important thing: a lost feed, the finish, a flag, or that this is not real timing.</summary>
    private (string Text, string Background, string Foreground) Badge(RaceDockFlyoutState state, bool live)
    {
        if (_network is { Online: false }) return Neutral("Offline");
        if (!live) return ("", "", "");
        if (state.Connection is "Stale" or "Faulted" or "Disconnected" && !state.Finished) return Neutral("Reconnecting");
        if (state.Finished) return ("Finished", "#E8E8E8", "#000000");
        if (state.TrackLabel is { Length: > 0 } flag && state.TrackCondition != "Unknown")
            return (Sentence(flag), state.TrackColor ?? "#5C606A", state.TrackTextColor ?? "#FFFFFF");
        return state.ViewMode switch
        {
            "live" => ("", "", ""),
            "scenario" => Neutral("Test"),
            _ => Neutral("Replay")
        };

        static (string, string, string) Neutral(string text) => (text, "#5C606A", "#FFFFFF");
    }

    /// <summary>"SAFETY CAR" as "Safety car", leaving the abbreviations in capitals.</summary>
    private static string Sentence(string label)
    {
        if (label is "VSC" or "FCY") return label;
        if (label.StartsWith("VSC ", StringComparison.Ordinal)) return "VSC " + label[4..].ToLowerInvariant();
        return label[..1] + label[1..].ToLowerInvariant();
    }

    private void DrawFeeds(RaceDockFlyoutState state, bool live)
    {
        var tabs = Find<TabLayout>(Resource.Id.feeds);
        // Core offers a tab even when there is only one feed; a phone has no use for a single tab.
        var feeds = live && state.Feeds.Count > 1 ? state.Feeds : [];
        var shown = feeds.ToList().FindIndex(feed => feed.Championship == state.Championship);
        var key = string.Join('|', feeds.Select(feed => $"{feed.Championship}:{feed.Finished}"));
        tabs.Visibility = feeds.Count > 0 ? ViewStates.Visible : ViewStates.Gone;
        _bindingFeeds = true;
        if (key != _feeds)
        {
            _feeds = key;
            tabs.RemoveAllTabs();
            foreach (var feed in feeds)
            {
                var tab = tabs.NewTab();
                tab.SetTag(new Java.Lang.String(feed.Championship));
                tab.SetText(feed.Label);
                tab.SetContentDescription(feed.Tooltip);
                tabs.AddTab(tab, false);
            }
        }
        if (shown >= 0 && tabs.SelectedTabPosition != shown) tabs.SelectTab(tabs.GetTabAt(shown));
        _bindingFeeds = false;
    }

    private void DrawColumns(RaceDockFlyoutState state, ColumnPlan plan)
    {
        var context = Context!;
        var columns = Find<LinearLayout>(Resource.Id.columns);
        var side = context.Dp(ColumnPlan.SidePadding);
        columns.SetPadding(side, columns.PaddingTop, side, columns.PaddingBottom);
        columns.RemoveAllViews();
        Add("Pos", context.TextDp(ColumnPlan.PositionWidth), GravityFlags.Start);
        if (plan.Logos) Add("", context.Dp(ColumnPlan.LogoWidth), GravityFlags.Start);
        Add("Driver", 0, GravityFlags.Start);
        foreach (var column in plan.Inline)
        {
            var width = ColumnPlan.Width(context, column, state.SplitPoints.Count, plan.AgeGrid);
            // Sectors and splits hold several values, so each one gets its own heading.
            string[] headings = column.Key == "sectors" ? ["S1", "S2", "S3"]
                : column.Key == "splits" ? [.. state.SplitPoints.Select(point => point.Label)]
                : [Headings.For(column)];
            foreach (var heading in headings) Add(heading, width / headings.Length, GravityFlags.Center);
        }
        if (plan.Expands) Add("", context.Dp(ColumnPlan.ExpanderWidth), GravityFlags.Center);

        void Add(string text, int width, GravityFlags gravity)
        {
            var label = Look.Label(context, Resource.Style.TextAppearance_Material3_LabelSmall, gravity);
            label.Text = text;
            label.SetTextColor(context.ThemeColor(Resource.Attribute.colorOnSurfaceVariant));
            columns.AddView(label, new LinearLayout.LayoutParams(width, ViewGroup.LayoutParams.WrapContent, width == 0 ? 1 : 0));
        }
    }

    private void DrawIdle()
    {
        var next = SessionHost.Schedule.FirstOrDefault();
        var card = Find<FrameLayout>(Resource.Id.idle_card);
        Find<View>(Resource.Id.idle_title).Visibility = next is null ? ViewStates.Gone : ViewStates.Visible;
        card.Visibility = next is null ? ViewStates.Gone : ViewStates.Visible;
        Find<TextView>(Resource.Id.idle_message).Text = next is not null
            ? "Timing opens here when the session starts."
            : GetString(SessionHost.ScheduleSettled ? Resource.String.schedule_empty : Resource.String.schedule_loading);
        if (next is null) return;
        if (card.ChildCount == 0) card.AddView(SessionCard.Create(card));
        SessionCard.Bind(card.GetChildAt(0)!, next);
    }
}
