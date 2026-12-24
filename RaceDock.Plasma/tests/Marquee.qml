// SPDX-License-Identifier: GPL-3.0-or-later
// The scrolling labels in the panel and the flyout. It needs no sidecar or session bus:
//
//   QT_QPA_PLATFORM=offscreen qmltestrunner -input RaceDock.Plasma/tests/Marquee.qml
import QtQuick
import QtTest
import "../package/contents/ui"

TestCase {
    name: "RaceDockMarquee"
    when: windowShown
    visible: true
    width: 400
    height: 100

    MarqueeText {
        id: panelLabel
        width: 110
        text: "National Debt Relief 250 Kennametal Pole Qualifying"
    }

    MarqueeText {
        id: flyoutLabel
        y: 30
        width: 200
        pixelSize: 14
        bold: true
        text: "NASCAR Xfinity Series · National Debt Relief 250 Kennametal Pole Qualifying"
    }

    MarqueeText {
        id: shortLabel
        y: 60
        width: 200
        text: "Monza"
    }

    function offset(marquee) {
        return -marquee.children[0].x;
    }

    function test_both_hosts_scroll_at_one_speed() {
        tryVerify(() => offset(panelLabel) > 0 && offset(flyoutLabel) > 0, 3000);
        const panelStart = offset(panelLabel);
        const flyoutStart = offset(flyoutLabel);
        wait(2000);
        const panelMoved = offset(panelLabel) - panelStart;
        const flyoutMoved = offset(flyoutLabel) - flyoutStart;
        verify(panelMoved > 20 && panelMoved <= 42, "moved " + panelMoved + " px in 2 s");
        verify(Math.abs(panelMoved - flyoutMoved) <= 2, panelMoved + " against " + flyoutMoved);
        compare(offset(shortLabel), 0);
    }

    function test_new_text_starts_from_the_left() {
        tryVerify(() => offset(panelLabel) > 0, 3000);
        panelLabel.text = "Another event name that is also far too long to fit";
        compare(offset(panelLabel), 0);
        panelLabel.text = "Short";
        wait(1200);
        compare(offset(panelLabel), 0);
    }

    function test_turns_around_at_the_end() {
        panelLabel.text = "Just a bit too wide";
        panelLabel.width = panelLabel.implicitWidth - 2;
        tryVerify(() => offset(panelLabel) === panelLabel.overflow, 4000);
        tryVerify(() => offset(panelLabel) === 0, 4000);
    }
}
