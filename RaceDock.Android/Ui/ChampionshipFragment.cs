// SPDX-License-Identifier: GPL-3.0-or-later
using Android.OS;
using Android.Widget;
using RaceDock.Core;

namespace RaceDock.Mobile.Ui;

/// <summary>How one series is displayed. Only what its feed can fill is offered.</summary>
public sealed class ChampionshipFragment : PageFragment
{
    private const string Key = "championship";

    private Championship Championship => Enum.Parse<Championship>(RequireArguments().GetString(Key)!);
    private ChampionshipDisplaySettings Stored => SessionHost.Settings.ChampionshipDisplay?.For(Championship) ?? new();
    protected override string Title => ChampionshipDisplay.FullName(Championship);

    public static ChampionshipFragment For(Championship championship)
    {
        var arguments = new Bundle();
        arguments.PutString(Key, championship.ToString());
        return new ChampionshipFragment { Arguments = arguments };
    }

    protected override void Build()
    {
        var championship = Championship;
        var display = Stored;
        var supported = Supported(championship);
        Toggle("Live timing", "Nothing is fetched while this is off", SessionHost.Settings.IsChampionshipEnabled(championship),
            enabled => SessionHost.Edit(current => current.WithChampionship(championship, enabled)));

        Heading("Classification");
        Slide("Entries", count => $"Show the leading {count}", Math.Clamp(display.FlyoutCompetitorCount / 5 * 5, 5, 40), 5, 40, 5,
            count => Edit(current => current with { FlyoutCompetitorCount = count }));
        if (supported.FlyoutShowTeamNames)
            Toggle("Team names", null, display.FlyoutShowTeamNames, on => Edit(current => current with { FlyoutShowTeamNames = on }));
        if (supported.FlyoutUseManufacturerLogos)
            Toggle("Logos", null, display.FlyoutUseManufacturerLogos, on => Edit(current => current with { FlyoutUseManufacturerLogos = on }));
        Toggle("Position colours", "Highlight the top five", display.FlyoutShowPositionColors,
            on => Edit(current => current with { FlyoutShowPositionColors = on }));
        if (supported.FlyoutShowSectorTimes)
            Toggle("Sectors from the best lap", "Off shows the current lap's sectors", display.FlyoutSectorTimeMode == SectorTimeMode.BestLap,
                on => Edit(current => current with { FlyoutSectorTimeMode = on ? SectorTimeMode.BestLap : SectorTimeMode.CurrentLast }));

        Heading("Columns");
        Row("Order", "Columns higher in this list get the space first. Turn the phone sideways to fit more.").Background = null;
        var columns = display.Normalize().FlyoutColumnOrder.Where(column => IsShown(supported, column)).ToList();
        for (var index = 0; index < columns.Count; index++)
        {
            var column = columns[index];
            var position = index;
            var name = Name(championship, column);
            var toggle = Toggle(name, null, IsShown(display, column), on => Edit(current => WithShown(current, column, on)));
            // Status is a badge beside the name, so it has no place in the order.
            if (column == FlyoutColumn.Status) continue;
            var controls = (LinearLayout)toggle.Parent!;
            var up = IconButton(Resource.Drawable.ic_up, $"Move {name} up", () => Move(columns, position, -1));
            var down = IconButton(Resource.Drawable.ic_down, $"Move {name} down", () => Move(columns, position, 1));
            up.Enabled = index > 0;
            down.Enabled = index < columns.Count - 1;
            controls.AddView(up, 0);
            controls.AddView(down, 1);
        }
    }

    private void Move(List<FlyoutColumn> columns, int index, int step)
    {
        var order = Stored.Normalize().FlyoutColumnOrder.ToList();
        // Swapped inside the full order, so columns this series does not have keep their places.
        var (from, to) = (order.IndexOf(columns[index]), order.IndexOf(columns[index + step]));
        (order[from], order[to]) = (order[to], order[from]);
        Edit(current => current with { FlyoutColumnOrder = order });
        Rebuild();
    }

    private void Edit(Func<ChampionshipDisplaySettings, ChampionshipDisplaySettings> change)
    {
        var championship = Championship;
        SessionHost.Edit(current =>
        {
            var profiles = current.ChampionshipDisplay ?? new ChampionshipDisplayProfiles();
            return current with { ChampionshipDisplay = profiles.With(championship, change(profiles.For(championship))) };
        });
    }

    /// <summary>Asks Core what survives when everything is switched on, so the capabilities live in one place.</summary>
    private static ChampionshipDisplaySettings Supported(Championship championship)
    {
        var everything = new ChampionshipDisplaySettings
        {
            FlyoutShowGaps = true, FlyoutShowSectorTimes = true, FlyoutShowSplitTimes = true
        };
        return new UserSettings { ChampionshipDisplay = new ChampionshipDisplayProfiles().With(championship, everything) }.DisplayFor(championship);
    }

    private static string Name(Championship championship, FlyoutColumn column) => column switch
    {
        FlyoutColumn.Gap => "Gap to leader",
        FlyoutColumn.Interval => "Interval",
        FlyoutColumn.LapTime => championship == Championship.WorldRallyChampionship ? "Stage time" : "Lap time",
        FlyoutColumn.Tyre => championship == Championship.WorldEnduranceChampionship ? "Tyre ages" : "Tyres",
        FlyoutColumn.Category => championship switch
        {
            Championship.WorldRallyChampionship or Championship.WorldEnduranceChampionship or Championship.GtWorldChallengeEurope or
                Championship.EuropeanLeMansSeries or Championship.MichelinLeMansCup or Championship.Imsa => "Class",
            Championship.NascarCup or Championship.NascarXfinity or Championship.NascarTrucks => "Playoff",
            _ => "Lap"
        },
        FlyoutColumn.Sectors => "Sector times",
        FlyoutColumn.Splits => "Stage splits",
        FlyoutColumn.Energy => "Energy",
        _ => "Status"
    };

    private static bool IsShown(ChampionshipDisplaySettings display, FlyoutColumn column) => column switch
    {
        FlyoutColumn.Gap => display.FlyoutShowGaps,
        FlyoutColumn.Interval => display.FlyoutShowIntervals,
        FlyoutColumn.LapTime => display.FlyoutShowLapTime,
        FlyoutColumn.Tyre => display.FlyoutShowTyre,
        FlyoutColumn.Category => display.FlyoutShowCategoryOrLap,
        FlyoutColumn.Sectors => display.FlyoutShowSectorTimes,
        FlyoutColumn.Splits => display.FlyoutShowSplitTimes,
        FlyoutColumn.Energy => display.FlyoutShowEnergy,
        _ => display.FlyoutShowStatus
    };

    private static ChampionshipDisplaySettings WithShown(ChampionshipDisplaySettings display, FlyoutColumn column, bool shown) => column switch
    {
        FlyoutColumn.Gap => display with { FlyoutShowGaps = shown },
        FlyoutColumn.Interval => display with { FlyoutShowIntervals = shown },
        FlyoutColumn.LapTime => display with { FlyoutShowLapTime = shown },
        FlyoutColumn.Tyre => display with { FlyoutShowTyre = shown },
        FlyoutColumn.Category => display with { FlyoutShowCategoryOrLap = shown },
        FlyoutColumn.Sectors => display with { FlyoutShowSectorTimes = shown },
        FlyoutColumn.Splits => display with { FlyoutShowSplitTimes = shown },
        FlyoutColumn.Energy => display with { FlyoutShowEnergy = shown },
        _ => display with { FlyoutShowStatus = shown }
    };
}
