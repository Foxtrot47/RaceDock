// SPDX-License-Identifier: GPL-3.0-or-later
using Android.Content;
using RaceDock.Core.Presentation;

namespace RaceDock.Mobile.Ui;

/// <summary>
/// Decides which of the user's columns fit beside the driver. A phone held upright uses the short form: driver codes
/// without teams, and only the columns that fit. Held sideways it shows full names, and any column that still does not
/// fit moves to the row's expanded details. Status is not a column here: it is a badge under the name.
/// </summary>
internal sealed class ColumnPlan
{
    public const float SidePadding = 12;
    public const float PositionWidth = 34;
    public const float LogoWidth = 32;
    public const float ExpanderWidth = 24;
    private const float DriverWidth = 112;
    private const float CodeWidth = 48;
    private const float NumberedCodeWidth = 84;

    private ColumnPlan(IReadOnlyList<RaceDockColumn> inline, IReadOnlyList<RaceDockColumn> details, bool logos, bool compact, bool ageGrid, string key) =>
        (Inline, Details, Logos, Compact, AgeGrid, Key) = (inline, details, logos, compact, ageGrid, key);

    public IReadOnlyList<RaceDockColumn> Inline { get; }
    public IReadOnlyList<RaceDockColumn> Details { get; }
    public bool Logos { get; }
    public bool Compact { get; }
    /// <summary>The series reports an age for each wheel, which needs a wider tyre cell.</summary>
    public bool AgeGrid { get; }
    /// <summary>Whether tapping a row has anything more to show.</summary>
    public bool Expands => !Compact && Details.Count > 0;
    /// <summary>Equal keys mean rows can be reused without rebuilding their cells.</summary>
    public string Key { get; }

    public static ColumnPlan Create(Context context, RaceDockFlyoutState state, int width)
    {
        var columns = state.Columns.Where(column => column.Visible && column.Key != "status").ToList();
        var ageGrid = state.Rows.Any(row => row.Tyre?.ShowAges == true);
        var compact = context.Resources!.Configuration!.Orientation != Android.Content.Res.Orientation.Landscape;
        var numbered = state.Rows.Any(row => row.ShortName.StartsWith('#'));
        var driver = !compact ? DriverWidth : numbered ? NumberedCodeWidth : CodeWidth;
        var room = width - context.Dp(SidePadding * 2) - context.TextDp(PositionWidth) - context.TextDp(driver)
            - (state.ShowManufacturerLogos ? context.Dp(LogoWidth) : 0);
        var total = columns.Sum(column => Width(context, column, state.SplitPoints.Count, ageGrid));
        if (!compact && total > room) room -= context.Dp(ExpanderWidth);

        List<RaceDockColumn> inline = [], details = [];
        foreach (var column in columns)
        {
            var needed = Width(context, column, state.SplitPoints.Count, ageGrid);
            if (needed <= room)
            {
                room -= needed;
                inline.Add(column);
            }
            else details.Add(column);
        }
        var key = string.Join(',', inline.Select(Describe)) + '|' + string.Join(',', details.Select(Describe)) +
            $"|{state.ShowManufacturerLogos}|{ageGrid}|{state.SplitPoints.Count}|{compact}";
        return new ColumnPlan(inline, details, state.ShowManufacturerLogos, compact, ageGrid, key);

        static string Describe(RaceDockColumn column) => column.Key + ":" + column.Label;
    }

    public static int Width(Context context, RaceDockColumn column, int splits, bool ageGrid) => context.TextDp(column.Key switch
    {
        "gap" or "interval" => 70,
        "lapTime" => 72,
        "tyre" => ageGrid ? 64 : 48,
        "category" => 48,
        "energy" => 60,
        "sectors" => 186,
        "splits" => Math.Max(1, splits) * 62,
        _ => 64
    });
}
