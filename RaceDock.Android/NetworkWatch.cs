// SPDX-License-Identifier: GPL-3.0-or-later
using Android.Content;
using Android.Net;
using Android.OS;

namespace RaceDock.Mobile;

/// <summary>
/// Whether the phone has a network at all. A feed only notices a lost connection when it next expects data, which
/// can be a long time after the phone went into a tunnel.
/// </summary>
internal sealed class NetworkWatch(Context context, Action changed) : ConnectivityManager.NetworkCallback
{
    private readonly ConnectivityManager _connectivity = (ConnectivityManager)context.GetSystemService(Context.ConnectivityService)!;
    private readonly Handler _main = new(Looper.MainLooper!);

    public bool Online { get; private set; } = true;

    public void Start()
    {
        // No callback arrives while there is no network, so the first answer has to be asked for.
        Online = _connectivity.ActiveNetwork is not null;
        _connectivity.RegisterDefaultNetworkCallback(this);
    }

    public void Stop() => _connectivity.UnregisterNetworkCallback(this);

    public override void OnAvailable(Network network) => Set(true);
    public override void OnLost(Network network) => Set(false);

    private void Set(bool online) => _main.Post(() =>
    {
        if (Online == online) return;
        Online = online;
        changed();
    });
}
