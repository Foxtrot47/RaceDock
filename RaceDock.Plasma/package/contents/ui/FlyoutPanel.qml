// SPDX-License-Identifier: GPL-3.0-or-later
pragma ComponentBehavior: Bound

import QtQuick
import QtQuick.Layouts
import QtQuick.Templates
import org.kde.kirigami as Kirigami
import org.kde.ksvg as KSvg
// PlasmaCore must be imported for KSvg to pick up the active Plasma theme.
// qmllint disable unused-imports
import org.kde.plasma.core as PlasmaCore
// qmllint enable unused-imports
import org.kde.plasma.components as PlasmaComponents3

/// The same flyout body is used inside Plasma's anchored applet popup and the pinned top-level window.
Item {
    id: panel

    required property var client
    readonly property var state: client ? client.flyoutState : ({ mode: "hidden", rows: [], columns: [], schedule: [] })
    property bool pinned: false
    property var hostWindow: null

    signal pinRequested(bool shouldPin)
    signal closeRequested()
    signal configureRequested()

    readonly property int tableHeaderHeight: 24
    /// Every badge in the header is the same size, whatever it says.
    readonly property size badgeSize: Qt.size(64, 24)
    /// The feed tabs belong to a classification; the schedule has nothing to switch between.
    readonly property bool feedTabsVisible: state.mode === "live" && (state.feeds || []).length > 0
    readonly property real feedTabsHeight: feedTabsVisible ? feedTabs.implicitHeight + 6 : 0
    readonly property real rowHeight: 50
    readonly property real frameHorizontalMargins: pinned
        ? plasmaFrame.margins.left + plasmaFrame.margins.right : 0
    readonly property real frameVerticalMargins: pinned
        ? plasmaFrame.margins.top + plasmaFrame.margins.bottom : 0
    /// The position column, the row's own left inset and the margins around the list take 52 px. The scroll
    /// bar only takes space when there is something to scroll, as on Windows.
    readonly property real classificationWidth: 52 + (state.driverColumnWidth || 180)
        + (state.columns || []).reduce((sum, column) => sum + (column.visible ? column.width : 0), 0)
        + ((state.rows || []).length > maximumVisibleRows ? classificationBar.implicitWidth : 0)
    readonly property int maximumVisibleRows: 12

    // Core's width leaves room for the Windows chrome, which this classification does not have.
    implicitWidth: Math.max(430, state.mode === "live" ? classificationWidth : state.width || 460)
        + frameHorizontalMargins
    // The schedule sizes itself independently of the classification rows.
    // Core's height is tuned for the classification rows, which the schedule does not have.
    implicitHeight: state.mode === "schedule"
        ? Math.max(230, 69 + scheduleView.implicitHeight) + frameVerticalMargins
        // Account for the QML frame/header and the larger live rows while preserving the WinUI
        // limit of twelve visible rows before scrolling.
        : Math.max(230, (state.height || 420) - 7 + Math.min(maximumVisibleRows, (state.rows || []).length) * 8)
            + feedTabsHeight + frameVerticalMargins

    focus: true
    Keys.onEscapePressed: function (event) {
        panel.closeRequested();
        event.accepted = true;
    }

    // The anchored popup already has Plasma's Breeze surface. Only the detached pinned window
    // needs its own background; using the same SVG frame keeps the two hosts visually consistent.
    KSvg.FrameSvgItem {
        id: plasmaFrame
        anchors.fill: parent
        imagePath: "widgets/background"
        visible: panel.pinned
    }

    ColumnLayout {
        anchors.fill: parent
        anchors.leftMargin: panel.pinned ? plasmaFrame.margins.left : 1
        anchors.rightMargin: panel.pinned ? plasmaFrame.margins.right : 1
        anchors.topMargin: panel.pinned ? plasmaFrame.margins.top : 1
        anchors.bottomMargin: panel.pinned ? plasmaFrame.margins.bottom : 1
        spacing: 0

        Item {
            id: header
            Layout.fillWidth: true
            Layout.preferredHeight: 49

            // Event name with the session info directly under it, in the same column. The name
            // scrolls when it is wider than the available width.
            ColumnLayout {
                anchors.left: parent.left
                anchors.leftMargin: 14
                anchors.right: actions.left
                anchors.rightMargin: 8
                anchors.verticalCenter: parent.verticalCenter
                spacing: 1

                MarqueeText {
                    Layout.fillWidth: true
                    Layout.preferredHeight: 17
                    text: panel.state.title || "RaceDock"
                    textColor: Kirigami.Theme.textColor
                    pixelSize: 14
                    bold: true
                }

                RaceDockText {
                    Layout.fillWidth: true
                    visible: panel.state.mode !== "schedule"
                    text: {
                        const parts = [];
                        if (panel.state.session) parts.push(panel.state.session);
                        if (panel.state.circuit) parts.push(panel.state.circuit);
                        if (panel.state.progress) parts.push(panel.state.progress);
                        return parts.join(" · ");
                    }
                    color: Kirigami.Theme.disabledTextColor
                    font.pixelSize: 11
                    elide: Text.ElideRight
                    maximumLineCount: 1
                }
            }

            // The drag handle sits above the title, not below it: a sibling item that is on top
            // swallows the press, so a MouseArea declared before the labels never saw the drag.
            // The action buttons stay on top of it, so pin/close still click normally.
            MouseArea {
                id: dragArea
                anchors.fill: parent
                acceptedButtons: Qt.LeftButton
                enabled: panel.pinned
                cursorShape: panel.pinned ? Qt.SizeAllCursor : Qt.ArrowCursor
                property bool dragging: false
                property real pressX: 0
                property real pressY: 0

                onPressed: function (mouse) {
                    if (!panel.pinned || !panel.hostWindow)
                        return;
                    // Let the compositor move the window when it supports it; this is the only
                    // route on Wayland, where setting x/y is ignored.
                    if (panel.hostWindow.startSystemMove && panel.hostWindow.startSystemMove())
                        return;
                    // Fallback for a window that refuses a system move: drag it by hand.
                    dragging = true;
                    pressX = mouse.x;
                    pressY = mouse.y;
                }

                onPositionChanged: function (mouse) {
                    if (!dragging || !panel.hostWindow)
                        return;
                    panel.hostWindow.x += mouse.x - pressX;
                    panel.hostWindow.y += mouse.y - pressY;
                }

                onReleased: dragging = false
                onCanceled: dragging = false
            }

            Row {
                id: actions
                anchors.right: parent.right
                anchors.rightMargin: 8
                anchors.verticalCenter: parent.verticalCenter
                spacing: 4

                // A healthy live feed needs no badge, as on Windows: only a problem or a replay is
                // worth the space.
                Rectangle {
                    objectName: "statusBadge"
                    anchors.verticalCenter: parent.verticalCenter
                    visible: !(panel.client && panel.client.connected)
                        || (panel.state.viewMode || "live") !== "live"
                    width: panel.badgeSize.width
                    height: panel.badgeSize.height
                    radius: 7
                    color: Qt.alpha(Kirigami.Theme.textColor, 0.07)

                    Row {
                        id: statusRow
                        anchors.centerIn: parent
                        spacing: 4

                        Rectangle {
                            anchors.verticalCenter: parent.verticalCenter
                            width: 6
                            height: 6
                            radius: 3
                            color: panel.client && panel.client.connected
                                ? Kirigami.Theme.positiveTextColor : Kirigami.Theme.negativeTextColor
                        }

                        RaceDockText {
                            anchors.verticalCenter: parent.verticalCenter
                            text: {
                                if (!(panel.client && panel.client.connected))
                                    return "OFFLINE";
                                const view = panel.state.viewMode || "live";
                                return view === "scenario" ? "SCENARIO" : view === "archive" ? "ARCHIVE" : "";
                            }
                            color: Kirigami.Theme.disabledTextColor
                            font.pixelSize: 9
                            font.weight: Font.DemiBold
                        }
                    }
                }

                ChequeredFlag {
                    objectName: "chequeredBadge"
                    anchors.verticalCenter: parent.verticalCenter
                    visible: panel.state.mode === "live" && panel.state.finished === true
                    width: panel.badgeSize.width
                    height: panel.badgeSize.height
                    topLeftRadius: 7
                    topRightRadius: 7
                    bottomRightRadius: 7
                    bottomLeftRadius: 7
                    Accessible.role: Accessible.StaticText
                    Accessible.name: "Chequered flag"
                }

                Rectangle {
                    objectName: "trackBadge"
                    anchors.verticalCenter: parent.verticalCenter
                    visible: panel.state.finished !== true
                        && !!panel.state.trackLabel && panel.state.trackLabel.length > 0
                    width: panel.badgeSize.width
                    height: panel.badgeSize.height
                    radius: 7
                    color: panel.state.trackColor || "#5C606A"

                    RaceDockText {
                        objectName: "trackLabel"
                        anchors.fill: parent
                        anchors.leftMargin: 3
                        anchors.rightMargin: 3
                        text: panel.state.trackLabel || ""
                        color: panel.state.trackTextColor || "#FFFFFF"
                        font.pixelSize: 11
                        font.bold: true
                        horizontalAlignment: Text.AlignHCenter
                        verticalAlignment: Text.AlignVCenter
                        // Longer labels take smaller letters rather than a wider badge.
                        fontSizeMode: Text.HorizontalFit
                        minimumPixelSize: 8
                        elide: Text.ElideRight
                        maximumLineCount: 1
                    }
                }

                PlasmaComponents3.ToolButton {
                    width: 28
                    height: 28
                    icon.name: "settings-configure"
                    Accessible.name: "Configure RaceDock"
                    onClicked: panel.configureRequested()
                }

                PlasmaComponents3.ToolButton {
                    width: 28
                    height: 28
                    icon.name: panel.pinned ? "window-unpin" : "window-pin"
                    checkable: true
                    checked: panel.pinned
                    Accessible.name: panel.pinned ? "Unpin and return to the flyout" : "Pin as a movable overlay"
                    // The host owns the pinned state, so the button only asks for a change. A
                    // checkable button drops its own `checked` binding when it is clicked, so
                    // put the binding back and let the host decide the final state.
                    onClicked: {
                        panel.pinRequested(!panel.pinned);
                        checked = Qt.binding(function () { return panel.pinned; });
                    }
                }

                PlasmaComponents3.ToolButton {
                    width: 28
                    height: 28
                    icon.name: "window-close"
                    Accessible.name: panel.pinned ? "Close the classification window" : "Close the classification"
                    onClicked: panel.closeRequested()
                }
            }
        }

        FeedTabs {
            id: feedTabs
            Layout.fillWidth: true
            Layout.leftMargin: 10
            Layout.rightMargin: 10
            Layout.bottomMargin: 6
            visible: panel.feedTabsVisible
            feeds: panel.state.feeds || []
            selectedFeed: panel.state.selectedFeed || ""
            allowAuto: panel.state.allowAutoFeed !== false
            onFeedRequested: function (championship) {
                panel.client.command("flyoutFeed", championship || "auto", () => panel.client.refreshFlyout());
            }
        }

        Item {
            Layout.fillWidth: true
            Layout.fillHeight: true

            ColumnLayout {
                anchors.fill: parent
                anchors.leftMargin: 6
                anchors.rightMargin: 6
                anchors.topMargin: 1
                anchors.bottomMargin: 2
                spacing: 0
                visible: panel.state.mode === "live"

                Item {
                    Layout.fillWidth: true
                    Layout.preferredHeight: panel.tableHeaderHeight

                    Row {
                        anchors.fill: parent
                        spacing: 0

                        Item {
                            width: 34
                            height: parent.height
                            RaceDockText {
                                anchors.centerIn: parent
                                text: "POS"
                                color: Kirigami.Theme.disabledTextColor
                                font.pixelSize: 8
                                font.bold: true
                            }
                        }

                        Item {
                            width: panel.state.driverColumnWidth || 180
                            height: parent.height
                            RaceDockText {
                                anchors.left: parent.left
                                anchors.leftMargin: 2
                                anchors.verticalCenter: parent.verticalCenter
                                text: "DRIVER"
                                color: Kirigami.Theme.disabledTextColor
                                font.pixelSize: 8
                                font.bold: true
                            }
                        }

                        Repeater {
                            model: panel.state.columns || []

                            delegate: Item {
                                id: columnCell
                                required property var modelData
                                readonly property var column: modelData
                                width: column.visible ? column.width : 0
                                height: parent.height
                                visible: width > 0

                                RaceDockText {
                                    anchors.fill: parent
                                    anchors.leftMargin: 1.5
                                    anchors.rightMargin: 1.5
                                    visible: columnCell.column.key !== "sectors"
                                    text: columnCell.column.label || ""
                                    color: Kirigami.Theme.disabledTextColor
                                    font.pixelSize: 9
                                    font.bold: true
                                    horizontalAlignment: columnCell.column.align === "center" ? Text.AlignHCenter
                                        : columnCell.column.align === "right" ? Text.AlignRight : Text.AlignLeft
                                    verticalAlignment: Text.AlignVCenter
                                    maximumLineCount: 1
                                }

                                // Sector times get one header per sector, not one combined label.
                                Row {
                                    id: sectorHeader
                                    anchors.fill: parent
                                    visible: columnCell.column.key === "sectors"

                                    Repeater {
                                        model: ["S1", "S2", "S3"]

                                        delegate: RaceDockText {
                                            required property string modelData
                                            required property int index
                                            // Size from the Row's id, not `parent`: a delegate can
                                            // briefly outlive its parent while a column is rebuilt.
                                            width: sectorHeader.width / 3
                                            height: sectorHeader.height
                                            text: modelData
                                            color: Kirigami.Theme.disabledTextColor
                                            font.pixelSize: 9
                                            font.bold: true
                                            horizontalAlignment: Text.AlignHCenter
                                            verticalAlignment: Text.AlignVCenter
                                            maximumLineCount: 1
                                        }
                                    }
                                }
                            }
                        }
                    }
                }

                ListView {
                    id: classification
                    objectName: "classification"
                    Layout.fillWidth: true
                    Layout.fillHeight: true
                    clip: true
                    spacing: 0

                    readonly property var rows: panel.state.rows || []
                    readonly property string championship: panel.state.championship || ""

                    // Every poll brings a new rows array, and a list given a new model rebuilds and jumps to
                    // the top. The model is only one slot per row; the delegates look their data up by index.
                    model: ListModel {
                        id: rowSlots
                    }

                    function syncSlots() {
                        while (rowSlots.count < rows.length)
                            rowSlots.append({});
                        if (rowSlots.count > rows.length)
                            rowSlots.remove(rows.length, rowSlots.count - rows.length);
                    }

                    onRowsChanged: syncSlots()
                    onChampionshipChanged: positionViewAtBeginning()

                    // A bare handle: Plasma's own scroll bar is wider and draws a separator down the list.
                    ScrollBar.vertical: ScrollBar {
                        id: classificationBar
                        objectName: "classificationScrollBar"
                        implicitWidth: 8
                        padding: 1
                        minimumSize: 0.1
                        visible: size < 1

                        contentItem: Rectangle {
                            radius: width / 2
                            color: Kirigami.Theme.textColor
                            opacity: classificationBar.pressed ? 0.6 : classificationBar.hovered ? 0.45 : 0.25
                        }
                    }

                    delegate: ClassificationRow {
                        required property int index
                        width: classification.width
                        // A removed row can outlive its data for a moment.
                        row: classification.rows[index] || ({})
                        columns: panel.state.columns || []
                        driverWidth: panel.state.driverColumnWidth || 180
                        showManufacturerLogos: panel.state.showManufacturerLogos === true
                        animations: true
                        rowIndex: index
                    }
                }

                RaceDockText {
                    Layout.fillWidth: true
                    Layout.preferredHeight: 36
                    visible: !panel.state.rows || panel.state.rows.length === 0
                    text: panel.state.emptyMessage || "Waiting for timing data…"
                    color: Kirigami.Theme.disabledTextColor
                    font.pixelSize: 10
                    wrapMode: Text.Wrap
                }
            }

            ScheduleView {
                id: scheduleView
                anchors.fill: parent
                anchors.leftMargin: 12
                anchors.rightMargin: 12
                anchors.topMargin: 1
                anchors.bottomMargin: 12
                visible: panel.state.mode === "schedule"
                schedule: panel.state.schedule || []
            }

            Column {
                anchors.centerIn: parent
                width: parent.width - 40
                spacing: 8
                visible: panel.state.mode === "hidden"

                RaceDockText {
                    width: parent.width
                    text: panel.client && panel.client.serviceAvailable
                        ? "No session is on track right now."
                        : "RaceDock service is not available."
                    color: Kirigami.Theme.textColor
                    font.pixelSize: 12
                    font.bold: true
                    horizontalAlignment: Text.AlignHCenter
                    wrapMode: Text.Wrap
                }

                RaceDockText {
                    width: parent.width
                    text: panel.client && panel.client.serviceAvailable
                        ? "The panel will show the next published session when one is available."
                        : (panel.client && panel.client.lastError ? panel.client.lastError
                            : "Install or start racedock-service, then try again.")
                    color: Kirigami.Theme.disabledTextColor
                    font.pixelSize: 10
                    horizontalAlignment: Text.AlignHCenter
                    wrapMode: Text.Wrap
                }
            }
        }
    }
}
