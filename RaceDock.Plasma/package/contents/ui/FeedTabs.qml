// SPDX-License-Identifier: GPL-3.0-or-later
pragma ComponentBehavior: Bound

import QtQuick
import org.kde.kirigami as Kirigami
import org.kde.plasma.components as PlasmaComponents3

/// The flyout's live-feed tabs: one per championship the service can show, plus Auto while the
/// flyout follows the rotation. Which tabs exist and which is selected is decided by the service.
Flow {
    id: tabs

    property var feeds: []
    property string selectedFeed: ""
    property bool allowAuto: true

    /// An empty championship means Auto.
    signal feedRequested(string championship)

    spacing: 2

    Tab {
        visible: tabs.allowAuto
        label: "Auto"
        tooltip: "Follow the panel rotation"
        selected: tabs.selectedFeed.length === 0
        accent: Kirigami.Theme.highlightColor
        onClicked: tabs.feedRequested("")
    }

    // Auto is a mode rather than a series, so a hairline keeps it out of the feed list.
    Item {
        visible: tabs.allowAuto
        width: 9
        height: 26

        Rectangle {
            x: 2
            anchors.verticalCenter: parent.verticalCenter
            width: 1
            height: 14
            color: Kirigami.Theme.disabledTextColor
            opacity: 0.4
        }
    }

    Repeater {
        model: tabs.feeds

        delegate: Tab {
            required property var modelData
            championship: modelData.championship
            label: modelData.label
            tooltip: modelData.tooltip
            finished: modelData.finished === true
            selected: modelData.selected === true
            accent: modelData.accent
            onClicked: tabs.feedRequested(modelData.championship)
        }
    }

    component Tab: MouseArea {
        id: tab

        property string championship: ""
        property string label: ""
        property string tooltip: ""
        property bool finished: false
        property bool selected: false
        property color accent: "#7E8798"

        width: content.implicitWidth + 14
        height: 26
        hoverEnabled: true
        activeFocusOnTab: true
        cursorShape: Qt.PointingHandCursor
        Keys.onSpacePressed: clicked(null)
        Keys.onReturnPressed: clicked(null)

        Accessible.role: Accessible.PageTab
        Accessible.name: tooltip
        Accessible.selected: selected
        Accessible.onPressAction: clicked(null)

        Rectangle {
            anchors.fill: parent
            radius: 5
            color: Qt.alpha(Kirigami.Theme.textColor, tab.selected ? 0.1
                : tab.containsMouse || tab.activeFocus ? 0.06 : 0)
        }

        Row {
            id: content
            anchors.centerIn: parent
            spacing: 5

            Kirigami.Icon {
                anchors.verticalCenter: parent.verticalCenter
                visible: tab.championship.length === 0
                width: 12
                height: 12
                source: "view-refresh"
            }

            ChampionshipMark {
                anchors.verticalCenter: parent.verticalCenter
                visible: tab.championship.length > 0
                width: 16
                height: 16
                square: true
                // Desaturated and then dimmed, so an ended mark cannot outshout its own label.
                muted: tab.finished
                opacity: tab.finished ? 0.6 : 1
                championship: tab.championship
                accent: tab.accent
            }

            RaceDockText {
                anchors.verticalCenter: parent.verticalCenter
                text: tab.label
                color: tab.finished ? Kirigami.Theme.disabledTextColor : Kirigami.Theme.textColor
                font.pixelSize: 11
                font.weight: tab.selected ? Font.DemiBold : Font.Normal
            }
        }

        Rectangle {
            anchors.bottom: parent.bottom
            anchors.left: parent.left
            anchors.right: parent.right
            anchors.leftMargin: 7
            anchors.rightMargin: 7
            height: 2
            radius: 1
            visible: tab.selected
            color: tab.accent
        }

        PlasmaComponents3.ToolTip {
            text: tab.tooltip
            visible: tab.containsMouse
            delay: 600
        }
    }
}
