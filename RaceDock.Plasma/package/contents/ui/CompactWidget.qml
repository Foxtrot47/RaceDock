// SPDX-License-Identifier: GPL-3.0-or-later
pragma ComponentBehavior: Bound

import QtQuick
import QtQuick.Layouts
import QtQuick.Window
import org.kde.kirigami as Kirigami

/// The compact panel strip. It deliberately mirrors the Windows taskbar widget: a flag strip on the
/// left edge, the series context, and one cell per visible competitor.
MouseArea {
    id: widget

    required property var client
    readonly property var state: client ? client.widgetState : ({ mode: "hidden", competitors: [], display: {} })
    readonly property bool live: state.mode === "live"
    readonly property bool idle: state.mode === "idle"
    /// No data and the last call failed. A connected service that says "hidden" still takes no space,
    /// and neither does the moment before the first reply.
    readonly property bool offline: state.mode === "hidden" && !!client
        && !client.connected && client.lastError !== ""
    readonly property var display: state.display || ({})
    /// Mirrors the Windows taskbar's single-row mode: the position card folds into the driver line and
    /// the event and progress share one line, so the whole strip stays one line tall.
    readonly property bool singleRow: display.singleRow === true
    readonly property string idleHeadline: {
        const idle = widget.state.idle || {};
        const title = idle.headline || "";
        const mark = idle.championshipShort || idle.logoText || "";
        const prefix = mark ? mark + " · " : "";
        return prefix && title.indexOf(prefix) === 0 ? title.slice(prefix.length) : title;
    }
    /// Windows drops the separator so the detail does not read as one run of dots after the headline.
    readonly property string idleDetail: state.idle && state.idle.detail
        ? state.idle.detail.replace(" · ", " ") : ""
    /// The idle strip grows to fit "event detail" side by side in single-row mode, like the Windows view.
    /// Windows reserves 210 px for the two-row strip and 63 px of chrome (padding, logo, gap) plus
    /// the natural text widths for the single line.
    readonly property real idleWidth: singleRow
        ? Math.min(520 * unit, Math.max(210 * unit,
            71 * unit + idleEventInline.implicitWidth + idleDetailInline.implicitWidth))
        : 210 * unit

    readonly property int cellCount: Math.max(1, display.competitorCount || 5)
    /// The context takes its text's width up to the Windows limits, and the cells share the rest.
    readonly property real contextLimit: (singleRow ? 170 : 130) * unit

    // The Windows metrics are for a 40 px strip with two 17 px rows. Plasma's panel can be any height,
    // so everything below derives from the height the panel really gives the strip.
    readonly property real stripHeight: height > 0 ? height : 40
    /// Growth on panels taller than the Windows taskbar, capped so a huge panel stays sensible.
    readonly property real growth: Math.min(2, Math.max(1, stripHeight / 40))
    readonly property int rowHeight: Math.floor(Math.min(17 * growth, stripHeight / 2))
    readonly property bool oneLine: singleRow || offline
    readonly property real verticalMargin: oneLine ? 0
        : Math.floor((stripHeight - 2 * rowHeight) / 2)
    /// Widths, artwork and gaps follow the text, so a shorter strip keeps its proportions.
    readonly property real unit: live ? textSize(12) / 12 : textSize(13) / 13

    /// A font size that fits its line: 13 px is the most a 17 px row holds, hence the 0.77.
    function textSize(base: int): int {
        const line = oneLine ? stripHeight : rowHeight;
        return Math.max(1, Math.floor(Math.min(base * growth, line * 0.77)));
    }

    signal toggleRequested()

    implicitWidth: offline ? offlineRow.implicitWidth + 13 * unit
        : state.mode === "hidden" ? 0
        : idle ? idleWidth
        : contextLimit + cellCount * (singleRow ? 84 : 78) * unit
    // The Windows taskbar height, used only when nothing else sets one. The panel decides the real
    // height, so there is no minimum or maximum here.
    implicitHeight: 40

    Layout.minimumWidth: implicitWidth
    Layout.preferredWidth: implicitWidth
    Layout.maximumWidth: implicitWidth
    Layout.preferredHeight: implicitHeight

    hoverEnabled: true
    acceptedButtons: Qt.LeftButton
    cursorShape: Qt.PointingHandCursor
    onClicked: widget.toggleRequested()

    Accessible.role: Accessible.Button
    Accessible.name: {
        if (widget.state.mode === "live")
            return (widget.state.fullEvent || widget.state.event || "RaceDock")
                + (widget.state.session ? ", " + widget.state.session : "")
                + (widget.state.progress ? ", " + widget.state.progress : "");
        if (widget.state.mode === "idle" && widget.state.idle)
            return widget.idleHeadline + ", " + widget.state.idle.detail;
        if (widget.offline)
            return "RaceDock service unavailable";
        return "RaceDock";
    }
    Accessible.description: widget.state.alert ? widget.state.alert.title
        : widget.state.flag ? widget.state.flag.label : ""
    Accessible.onPressAction: widget.toggleRequested()

    Rectangle {
        anchors.fill: parent
        radius: 5
        color: widget.containsMouse ? Qt.alpha(Kirigami.Theme.textColor, 0.08) : "transparent"
    }

    // Without this the widget is 0 px wide when the service cannot start, and looks uninstalled.
    RowLayout {
        id: offlineRow
        anchors.fill: parent
        anchors.leftMargin: 7 * widget.unit
        anchors.rightMargin: 6 * widget.unit
        spacing: 6 * widget.unit
        visible: widget.offline

        Kirigami.Icon {
            Layout.preferredWidth: 16 * widget.unit
            Layout.preferredHeight: 16 * widget.unit
            source: "network-disconnect"
        }

        RaceDockText {
            objectName: "offlineLabel"
            text: "RaceDock service unavailable"
            color: Kirigami.Theme.textColor
            opacity: 0.7
            font.pixelSize: widget.textSize(13)
            verticalAlignment: Text.AlignVCenter
            maximumLineCount: 1
        }
    }

    // The strip sits against the widget's left edge, outside the content margins, as on Windows.
    FlagStrip {
        id: flagStrip
        anchors.left: parent.left
        anchors.top: parent.top
        anchors.bottom: parent.bottom
        width: implicitWidth
        visible: widget.live && !!flag
        flag: widget.state.flag || null
    }

    // The Windows taskbar layout: a context column on the left carries the event and progress, and
    // the competitor cells take the rest of the strip. Two-row mode stacks the event and progress;
    // single-row mode puts "event · progress" on one line and folds each position into the driver
    // line instead of drawing a marker.
    RowLayout {
        anchors.fill: parent
        anchors.leftMargin: (flagStrip.visible ? flagStrip.width : 0) + (widget.singleRow ? 4 : 6) * widget.unit
        anchors.rightMargin: 2
        anchors.topMargin: widget.verticalMargin
        anchors.bottomMargin: widget.verticalMargin
        spacing: 6 * widget.unit
        visible: widget.live

        ColumnLayout {
            id: contextColumn
            readonly property real limit: widget.contextLimit - (widget.singleRow ? 6 : 10) * widget.unit
            readonly property real textWidth: widget.singleRow ? contextLine.implicitWidth
                : Math.max(eventLabel.implicitWidth, progressLabel.implicitWidth)
            Layout.preferredWidth: Math.min(limit, Math.max(62 * widget.unit, textWidth))
            Layout.maximumWidth: Layout.preferredWidth
            Layout.fillHeight: true
            spacing: 0

            // Fixed row heights instead of fillHeight: two fill items with different implicit
            // heights are not split evenly, and the event row would collapse.
            MarqueeText {
                id: eventLabel
                Layout.fillWidth: true
                Layout.preferredHeight: widget.rowHeight
                visible: !widget.singleRow
                text: widget.state.event || widget.state.championshipShort || "RaceDock"
                textColor: Kirigami.Theme.textColor
                pixelSize: widget.textSize(12)
            }

            RaceDockText {
                id: progressLabel
                objectName: "progress"
                Layout.fillWidth: true
                Layout.preferredHeight: widget.rowHeight
                visible: !widget.singleRow
                text: widget.state.progress || ""
                color: Kirigami.Theme.textColor
                opacity: 0.5
                font.pixelSize: widget.textSize(12)
                elide: Text.ElideRight
                verticalAlignment: Text.AlignVCenter
                maximumLineCount: 1
            }

            // Single-row context: one combined line, matching the Windows taskbar.
            MarqueeText {
                id: contextLine
                Layout.fillWidth: true
                Layout.fillHeight: true
                visible: widget.singleRow
                text: (widget.state.event || widget.state.championshipShort || "RaceDock")
                    + (widget.state.progress ? " · " + widget.state.progress : "")
                textColor: Kirigami.Theme.textColor
                pixelSize: widget.textSize(12)
            }
        }

        RowLayout {
            Layout.fillWidth: true
            Layout.fillHeight: true
            spacing: 0

            Repeater {
                model: widget.cellCount

                delegate: Item {
                    id: cell
                    required property int index
                    readonly property var competitor: widget.state.competitors && index < widget.state.competitors.length
                        ? widget.state.competitors[index] : null
                    /// The service formats the interval, including LEAD, exactly as the Windows cell shows it.
                    readonly property string detailText: competitor ? competitor.interval || "—" : "—"
                    /// The Windows widget replaces the position card with a manufacturer mark in
                    /// two-row mode only; single-row keeps the inline position number instead.
                    readonly property bool logoVisible: !widget.singleRow
                        && widget.display.manufacturerLogos === true
                        && !!cell.competitor && !!cell.competitor.manufacturerLogo

                    Layout.fillWidth: true
                    Layout.fillHeight: true

                    RowLayout {
                        anchors.fill: parent
                        spacing: (cell.logoVisible ? 6 : 4) * widget.unit
                        visible: !widget.singleRow

                        ManufacturerLogo {
                            Layout.preferredWidth: 26 * widget.unit
                            Layout.preferredHeight: 26 * widget.unit
                            visible: cell.logoVisible
                            asset: cell.logoVisible ? cell.competitor.manufacturerLogo : ""
                            darkAsset: cell.logoVisible ? cell.competitor.manufacturerLogoDark || "" : ""
                            accent: cell.logoVisible ? cell.competitor.manufacturerLogoColor : "#FFFFFF"
                            preserveColors: cell.logoVisible
                                && cell.competitor.manufacturerLogoPreserveColors === true
                        }

                        Rectangle {
                            Layout.preferredWidth: 26 * widget.unit
                            Layout.preferredHeight: 28 * widget.unit
                            radius: 7 * widget.unit
                            visible: !cell.logoVisible
                            opacity: cell.competitor ? 1 : 0.45

                            gradient: Gradient {
                                orientation: Gradient.Horizontal
                                GradientStop {
                                    position: 0
                                    color: cell.competitor ? cell.competitor.positionColorStart : "#34373F"
                                }
                                GradientStop {
                                    position: 1
                                    color: cell.competitor ? cell.competitor.positionColorEnd : "#535864"
                                }
                            }

                            RaceDockText {
                                anchors.centerIn: parent
                                text: cell.competitor ? cell.competitor.positionLabel : "—"
                                color: "#FFFFFF"
                                font.pixelSize: widget.textSize(13)
                                font.weight: Font.DemiBold
                            }
                        }

                        ColumnLayout {
                            Layout.fillWidth: true
                            Layout.fillHeight: true
                            spacing: 0

                            RaceDockText {
                                Layout.fillWidth: true
                                Layout.preferredHeight: widget.rowHeight
                                text: cell.competitor ? cell.competitor.code : ""
                                color: Kirigami.Theme.textColor
                                font.pixelSize: widget.textSize(12)
                                elide: Text.ElideRight
                                verticalAlignment: Text.AlignVCenter
                                maximumLineCount: 1
                            }

                            RaceDockText {
                                Layout.fillWidth: true
                                Layout.preferredHeight: widget.rowHeight
                                text: cell.detailText
                                color: Kirigami.Theme.textColor
                                opacity: 0.5
                                font.pixelSize: widget.textSize(12)
                                elide: Text.ElideRight
                                verticalAlignment: Text.AlignVCenter
                                maximumLineCount: 1
                            }
                        }
                    }

                    RowLayout {
                        anchors.fill: parent
                        spacing: 4 * widget.unit
                        visible: widget.singleRow

                        RaceDockText {
                            text: cell.competitor ? cell.competitor.positionLabel : "—"
                            color: Kirigami.Theme.textColor
                            opacity: 0.5
                            font.pixelSize: widget.textSize(12)
                            verticalAlignment: Text.AlignVCenter
                        }

                        RaceDockText {
                            text: cell.competitor ? cell.competitor.code : ""
                            color: Kirigami.Theme.textColor
                            font.pixelSize: widget.textSize(12)
                            verticalAlignment: Text.AlignVCenter
                        }

                        RaceDockText {
                            Layout.fillWidth: true
                            text: cell.detailText
                            color: Kirigami.Theme.textColor
                            opacity: 0.5
                            font.pixelSize: widget.textSize(12)
                            elide: Text.ElideRight
                            verticalAlignment: Text.AlignVCenter
                            maximumLineCount: 1
                        }
                    }
                }
            }
        }
    }

    // The Windows idle strip: a 42 x 22 championship mark, then the event above and the
    // session/detail below, scaled to the panel.
    RowLayout {
        anchors.fill: parent
        anchors.leftMargin: 7 * widget.unit
        anchors.rightMargin: 6 * widget.unit
        anchors.topMargin: widget.verticalMargin
        anchors.bottomMargin: widget.verticalMargin
        spacing: (widget.singleRow ? 8 : 10) * widget.unit
        visible: widget.idle

        ChampionshipMark {
            // NASCAR's wordmark is unreadable at this size, so the strip shows its bars alone.
            square: championship.indexOf("Nascar") === 0
            implicitWidth: 42 * widget.unit
            implicitHeight: 22 * widget.unit
            championship: widget.state.idle ? widget.state.idle.championship : ""
            shortName: widget.state.idle ? widget.state.idle.logoText : ""
            accent: widget.state.idle ? widget.state.idle.accent : "#7E8798"
        }

        ColumnLayout {
            Layout.fillWidth: true
            spacing: 0
            visible: !widget.singleRow

            MarqueeText {
                Layout.fillWidth: true
                Layout.preferredHeight: widget.rowHeight
                objectName: "idleEvent"
                text: widget.idleHeadline
                textColor: Kirigami.Theme.textColor
                pixelSize: widget.textSize(13)
            }

            RaceDockText {
                Layout.fillWidth: true
                Layout.preferredHeight: widget.rowHeight
                objectName: "idleDetail"
                text: widget.idleDetail
                color: Kirigami.Theme.textColor
                opacity: 0.5
                font.pixelSize: widget.textSize(13)
                elide: Text.ElideRight
                verticalAlignment: Text.AlignVCenter
                maximumLineCount: 1
            }
        }

        RowLayout {
            Layout.fillWidth: true
            spacing: 8 * widget.unit
            visible: widget.singleRow

            RaceDockText {
                id: idleEventInline
                text: widget.idleHeadline
                color: Kirigami.Theme.textColor
                font.pixelSize: widget.textSize(13)
                elide: Text.ElideRight
                verticalAlignment: Text.AlignVCenter
                maximumLineCount: 1
            }

            RaceDockText {
                id: idleDetailInline
                text: widget.idleDetail
                color: Kirigami.Theme.textColor
                opacity: 0.5
                font.pixelSize: widget.textSize(13)
                elide: Text.ElideRight
                verticalAlignment: Text.AlignVCenter
                maximumLineCount: 1
            }

            Item {
                Layout.fillWidth: true
            }
        }
    }
}
