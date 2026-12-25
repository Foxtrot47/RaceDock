// SPDX-License-Identifier: GPL-3.0-or-later
using Android.Content;
using Android.Views;
using Android.Widget;
using RaceDock.Core;

namespace RaceDock.Mobile.Ui;

public sealed class SettingsFragment : PageFragment
{
    protected override string Title => "Settings";

    protected override void Build()
    {
        var settings = SessionHost.Settings;
        Heading("Series");
        foreach (var championship in UserSettings.AllChampionships)
        {
            var toggle = Toggle(ChampionshipDisplay.FullName(championship), null, settings.IsChampionshipEnabled(championship),
                enabled => SessionHost.Edit(current => current.WithChampionship(championship, enabled)),
                () => Open(ChampionshipFragment.For(championship)));
            var mark = ((View)toggle.Parent!.Parent!).FindViewById<ImageView>(Resource.Id.mark)!;
            mark.Visibility = ViewStates.Visible;
            Look.SetChampionship(mark, championship.ToString());
        }

        Heading("Timing");
        Slide("Keep finished sessions", minutes => $"Show the final classification for {minutes} minutes after the flag",
            settings.CompletedSessionRetentionMinutes, 5, 30, 5,
            minutes => SessionHost.Edit(current => current with { CompletedSessionRetentionMinutes = minutes }));

        Heading("More");
        Row("Test scenario", "Drive a scripted race without waiting for a live session", () => Open(new TestingFragment()));
        Row("Restore defaults", "Reset every series and column", ConfirmReset);
        Row("Source code and support", $"RaceDock {Version()}", () => StartActivity(
            new Intent(Intent.ActionView, Android.Net.Uri.Parse("https://github.com/Foxtrot47/RaceDock"))));
    }

    private void ConfirmReset() => new Google.Android.Material.Dialog.MaterialAlertDialogBuilder(Context!)
        .SetTitle("Restore defaults?")!
        .SetMessage("Your series, columns and column order go back to how RaceDock ships.")!
        .SetNegativeButton("Cancel", (_, _) => { })!
        .SetPositiveButton("Restore", (_, _) =>
        {
            SessionHost.Edit(_ => new UserSettings().Normalize());
            Rebuild();
        })!
        .Show();

    private string Version() =>
        Context!.PackageManager!.GetPackageInfo(Context.PackageName!, (Android.Content.PM.PackageInfoFlags)0)!.VersionName ?? "";
}
