// SPDX-License-Identifier: GPL-3.0-or-later
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using AndroidX.Activity;
using AndroidX.AppCompat.App;
using AndroidX.Core.View;
using Google.Android.Material.BottomNavigation;
using RaceDock.Mobile.Ui;
using Fragment = AndroidX.Fragment.App.Fragment;
using BackStack = AndroidX.Fragment.App.FragmentManager;

namespace RaceDock.Mobile;

[Activity(Name = "org.foxtrot47.racedock.MainActivity", MainLauncher = true, Exported = true,
    LaunchMode = LaunchMode.SingleTop)]
public sealed class MainActivity : AppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        EdgeToEdge.Enable(this);
        base.OnCreate(savedInstanceState);
#if DEBUG
        if (Intent?.GetStringExtra("feedServer") is { } server) SessionHost.FeedServer = new Uri(server);
#endif
        SetContentView(Resource.Layout.activity_main);
        // The app bars and the navigation bar inset themselves vertically; a cutout beside a landscape screen is ours.
        ViewCompat.SetOnApplyWindowInsetsListener(FindViewById(Resource.Id.root)!, new SideInsets());

        var navigation = FindViewById<BottomNavigationView>(Resource.Id.navigation)!;
        if (savedInstanceState is null) Show(Resource.Id.nav_live);
        navigation.ItemSelected += (_, e) => Show(e.Item!.ItemId);
        navigation.ItemReselected += (_, _) =>
            SupportFragmentManager.PopBackStack(null, BackStack.PopBackStackInclusive);
    }

    protected override void OnStart()
    {
        SessionHost.Acquire();
        base.OnStart();
    }

    protected override void OnStop()
    {
        base.OnStop();
        _ = SessionHost.FlushSettingsAsync();
        SessionHost.Release();
    }

    /// <summary>Opens a page on top of the current one, with Back returning to it.</summary>
    public void Push(Fragment page) => SupportFragmentManager.BeginTransaction()
        .SetTransition(AndroidX.Fragment.App.FragmentTransaction.TransitFragmentOpen)
        .Replace(Resource.Id.content, page)
        .AddToBackStack(null)
        .Commit();

    private void Show(int item)
    {
        SupportFragmentManager.PopBackStack(null, BackStack.PopBackStackInclusive);
        Fragment page = item == Resource.Id.nav_schedule ? new ScheduleFragment()
            : item == Resource.Id.nav_settings ? new SettingsFragment()
            : new LiveFragment();
        SupportFragmentManager.BeginTransaction().Replace(Resource.Id.content, page).Commit();
    }

    private sealed class SideInsets : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat OnApplyWindowInsets(View? view, WindowInsetsCompat? insets)
        {
            var sides = insets!.GetInsets(WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.DisplayCutout())!;
            view!.SetPadding(sides.Left, 0, sides.Right, 0);
            return insets;
        }
    }
}
