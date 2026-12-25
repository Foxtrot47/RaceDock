// SPDX-License-Identifier: GPL-3.0-or-later
using Android.Views;
using Android.Widget;
using Google.Android.Material.Button;
using RaceDock.Core;

namespace RaceDock.Mobile.Ui;

public sealed class TestingFragment : PageFragment
{
    private readonly List<View> _actions = [];

    protected override string Title => "Test scenario";

    protected override void Build()
    {
        _actions.Clear();
        Toggle("Run the test scenario", "Replaces live timing until you turn it off or close the app", SessionHost.Scenario, async on =>
        {
            Enable(on);
            await SessionHost.SetScenarioAsync(on);
        });
        Group("Track", ScenarioCommand.Green, ScenarioCommand.Yellow, ScenarioCommand.DoubleYellow, ScenarioCommand.SafetyCar,
            ScenarioCommand.VirtualSafetyCar, ScenarioCommand.RedFlag);
        Group("Session", ScenarioCommand.FastestLap, ScenarioCommand.Chequered);
        Group("Connection", ScenarioCommand.Stale, ScenarioCommand.Disconnect, ScenarioCommand.Reconnect);
        Enable(SessionHost.Scenario);
    }

    private void Group(string title, params ScenarioCommand[] commands)
    {
        var context = Context!;
        Heading(title);
        var group = new FlowLayout(context, context.Dp(8), 0);
        group.SetPadding(context.Dp(16), 0, context.Dp(16), 0);
        foreach (var command in commands)
        {
            var button = new MaterialButton(context, null, Resource.Attribute.materialButtonTonalStyle) { Text = Words(command) };
            button.Click += async (_, _) =>
            {
                // The script changes the state twice a second, so it stops to let the chosen one stay.
                await SessionHost.CommandAsync("pause");
                await SessionHost.CommandAsync("trigger", command.ToString());
            };
            group.AddView(button);
            _actions.Add(button);
        }
        Page.AddView(group, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
    }

    private void Enable(bool enabled)
    {
        foreach (var action in _actions) action.Enabled = enabled;
    }

    private static string Words(ScenarioCommand command) =>
        string.Concat(command.ToString().Select((letter, index) =>
            index > 0 && char.IsUpper(letter) ? " " + char.ToLowerInvariant(letter) : letter.ToString()));
}
