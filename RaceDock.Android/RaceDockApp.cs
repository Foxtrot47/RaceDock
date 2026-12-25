// SPDX-License-Identifier: GPL-3.0-or-later
using Android.App;
using Android.Runtime;
using Google.Android.Material.Color;

namespace RaceDock.Mobile;

[Application(
#if DEBUG
    // Debug builds can be pointed at RaceDock.FeedServer on the development machine, which speaks plain HTTP.
    UsesCleartextTraffic = true
#endif
)]
public sealed class RaceDockApp(IntPtr handle, JniHandleOwnership transfer) : Application(handle, transfer)
{
    public override void OnCreate()
    {
        base.OnCreate();
        // Material You: the wallpaper's colours replace the theme's own on Android 12 and later.
        DynamicColors.ApplyToActivitiesIfAvailable(this);
    }
}
