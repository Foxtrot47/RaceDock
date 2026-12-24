// SPDX-License-Identifier: GPL-3.0-or-later
// Renders the applet surfaces and config pages to PNG files so their layout can be inspected
// without a Plasma session. Run it from the directory that should receive the images, with a
// sidecar on the session bus:
//
//   mkdir -p /tmp/racedock-shots && cd /tmp/racedock-shots
//   dbus-run-session -- bash -lc '
//     dotnet "$OLDPWD/RaceDock.Linux/bin/Debug/net10.0/racedock-service.dll" \
//       --scenario --paused --settings /tmp/racedock-shots/settings.json &
//     sleep 3
//     QT_QPA_PLATFORM=offscreen qmltestrunner -input "$OLDPWD/RaceDock.Plasma/tests/Screenshots.qml"
//   '
//
// Always pass --settings: the harness applies settings, and without it the captures overwrite the
// user's real ~/.local/share/RaceDock/settings.json.
//
// The files land in the working directory: panel.png, panel-yellow.png, panel-redflag.png,
// panel-single-row.png, panel-single-row-yellow.png, flyout.png, flyout-yellow.png,
// flyout-sectors.png, flyout-feeds.png, flyout-scrolled.png (long classifications only), config-general.png,
// config-championships.png, config-championships-wec.png, config-testing.png. This lives outside
// contents/, so the package does not ship it. The offscreen platform has no Breeze style, so the harness
// sets Breeze's text and background colours itself; controls still use the fallback style.
import QtQuick
import QtTest
import org.kde.kirigami as Kirigami
import "../package/contents/ui"

TestCase {
    name: "RaceDockScreenshots"
    width: 1200
    height: 2400
    visible: true

    RaceDockClient {
        id: client
    }

    /// The offscreen platform has no colour scheme, so the captures pin Breeze's. Set it to false for
    /// Breeze Light.
    property bool dark: true

    Column {
        spacing: 12

        Kirigami.Theme.inherit: false
        Kirigami.Theme.textColor: parent.dark ? "#fcfcfc" : "#232629"
        Kirigami.Theme.disabledTextColor: parent.dark ? "#a1a9b1" : "#707d8a"
        Kirigami.Theme.backgroundColor: parent.dark ? "#202326" : "#eff0f1"
        Kirigami.Theme.highlightColor: "#3daee9"

        Rectangle {
            id: panelFrame
            width: strip.width + 24
            height: strip.height + 16
            color: Kirigami.Theme.backgroundColor

            CompactWidget {
                id: strip
                client: client
                anchors.centerIn: parent
                width: implicitWidth
                height: implicitHeight
            }
        }

        Rectangle {
            id: flyoutFrame
            width: flyout.width + 24
            height: flyout.height + 24
            color: Kirigami.Theme.backgroundColor

            FlyoutPanel {
                id: flyout
                client: client
                anchors.centerIn: parent
                width: implicitWidth
                height: implicitHeight
            }
        }

        Rectangle {
            id: generalFrame
            width: 720
            height: generalPage.implicitHeight
            color: Kirigami.Theme.backgroundColor

            ConfigGeneral {
                id: generalPage
                width: parent.width
                height: parent.height
            }
        }

        Rectangle {
            id: championshipsFrame
            width: 720
            height: championshipsPage.implicitHeight
            color: Kirigami.Theme.backgroundColor

            ConfigChampionshipPage {
                championship: "formula1"
                id: championshipsPage
                width: parent.width
                height: parent.height
            }
        }

        // WEC carries the energy and wheel-age options the other profiles hide, so its page is a
        // separate capture.
        Rectangle {
            id: wecFrame
            width: 720
            height: wecPage.implicitHeight
            color: Kirigami.Theme.backgroundColor

            ConfigChampionshipPage {
                championship: "worldEnduranceChampionship"
                id: wecPage
                width: parent.width
                height: parent.height
            }
        }

        Rectangle {
            id: testingFrame
            width: 720
            height: testingPage.implicitHeight
            color: Kirigami.Theme.backgroundColor

            ConfigTesting {
                id: testingPage
                width: parent.width
                height: parent.height
            }
        }
    }

    /// Several live series need a race weekend, so the tabs are drawn over the scenario's classification.
    function test_render_feed_tabs() {
        client.refreshFlyout();
        tryVerify(function() { return client.flyoutState.mode === "live"; }, 5000);
        const original = client.flyoutState;
        const feeds = [
            { championship: "Formula1", label: "F1", tooltip: "", accent: "#FF1E00", finished: false, selected: true },
            { championship: "WorldEnduranceChampionship", label: "WEC", tooltip: "", accent: "#00B7F1", finished: false, selected: false },
            { championship: "MotoGp", label: "MotoGP", tooltip: "", accent: "#7E8798", finished: false, selected: false },
            { championship: "NascarCup", label: "NASCAR Cup", tooltip: "", accent: "#1F3B73", finished: true, selected: false }
        ];
        client.flyoutState = Object.assign({}, original, { feeds: feeds, selectedFeed: "Formula1", finished: true });
        wait(800);
        grab(flyoutFrame, "flyout-feeds.png");
        client.flyoutState = original;
    }

    function test_render_single_row() {
        if (client.widgetState.mode !== "live")
            return;

        client.loadSettings();
        tryVerify(function() { return client.settingsLoaded; }, 4000);
        const edited = JSON.parse(JSON.stringify(client.settings));
        edited.useSingleRowTaskbar = true;
        let applied = null;
        client.applySettings(edited, result => { applied = result; });
        tryVerify(function() { return applied !== null; }, 5000);
        verify(applied.ok);
        client.refreshWidget();
        tryVerify(function() { return client.widgetState.display.singleRow === true; }, 4000);
        wait(600);
        grab(panelFrame, "panel-single-row.png");

        // The flag strip sits left of the combined line, so check it does not push the cells around.
        let answered = false;
        client.command("trigger", "yellow", result => { answered = true; });
        tryVerify(function() { return answered; }, 3000);
        wait(1800);
        grab(panelFrame, "panel-single-row-yellow.png");

        answered = false;
        client.command("trigger", "green", result => { answered = true; });
        tryVerify(function() { return answered; }, 3000);
    }

    function grab(item, file) {
        let saved = false;
        item.grabToImage(result => { saved = result.saveToFile(file); });
        tryVerify(function() { return saved; }, 5000, "could not write " + file);
    }

    function test_render_live_and_flags() {
        client.refreshWidget();
        client.refreshFlyout();
        wait(2500);
        verify(client.connected);
        verify(strip.width > 10);
        verify(flyout.width > 300);
        grab(panelFrame, "panel.png");
        grab(flyoutFrame, "flyout.png");

        // Track flags render as a lettered strip on the panel strip's left edge.
        if (client.widgetState.mode !== "live")
            return;

        let answered = false;
        client.command("trigger", "yellow", result => { answered = true; });
        tryVerify(function() { return answered; }, 3000);
        wait(1800);
        grab(panelFrame, "panel-yellow.png");
        // The flyout header carries the same track condition as a badge.
        client.refreshFlyout();
        wait(900);
        grab(flyoutFrame, "flyout-yellow.png");

        answered = false;
        client.command("trigger", "redflag", result => { answered = true; });
        tryVerify(function() { return answered; }, 3000);
        wait(1800);
        grab(panelFrame, "panel-redflag.png");

        answered = false;
        client.command("trigger", "green", result => { answered = true; });
        tryVerify(function() { return answered; }, 3000);
    }

    function test_render_sectors() {
        if (client.widgetState.mode !== "live")
            return;

        client.loadSettings();
        tryVerify(function() { return client.settingsLoaded; }, 4000);
        const edited = JSON.parse(JSON.stringify(client.settings));
        const formula1 = edited.championshipDisplay.formula1;
        formula1.flyoutUseManufacturerLogos = true;
        formula1.flyoutShowSectorTimes = true;
        formula1.flyoutShowGaps = true;
        let applied = null;
        client.applySettings(edited, result => { applied = result; });
        tryVerify(function() { return applied !== null; }, 5000);
        verify(applied.ok);
        client.refreshFlyout();
        wait(1200);
        grab(flyoutFrame, "flyout-sectors.png");
    }

    function test_render_config_pages() {
        wait(1500);
        verify(generalPage.loaded);
        verify(championshipsPage.loaded);
        verify(wecPage.loaded);
        console.log("page heights:", generalPage.implicitHeight, championshipsPage.implicitHeight,
                    wecPage.implicitHeight, testingPage.implicitHeight);
        grab(generalFrame, "config-general.png");
        grab(championshipsFrame, "config-championships.png");
        grab(wecFrame, "config-championships-wec.png");
        grab(testingFrame, "config-testing.png");
    }

    function test_render_scrolled_classification() {
        if (client.flyoutState.mode !== "live")
            return;

        // Only a full classification has anything to scroll; the scenario and schedule views do not.
        if ((client.flyoutState.rows || []).length < 12)
            return;

        mouseWheel(flyout, flyout.width / 2, flyout.height / 2, 0, -600);
        wait(500);
        grab(flyoutFrame, "flyout-scrolled.png");
    }
}
