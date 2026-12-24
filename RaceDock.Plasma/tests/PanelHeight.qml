// SPDX-License-Identifier: GPL-3.0-or-later
// The panel strip at the heights Plasma panels really have. It needs no sidecar or session bus:
//
//   QT_QPA_PLATFORM=offscreen qmltestrunner -input RaceDock.Plasma/tests/PanelHeight.qml
//
// It checks that both rows stay inside the strip at each height, and writes
// strips.png to the working directory, for looking at the result.
pragma ComponentBehavior: Bound

import QtQuick
import QtTest
import org.kde.kirigami as Kirigami
import "../package/contents/ui"

TestCase {
    id: testCase
    name: "RaceDockPanelHeight"
    when: windowShown
    visible: true
    width: 1300
    height: 1000

    readonly property var heights: [22, 26, 32, 40, 48, 60]

    component FakeClient: QtObject {
        property var widgetState
        property bool connected: true
        property string lastError: ""
    }

    FakeClient {
        id: idleClient
        widgetState: ({
            mode: "idle", competitors: [], display: { singleRow: false },
            idle: { headline: "WRC · Rallye Monte-Carlo", detail: "Thu 21 Jan",
                championship: "WorldRallyChampionship", championshipShort: "WRC", logoText: "WRC", accent: "#9B4A09" }
        })
    }

    FakeClient {
        id: liveClient
        widgetState: ({
            mode: "live", event: "Monaco GP", progress: "LAP 45/78",
            flag: { kind: "vsc", code: "VSC", color: "#FFC400", textColor: "#000000" },
            display: { singleRow: false, competitorCount: 5, manufacturerLogos: false },
            competitors: [1, 2, 3, 4, 5].map(n => ({ positionLabel: String(n), code: "VER",
                interval: n === 1 ? "LEAD" : "+12.345", positionColorStart: "#34373F", positionColorEnd: "#535864" }))
        })
    }

    Rectangle {
        id: sheet
        width: 1300
        height: column.height
        color: "#202326"
        Kirigami.Theme.inherit: false
        Kirigami.Theme.textColor: "#fcfcfc"

        Column {
            id: column
            spacing: 10

            Repeater {
                id: strips
                model: testCase.heights

                delegate: Row {
                    id: pair
                    required property int modelData
                    property alias idleStrip: idleStrip
                    property alias liveStrip: liveStrip
                    spacing: 20

                    CompactWidget {
                        id: idleStrip
                        client: idleClient
                        width: implicitWidth
                        height: pair.modelData
                    }
                    CompactWidget {
                        id: liveStrip
                        client: liveClient
                        width: implicitWidth
                        height: pair.modelData
                    }
                }
            }
        }
    }

    function verifyInside(strip, name) {
        const item = findChild(strip, name);
        verify(item.visible, name);
        const top = item.mapToItem(strip, 0, 0).y;
        verify(top >= 0 && top + item.height <= strip.height,
            name + " spans " + top + "–" + (top + item.height) + " in a " + strip.height + " px strip");
        return item;
    }

    function test_rows_fit() {
        wait(300);
        for (let i = 0; i < heights.length; ++i) {
            const idle = strips.itemAt(i).idleStrip;
            const event = verifyInside(idle, "idleEvent");
            const detail = verifyInside(idle, "idleDetail");
            verify(event.overflow === 0, "the event scrolls at " + heights[i]);
            verify(!detail.truncated, "the detail is cut at " + heights[i]);
            verify(detail.mapToItem(idle, 0, 0).y >= event.mapToItem(idle, 0, 0).y + event.height);
            verifyInside(strips.itemAt(i).liveStrip, "progress");
            if (i > 0)
                verify(idle.textSize(13) >= strips.itemAt(i - 1).idleStrip.textSize(13));
        }
        const reference = strips.itemAt(heights.indexOf(40));
        compare(reference.idleStrip.textSize(13), 13);
        compare(reference.idleStrip.implicitWidth, 210);
        compare(reference.liveStrip.implicitWidth, 520);
        grabImage(sheet).save("strips.png");
    }
}
