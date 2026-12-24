// SPDX-License-Identifier: GPL-3.0-or-later
// Startup harness: the applet can be loaded before the sidecar exists (D-Bus activation happens on the
// first call, so the first polls fail). It is driven from the shell:
//
//   dbus-run-session -- bash -lc '
//     QT_QPA_PLATFORM=offscreen qmltestrunner -input RaceDock.Plasma/tests/Startup.qml &
//     runner=$!
//     sleep 5
//     dotnet RaceDock.Linux/bin/Debug/net10.0/racedock-service.dll --scenario --paused \
//       --settings /tmp/startup.json &
//     pid=$!
//     wait $runner
//     kill $pid
//   '
//
// The polls that run before the service exists must report an outage rather than throw, and the next
// poll after it takes the name must connect. `--settings` keeps the harness off the real settings file.
import QtQuick
import QtTest
import "../package/contents/ui"

TestCase {
    name: "RaceDockStartup"
    when: windowShown
    visible: true
    width: 600
    height: 40

    RaceDockClient {
        id: client
        pollFlyout: true
    }

    CompactWidget {
        id: strip
        client: client
        width: implicitWidth
        height: 26
    }

    QtObject {
        id: hiddenClient
        property var widgetState: ({ mode: "hidden", competitors: [], display: {} })
        property bool connected: true
        property string lastError: ""
    }

    CompactWidget {
        id: hiddenStrip
        client: hiddenClient
    }

    function test_hidden_takes_no_space_unless_offline() {
        compare(hiddenStrip.implicitWidth, 0);
        hiddenClient.connected = false;
        compare(hiddenStrip.implicitWidth, 0, "the strip flashed before the first reply");
        hiddenClient.lastError = "not activatable";
        verify(hiddenStrip.offline);
        verify(hiddenStrip.implicitWidth > 0);
        hiddenClient.connected = true;
        hiddenClient.lastError = "";
        compare(hiddenStrip.implicitWidth, 0);
    }

    function test_connects_when_the_sidecar_appears() {
        client.refreshWidget();
        tryVerify(function() { return client.connected === false; }, 5000,
            "the client connected without a sidecar");
        tryVerify(function() { return client.lastError.length > 0; }, 5000);
        verify(strip.offline, "the strip is invisible during an outage");
        verify(strip.implicitWidth > 0);
        const label = findChild(strip, "offlineLabel");
        verify(label.visible && label.width >= label.implicitWidth, "the outage text is clipped");

        tryVerify(function() { return client.connected === true; }, 60000,
            "the client never connected to the sidecar that started later");
        // The first snapshot can still be "hidden" for a moment while the source starts.
        tryVerify(function() { return client.widgetState.mode === "live"; }, 15000,
            "the widget never left the hidden startup state");
        verify(!strip.offline, "the outage text stayed after connecting");
        tryVerify(function() { return client.flyoutState.mode === "live"; }, 15000,
            "the flyout never left the hidden startup state");
    }
}
