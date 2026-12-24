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
    implicitWidth: 11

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
                    height: 12
                    text: modelData
                    color: strip.flag && strip.flag.textColor ? strip.flag.textColor : "#000000"
                    font.pixelSize: 9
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
