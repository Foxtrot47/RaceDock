// SPDX-License-Identifier: GPL-3.0-or-later
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using RaceDock.Core.Presentation;

namespace RaceDock.Mobile.Ui;

/// <summary>
/// One classified entry. The cells are built once for a <see cref="ColumnPlan"/> and only have their values
/// replaced afterwards, because a live row changes several times a second.
/// </summary>
internal sealed class ClassificationRowView : LinearLayout
{
    private readonly TextView _position;
    private readonly GradientDrawable _positionShape;
    private readonly ImageView _logo;
    private readonly TextView _name;
    private readonly TextView _team;
    private readonly TextView _status;
    private readonly ImageView? _expander;
    private readonly FlowLayout? _details;
    private readonly List<Action<RaceDockRow>> _cells = [];
    private readonly List<Action<RaceDockRow>> _detailCells = [];
    private readonly ColumnPlan _plan;

    public ClassificationRowView(Context context, ColumnPlan plan, IReadOnlyList<RaceDockSplitPoint> splits) : base(context)
    {
        _plan = plan;
        Orientation = Orientation.Vertical;
        LayoutParameters = new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
        var side = context.Dp(ColumnPlan.SidePadding);

        var main = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        main.SetGravity(GravityFlags.CenterVertical);
        main.SetMinimumHeight(context.Dp(plan.Compact ? 48 : 56));
        main.SetPadding(side, context.Dp(4), side, context.Dp(4));
        AddView(main, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        _positionShape = new GradientDrawable(GradientDrawable.Orientation.LeftRight, [0, 0]);
        _positionShape.SetCornerRadius(context.Dp(8));
        _position = Look.Label(context, Resource.Style.TextAppearance_Material3_LabelLarge);
        _position.SetTextColor(Color.White);
        _position.Background = _positionShape;
        main.AddView(_position, new LayoutParams(context.TextDp(ColumnPlan.PositionWidth - 6), context.TextDp(28)) { RightMargin = context.TextDp(6) });

        _logo = new ImageView(context) { Visibility = plan.Logos ? ViewStates.Visible : ViewStates.Gone };
        _logo.SetScaleType(ImageView.ScaleType.FitCenter);
        main.AddView(_logo, new LayoutParams(context.Dp(24), context.Dp(24)) { RightMargin = context.Dp(ColumnPlan.LogoWidth - 24) });

        var driver = new LinearLayout(context) { Orientation = Orientation.Vertical };
        main.AddView(driver, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1) { RightMargin = context.Dp(4) });
        _name = Look.Label(context, Resource.Style.TextAppearance_Material3_BodyLarge, GravityFlags.Start);
        _name.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
        driver.AddView(_name);
        // The badge shares the team's line, which can lose a few letters more easily than the name can.
        var second = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        second.SetGravity(GravityFlags.CenterVertical);
        driver.AddView(second);
        _status = Look.Label(context, Resource.Style.TextAppearance_Material3_LabelSmall);
        _status.SetPadding(context.Dp(5), context.Dp(1), context.Dp(5), context.Dp(1));
        second.AddView(_status, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { RightMargin = context.Dp(4) });
        _team = Look.Label(context, Resource.Style.TextAppearance_Material3_BodySmall, GravityFlags.Start);
        _team.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
        _team.SetTextColor(context.ThemeColor(Resource.Attribute.colorOnSurfaceVariant));
        second.AddView(_team);

        foreach (var column in plan.Inline)
            main.AddView(Cell(column, splits, _cells),
                new LayoutParams(ColumnPlan.Width(context, column, splits.Count, plan.AgeGrid), ViewGroup.LayoutParams.WrapContent));

        if (!plan.Expands) return;
        _expander = new ImageView(context);
        _expander.SetImageResource(Resource.Drawable.ic_expand);
        _expander.SetScaleType(ImageView.ScaleType.Center);
        main.AddView(_expander, new LayoutParams(context.Dp(ColumnPlan.ExpanderWidth), context.Dp(24)));

        _details = new FlowLayout(context, context.Dp(16), context.Dp(8)) { Visibility = ViewStates.Gone };
        _details.SetPadding(side + context.TextDp(ColumnPlan.PositionWidth) + (plan.Logos ? context.Dp(ColumnPlan.LogoWidth) : 0), 0, side, context.Dp(12));
        AddView(_details, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        foreach (var column in plan.Details)
        {
            var block = new LinearLayout(context) { Orientation = Orientation.Vertical };
            var title = Look.Label(context, Resource.Style.TextAppearance_Material3_LabelSmall, GravityFlags.Start);
            title.Text = Headings.For(column);
            title.SetTextColor(context.ThemeColor(Resource.Attribute.colorOnSurfaceVariant));
            block.AddView(title);
            block.AddView(Cell(column, splits, _detailCells, GravityFlags.Start));
            _details.AddView(block);
        }

        // The whole row opens its details; a row without any is not a control.
        var ripple = new Android.Util.TypedValue();
        context.Theme!.ResolveAttribute(Android.Resource.Attribute.SelectableItemBackground, ripple, true);
        SetBackgroundResource(ripple.ResourceId);
        Focusable = true;
    }

    public void Bind(RaceDockRow row, bool expanded)
    {
        var context = Context!;
        _position.Text = row.PositionLabel;
        _positionShape.SetColors([Look.Parse(row.PositionColorStart), Look.Parse(row.PositionColorEnd)]);
        if (_plan.Logos)
            Look.SetManufacturer(_logo, row.ManufacturerLogo, row.ManufacturerLogoDark, row.ManufacturerLogoColor, row.ManufacturerLogoPreserveColors);
        _name.Text = _plan.Compact && row.ShortName.Length > 0 ? row.ShortName : row.Name.Length > 0 ? row.Name : row.Code;
        _team.Text = row.Team;
        _team.Visibility = !_plan.Compact && row.Team.Length > 0 ? ViewStates.Visible : ViewStates.Gone;
        var status = row.Status?.Text ?? "";
        _status.Visibility = status.Length > 0 ? ViewStates.Visible : ViewStates.Gone;
        if (status.Length > 0)
        {
            _status.Text = status;
            _status.Background = Look.Rounded(Look.Parse(row.Status!.Color), context.Dp(4));
        }
        Alpha = (float)row.Opacity;
        foreach (var cell in _cells) cell(row);
        if (_details is not null)
        {
            _details.Visibility = expanded ? ViewStates.Visible : ViewStates.Gone;
            _expander!.Rotation = expanded ? 180 : 0;
            if (expanded)
                foreach (var cell in _detailCells) cell(row);
            AndroidX.Core.View.ViewCompat.SetStateDescription(this, expanded ? "Expanded" : "Collapsed");
        }
        ContentDescription = Describe(row);
    }

    private View Cell(RaceDockColumn column, IReadOnlyList<RaceDockSplitPoint> splits, List<Action<RaceDockRow>> binders,
        GravityFlags gravity = GravityFlags.Center)
    {
        var context = Context!;
        switch (column.Key)
        {
            case "sectors":
            {
                var line = new LinearLayout(context) { Orientation = Orientation.Horizontal };
                for (var index = 0; index < 3; index++)
                {
                    var sector = index;
                    var block = new LinearLayout(context) { Orientation = Orientation.Vertical };
                    var time = Look.Label(context, Resource.Style.TextAppearance_Material3_BodyMedium);
                    var strip = new SegmentStrip(context);
                    block.AddView(time, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
                    block.AddView(strip, new LayoutParams(ViewGroup.LayoutParams.MatchParent, context.Dp(3)) { TopMargin = context.Dp(2) });
                    line.AddView(block, new LayoutParams(context.TextDp(56), ViewGroup.LayoutParams.WrapContent) { LeftMargin = context.TextDp(3), RightMargin = context.TextDp(3) });
                    binders.Add(row =>
                    {
                        var value = sector < row.Sectors.Count ? row.Sectors[sector] : null;
                        time.Text = value?.Value ?? "—";
                        time.SetTextColor(value is null or { State: "none" }
                            ? context.ThemeColor(Resource.Attribute.colorOnSurface) : context.Readable(value.Color));
                        strip.SetSegments(value?.MiniSectors);
                    });
                }
                return line;
            }
            case "splits":
            {
                var line = new LinearLayout(context) { Orientation = Orientation.Horizontal };
                for (var index = 0; index < splits.Count; index++)
                {
                    var split = index;
                    var time = Look.Label(context, Resource.Style.TextAppearance_Material3_BodyMedium);
                    line.AddView(time, new LayoutParams(context.TextDp(62), ViewGroup.LayoutParams.WrapContent));
                    binders.Add(row => time.Text = split < row.Splits.Count ? row.Splits[split].Value : "—");
                }
                return line;
            }
            case "tyre":
                return TyreCell(binders, gravity);
            case "energy":
            {
                var block = new LinearLayout(context) { Orientation = Orientation.Vertical };
                var value = Look.Label(context, Resource.Style.TextAppearance_Material3_BodyMedium);
                var strip = new SegmentStrip(context);
                block.AddView(value, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
                block.AddView(strip, new LayoutParams(context.TextDp(48), context.Dp(4)) { TopMargin = context.Dp(2), Gravity = GravityFlags.CenterHorizontal });
                binders.Add(row =>
                {
                    value.Text = row.Energy?.Text ?? "—";
                    value.SetTextColor(row.Energy?.Available == true ? context.Readable(row.Energy.Color)
                        : context.ThemeColor(Resource.Attribute.colorOnSurfaceVariant));
                    strip.SetLevel(row.Energy?.Percent, row.Energy?.Color);
                });
                return block;
            }
            default:
            {
                var value = Look.Label(context, Resource.Style.TextAppearance_Material3_BodyMedium, gravity);
                binders.Add(row =>
                {
                    value.Text = column.Key switch
                    {
                        "gap" => row.Gap,
                        "interval" => row.Interval,
                        "lapTime" => row.LapTime,
                        "category" => row.Category,
                        _ => null
                    } ?? "—";
                    if (column.Key == "lapTime")
                        value.SetTextColor(row.IsLapTimeFastest ? context.Readable("#C457FF")
                            : context.ThemeColor(Resource.Attribute.colorOnSurface));
                });
                return value;
            }
        }
    }

    private View TyreCell(List<Action<RaceDockRow>> binders, GravityFlags gravity)
    {
        var context = Context!;
        var holder = new FrameLayout(context);
        var badge = Badge();
        holder.AddView(badge, new FrameLayout.LayoutParams(context.TextDp(38), context.TextDp(24)) { Gravity = gravity | GravityFlags.CenterVertical });
        // Endurance cars report an age for each wheel, laid out as on the car: front axle above rear.
        var axles = new LinearLayout(context) { Orientation = Orientation.Vertical };
        holder.AddView(axles, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { Gravity = gravity | GravityFlags.CenterVertical });
        var wheels = new TextView[4];
        for (var axle = 0; axle < 2; axle++)
        {
            var line = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            axles.AddView(line);
            for (var side = 0; side < 2; side++)
            {
                wheels[axle * 2 + side] = Badge();
                line.AddView(wheels[axle * 2 + side], new LayoutParams(context.TextDp(28), context.TextDp(18)) { RightMargin = context.Dp(1), BottomMargin = context.Dp(1) });
            }
        }
        binders.Add(row =>
        {
            var tyre = row.Tyre;
            badge.Visibility = tyre is { ShowAges: true } ? ViewStates.Gone : ViewStates.Visible;
            axles.Visibility = tyre is { ShowAges: true } ? ViewStates.Visible : ViewStates.Gone;
            if (tyre is null)
            {
                badge.Text = "—";
                badge.Background = null;
                badge.SetTextColor(context.ThemeColor(Resource.Attribute.colorOnSurface));
                return;
            }
            if (!tyre.ShowAges)
            {
                Paint(badge, tyre.Letter + (tyre.Age is { } age ? $" {age}" : ""), tyre.Color);
                return;
            }
            for (var index = 0; index < wheels.Length; index++)
            {
                var wheel = index < tyre.Wheels.Count ? tyre.Wheels[index] : new RaceDockTyreWheel();
                Paint(wheels[index], (wheel.Compound is { Length: > 0 } compound ? compound[..1].ToUpperInvariant() : "·") + wheel.Age, wheel.Color);
            }
        });
        return holder;

        TextView Badge() => Look.Label(context, Resource.Style.TextAppearance_Material3_LabelSmall);

        void Paint(TextView view, string text, string color)
        {
            var fill = Look.Parse(color);
            view.Text = text;
            view.Background = Look.Rounded(fill, context.Dp(6));
            view.SetTextColor(Core.TaskbarContrast.PrefersBlackText(fill.R, fill.G, fill.B) ? Color.Black : Color.White);
        }
    }

    /// <summary>The row as a sentence for TalkBack, which cannot read a grid of small cells usefully.</summary>
    private static string Describe(RaceDockRow row)
    {
        List<string?> parts =
        [
            $"Position {row.PositionLabel}", row.Name.Length > 0 ? row.Name : row.Code, row.Team,
            row.Status?.Text switch { "PIT" => "in the pits", "RET" => "retired", "STOP" => "stopped", null or "" => null, var other => other },
            Value("gap", row.Gap), Value("interval", row.Interval), Value("lap time", row.LapTime),
            row.IsLapTimeFastest ? "fastest lap" : null,
            row.Tyre is { ShowAges: false, Compound.Length: > 0 } tyre ? $"{tyre.Compound.ToLowerInvariant()} tyres{(tyre.Age is { } age ? $", {age} laps old" : "")}" : null,
            row.Energy is { Available: true } energy ? $"energy {energy.Text}" : null
        ];
        return string.Join(", ", parts.Where(part => !string.IsNullOrEmpty(part)));

        static string? Value(string name, string? value) => value is null or "—" ? null : value == "LEADER" ? "leader" : $"{name} {value}";
    }
}

/// <summary>Column headings, in sentence case rather than the desktop's capitals.</summary>
internal static class Headings
{
    public static string For(RaceDockColumn column) => column.Key switch
    {
        "gap" => "Gap",
        "interval" => "Interval",
        "lapTime" => column.Label switch { "TIME" => "Time", "LAST" => "Last lap", _ => "Best lap" },
        "tyre" => "Tyres",
        "category" => column.Label switch { "CLASS" => "Class", "PO" => "Playoff", _ => "Lap" },
        "energy" => "Energy",
        "sectors" => "Sectors",
        "splits" => "Splits",
        _ => column.Label
    };
}
