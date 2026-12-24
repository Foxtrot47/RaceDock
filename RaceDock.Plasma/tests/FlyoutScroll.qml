// SPDX-License-Identifier: GPL-3.0-or-later
// The flyout's scroll position while snapshots keep arriving. It needs no sidecar or session bus:
//
//   QT_QPA_PLATFORM=offscreen qmltestrunner -input RaceDock.Plasma/tests/FlyoutScroll.qml
pragma ComponentBehavior: Bound

import QtQuick
import QtTest
import "../package/contents/ui"

TestCase {
    id: testCase
    name: "RaceDockFlyoutScroll"
    when: windowShown
    visible: true
    width: 600
    height: 500

    QtObject {
        id: fakeClient
        property var flyoutState: testCase.snapshot("Formula1", 30, 0)
        property bool connected: true
        property bool serviceAvailable: true
    }

    FlyoutPanel {
        id: flyout
        client: fakeClient
        width: 500
        height: 400
    }

    function snapshot(championship, count, lap) {
        const rows = [];
        for (let i = 1; i <= count; ++i)
            rows.push({ positionLabel: String(i), name: "Driver " + i, lapTime: "lap " + lap });
        return {
            mode: "live", championship: championship, rows: rows, driverColumnWidth: 180,
            columns: [{ key: "lapTime", label: "LAST", width: 78, visible: true, align: "left" }]
        };
    }

    function init() {
        fakeClient.flyoutState = snapshot("Formula1", 30, 0);
        list().contentY = 0;
        wait(50);
    }

    function list() {
        return findChild(flyout, "classification");
    }

    function test_updates_keep_the_position() {
        list().contentY = 300;
        fakeClient.flyoutState = snapshot("Formula1", 30, 1);
        wait(50);
        compare(list().contentY, 300);
        compare(list().itemAtIndex(7).row.lapTime, "lap 1", "the row did not update");
    }

    function test_field_size_changes_keep_the_position() {
        list().contentY = 300;
        fakeClient.flyoutState = snapshot("Formula1", 31, 1);
        wait(50);
        compare(list().contentY, 300);
        compare(list().count, 31);
        fakeClient.flyoutState = snapshot("Formula1", 28, 2);
        wait(50);
        compare(list().contentY, 300);
        compare(list().count, 28);
    }

    function test_another_series_starts_at_the_top() {
        list().contentY = 300;
        fakeClient.flyoutState = snapshot("MotoGp", 30, 0);
        wait(50);
        compare(list().contentY, 0);
    }

    function test_updates_do_not_fight_a_scroll_bar_drag() {
        const bar = findChild(flyout, "classificationScrollBar");
        const x = bar.width / 2;
        mousePress(bar, x, 10);
        let previous = 0;
        for (let step = 1; step <= 5; ++step) {
            mouseMove(bar, x, 10 + step * 20);
            fakeClient.flyoutState = snapshot("Formula1", 30, step);
            wait(50);
            verify(list().contentY > previous, "step " + step + " went from " + previous + " to " + list().contentY);
            previous = list().contentY;
        }
        mouseRelease(bar, x, 110);
        compare(list().contentY, previous);
    }
}
