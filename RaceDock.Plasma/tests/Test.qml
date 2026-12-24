// SPDX-License-Identifier: GPL-3.0-or-later
// Integration harness for the Plasma front end. It talks to a running racedock-service on the session
// bus, so start one first:
//
//   dbus-run-session -- bash -lc '
//     dotnet RaceDock.Linux/bin/Debug/net10.0/racedock-service.dll --scenario --paused \
//       --settings /tmp/opencode/racedock-test.json &
//     sleep 2
//     QT_QPA_PLATFORM=offscreen qmltestrunner -input RaceDock.Plasma/tests/Test.qml
//   '
//
// Always pass --settings: the harness applies settings and runs `resetSettings`, which would
// otherwise rewrite the user's real ~/.local/share/RaceDock/settings.json.
//
// This lives outside the shipped package: `kpackagetool6` installs everything under contents/.
import QtQuick
import QtQuick.Window
import QtTest
import "../package/contents/ui"

TestCase {
    name: "RaceDockUi"

    RaceDockClient {
        id: client
    }

    CompactWidget {
        id: compact
        client: client
    }

    FlyoutPanel {
        id: flyout
        client: client
    }

    ConfigGeneral {
        id: generalPage
    }

    ConfigChampionshipPage {
        championship: "formula1"
        id: championshipsPage
    }

    ConfigChampionshipPage {
        championship: "europeanLeMansSeries"
        id: elmsPage
    }

    ConfigTesting {
        id: testingPage
    }

    // The pinned overlay is a detached top-level window created by main.qml. Declaring it here
    // checks that the host loads, sizes itself from the flyout, and stays hidden until shown.
    PinnedFlyout {
        id: pinnedHost
        client: client
    }

    function test_pinned_host() {
        verify(!pinnedHost.visible);
        verify(pinnedHost.width > 300);
        verify(pinnedHost.height > 200);
        pinnedHost.visible = true;
        wait(200);
        verify(pinnedHost.visible);
        // A dismissed overlay only hides itself; the applet owns the pin state.
        pinnedHost.visible = false;
        wait(100);
        verify(!pinnedHost.visible);
    }

    function test_pinned_host_detaches_anchor() {
        pinnedHost.anchorWindow = Window.window;
        pinnedHost.visible = true;
        tryVerify(function() { return pinnedHost.anchorWindow === null; }, 1000);
        verify(pinnedHost.transientParent === null);
        pinnedHost.visible = false;
    }

    function test_live_state() {
        client.refreshWidget();
        client.refreshFlyout();
        wait(3000);
        verify(client.connected);
        compare(client.widgetState.mode, "live");
        compare(client.flyoutState.mode, "live");
        compare(client.widgetState.viewMode, "scenario");
        verify(compact.implicitWidth > 100);
        verify(flyout.implicitWidth > 300);
        // Core resolves the manufacturer mark even though the flyout only draws it when the
        // profile asks for it; the widget uses the same field.
        verify(client.widgetState.competitors.length > 0);
        verify(!!client.widgetState.competitors[0].manufacturerLogo);
    }

    function test_flyout_archive_geometry() {
        const originalState = client.flyoutState;
        client.flyoutState = {
            mode: "live",
            viewMode: "archive",
            width: 723,
            height: 589,
            rows: Array(20).fill({
                name: "Driver",
                code: "DRV",
                team: "Team",
                isOverallFastest: false
            }),
            driverColumnWidth: 260,
            columns: [
                { visible: true, width: 210 },
                { visible: true, width: 120 },
                { visible: true, width: 65 }
            ],
            schedule: []
        };

        // The columns and the scroll bar, not the wider Windows window Core sizes for.
        compare(flyout.implicitWidth, 715);
        compare(flyout.implicitHeight, 678);
        compare(flyout.rowHeight, 50);

        client.flyoutState = originalState;
    }

    function test_header_badges_share_one_size() {
        const originalState = client.flyoutState;
        const badge = (name, state) => {
            client.flyoutState = Object.assign({}, originalState, { viewMode: "archive", finished: false, trackLabel: "" }, state);
            const item = findChild(flyout, name);
            return Qt.size(item.width, item.height);
        };
        const status = badge("statusBadge", {});
        compare(badge("chequeredBadge", { finished: true }), status);
        ["VSC", "SAFETY CAR", "VSC ENDING", "DBL YELLOW", "RED FLAG", "FCY"].forEach(label => {
            compare(badge("trackBadge", { trackLabel: label }), status);
            const text = findChild(flyout, "trackLabel");
            verify(text.contentWidth <= text.width && text.contentHeight <= text.height, label + " does not fit");
        });
        client.flyoutState = originalState;
    }

    function test_feed_tabs() {
        const originalState = client.flyoutState;
        const row = { name: "Driver", code: "DRV", team: "" };
        const state = {
            mode: "live", viewMode: "live", width: 600, height: 420, rows: [row], columns: [],
            schedule: [], feeds: [], allowAutoFeed: true
        };
        client.flyoutState = state;
        verify(!flyout.feedTabsVisible);
        const plainHeight = flyout.implicitHeight;

        // The tabs take their own room instead of squeezing the classification.
        const tabs = [
            { championship: "Formula1", label: "F1", tooltip: "Show Formula 1 timing", accent: "#FF1E00", finished: false, selected: false },
            { championship: "NascarCup", label: "NASCAR", tooltip: "Show NASCAR Cup Series final classification", accent: "#1F3B73", finished: true, selected: true }
        ];
        client.flyoutState = Object.assign({}, state, { feeds: tabs, selectedFeed: "NascarCup" });
        verify(flyout.feedTabsVisible);
        tryVerify(function() { return flyout.implicitHeight === plainHeight + 32; }, 1000);

        // The schedule has nothing to switch between, whatever the service sends with it.
        client.flyoutState = Object.assign({}, state, { mode: "schedule", feeds: tabs });
        verify(!flyout.feedTabsVisible);
        client.flyoutState = originalState;

        // Pinning is a service command, and a pinned flyout refuses to follow the rotation.
        let pinned = null, auto = null, unpinned = null;
        client.command("flyoutPin", "true", result => { pinned = result; });
        tryVerify(function() { return pinned !== null; }, 3000);
        verify(pinned.ok);
        client.command("flyoutFeed", "auto", result => { auto = result; });
        tryVerify(function() { return auto !== null; }, 3000);
        verify(!auto.ok);
        client.command("flyoutPin", "false", result => { unpinned = result; });
        tryVerify(function() { return unpinned !== null; }, 3000);
        verify(unpinned.ok);
    }

    function test_settings_and_commands() {
        let commandResult = null;
        client.command("pause", "", result => { commandResult = result; });
        wait(800);
        verify(commandResult !== null);
        verify(commandResult.ok);

        client.loadSettings();
        wait(800);
        verify(client.settingsLoaded);
        verify(client.settings.rotationSeconds >= 2);

        let applied = null;
        client.applySettings(client.settings, result => { applied = result; });
        wait(1200);
        verify(applied !== null);
        verify(applied.ok);
    }

    function test_testing_page() {
        testingPage.run("refreshSchedule", "");
        wait(2000);
        compare(testingPage.status, "Command 'refreshSchedule' accepted.");
        compare(testingPage.viewMode, "scenario");
        verify(testingPage.playbackActive);
    }

    function test_championship_enable() {
        // ELMS uses `enableElms`, not a name derived from the enum key. The page must write the
        // real power switch, because the service builds the feed set from those flags: a page that
        // only clears `hiddenChampionships` leaves the championship visible but never fetched.
        wait(1500);
        verify(elmsPage.loaded);
        const wasEnabled = elmsPage.championshipEnabled("europeanLeMansSeries");
        elmsPage.setChampionshipEnabled("europeanLeMansSeries", true);
        wait(900);
        client.loadSettings();
        wait(800);
        compare(client.settings.enableElms, true);
        compare(client.settings.hiddenChampionships.indexOf("europeanLeMansSeries"), -1);

        elmsPage.setChampionshipEnabled("europeanLeMansSeries", wasEnabled);
        wait(900);
    }

    function test_archive_picker_path() {
        // The Browse button hands the picker's file:// URL to the service, so it has to become a
        // plain path first, and a failed load has to be visible in the card instead of the footer.
        compare(testingPage.localPath("file:///tmp/racedock%20dump.ndjson"), "/tmp/racedock dump.ndjson");
        compare(testingPage.localPath("/tmp/plain.ndjson"), "/tmp/plain.ndjson");
        compare(testingPage.localPath(""), "");

        // A picked file that the service cannot open surfaces the loader error in the card.
        testingPage.loadArchive("file:///tmp/racedock-missing-pick.ndjson".substring(7));
        wait(1500);
        verify(testingPage.archiveFailed);
        verify(testingPage.archiveStatus.indexOf("Could not load feed dump") === 0);

        // An empty path explains itself rather than leaving the button dead.
        testingPage.loadArchive("   ");
        verify(testingPage.archiveStatus.indexOf("Choose a dump") === 0);
    }

    function test_archive_replay() {
        // A missing archive must surface the loader error instead of silently switching sources.
        testingPage.loadArchive("/tmp/racedock-missing-dump.ndjson");
        wait(1500);
        verify(testingPage.status.indexOf("Could not load feed dump") === 0);

        // The scenario source the harness started with is still driving the widget.
        verify(testingPage.viewMode === "scenario" || testingPage.viewMode === "live");
    }

    function test_settings_reset() {
        client.loadSettings();
        wait(800);
        verify(client.settingsLoaded);

        const mutated = JSON.parse(JSON.stringify(client.settings));
        mutated.rotationSeconds = 9;
        let applied = null;
        client.applySettings(mutated, result => { applied = result; });
        wait(1200);
        verify(applied !== null);
        verify(applied.ok);
        compare(applied.settings.rotationSeconds, 9);

        let reset = null;
        client.command("resetSettings", "", result => { reset = result; });
        wait(800);
        verify(reset !== null);
        verify(reset.ok);
        compare(reset.settings.rotationSeconds, 5);
    }

    function test_config_pages() {
        // The pages load the complete settings document when they are created.
        wait(1500);
        verify(generalPage.loaded);
        verify(championshipsPage.loaded);
        verify(generalPage.draft.rotationSeconds >= 2);
        compare(championshipsPage.championship, "formula1");
        // Formula 1 supports sector timing but not stage splits or energy.
        const order = championshipsPage.order;
        verify(order.indexOf("sectors") !== -1);
        verify(order.indexOf("splits") === -1);
        verify(order.indexOf("energy") === -1);
        verify(championshipsPage.columnVisible("interval"));

        // A page edits its draft copy and sends the complete document back.
        generalPage.draft.rotationSeconds = 11;
        generalPage.flush();
        wait(900);
        compare(generalPage.status, "Saved to the RaceDock service.");
        client.loadSettings();
        wait(800);
        compare(client.settings.rotationSeconds, 11);

        // Championship edits work the same way and only touch the selected championship.
        const firstColumn = championshipsPage.order[0];
        championshipsPage.move(0, 1);
        wait(900);
        client.loadSettings();
        wait(800);
        compare(client.settings.championshipDisplay.formula1.flyoutColumnOrder[1], firstColumn);

        generalPage.restoreDefaults();
        wait(900);
        compare(generalPage.status, "Defaults restored.");
        client.loadSettings();
        wait(800);
        compare(client.settings.rotationSeconds, 5);
    }
}
