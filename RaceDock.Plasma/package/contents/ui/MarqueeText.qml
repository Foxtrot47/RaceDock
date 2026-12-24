// SPDX-License-Identifier: GPL-3.0-or-later
pragma ComponentBehavior: Bound

import QtQuick

/// A single-line label that scrolls horizontally when the text is wider than the item, like the
/// Windows flyout's event name. When it fits, the text simply stays put.
Item {
    id: marquee

    property string text: ""
    property color textColor: "#FFFFFF"
    property int pixelSize: 12
    property bool bold: false
    /// Extra room kept between the scrolling text and both edges.
    readonly property real overflow: label.width > width ? Math.ceil(label.width - width) + 8 : 0

    // A text item has no height of its own, so give the marquee a sensible implicit height; a
    // layout that does not set one would otherwise treat it as zero-height.
    implicitHeight: Math.ceil(pixelSize * 1.4)
    /// The text's natural width, so a strip can size itself to the label before it has to scroll.
    implicitWidth: Math.ceil(label.implicitWidth)

    clip: true

    // A new event name or a narrower strip restarts the scroll from the left edge; when the text
    // fits again, snap back so it is never left clipped mid-scroll.
    onTextChanged: {
        label.x = 0;
        if (scroll.running)
            scroll.restart();
    }
    onOverflowChanged: {
        if (overflow <= 0)
            label.x = 0;
    }

    RaceDockText {
        id: label
        y: (parent.height - height) / 2
        text: marquee.text
        color: marquee.textColor
        font.pixelSize: marquee.pixelSize
        font.bold: marquee.bold
        maximumLineCount: 1
    }

    // One whole pixel per tick instead of an animation: a running animation redraws the window on every
    // screen refresh however slowly it moves, which is a lot of GPU work for a label in the panel.
    Timer {
        id: scroll
        property int step: -1
        readonly property bool atEdge: label.x >= 0 || label.x <= -marquee.overflow

        interval: atEdge ? 1000 : 50
        repeat: true
        running: marquee.overflow > 0 && marquee.visible && marquee.Window.visibility !== Window.Hidden
        onTriggered: {
            if (label.x >= 0)
                step = -1;
            else if (label.x <= -marquee.overflow)
                step = 1;
            label.x = Math.max(-marquee.overflow, label.x + step);
        }
    }
}
