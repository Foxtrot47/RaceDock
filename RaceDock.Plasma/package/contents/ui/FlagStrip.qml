// SPDX-License-Identifier: GPL-3.0-or-later
pragma ComponentBehavior: Bound

import QtQuick

/// The flag down the widget's left edge, as on the Windows taskbar: an amber or red strip with the
/// condition's letters stacked on it, or chequered tiles once the session has finished.
Item {
    id: strip

    property var flag: null
    readonly property bool finished: !!flag && flag.kind === "finished"

    visible: !!flag
    /// 1 on the 40 px Windows strip; taller panels grow the strip up to twice that.
    readonly property real growth: Math.min(2, Math.max(1, height / 40))
    /// Three letters need 36 px at full size, so a short panel shares out the height it has.
    readonly property real letterHeight: Math.min(12 * growth,
        height / (flag && flag.code ? flag.code.length : 1))
    implicitWidth: 11 * growth

    Rectangle {
        anchors.fill: parent
        visible: !strip.finished
        topLeftRadius: 2
        bottomLeftRadius: 2
        color: strip.flag ? strip.flag.color : "transparent"

        Column {
            anchors.centerIn: parent

            Repeater {
                model: strip.flag && strip.flag.code ? strip.flag.code.split("") : []

                delegate: RaceDockText {
                    required property string modelData
                    width: strip.width
                    height: strip.letterHeight
                    text: modelData
                    color: strip.flag && strip.flag.textColor ? strip.flag.textColor : "#000000"
                    font.pixelSize: Math.max(1, Math.floor(strip.letterHeight * 0.75))
                    font.weight: Font.DemiBold
                    horizontalAlignment: Text.AlignHCenter
                    verticalAlignment: Text.AlignVCenter
                }
            }
        }
    }

    ChequeredFlag {
        anchors.fill: parent
        visible: strip.finished
        topLeftRadius: 2
        bottomLeftRadius: 2
    }
}
