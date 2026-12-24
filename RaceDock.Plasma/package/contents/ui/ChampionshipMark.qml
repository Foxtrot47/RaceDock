// SPDX-License-Identifier: GPL-3.0-or-later
pragma ComponentBehavior: Bound

import QtQuick
import QtQuick.Effects
import org.kde.kirigami as Kirigami

/// Championship artwork shared by the idle panel strip and schedule flyout.
Item {
    id: mark

    property string championship: ""
    property string shortName: ""
    property color accent: "#7E8798"
    /// Use the compact square mark, for a slot too small to read the wide artwork in.
    property bool square: false
    /// Drain the colour, for a session that has ended.
    property bool muted: false

    readonly property var assets: ({
        Formula1: "f1-wide",
        Formula2: "f2-wide",
        Formula3: "f3-wide",
        F1Academy: "f1academy-wide",
        FormulaE: "formulae-flat",
        MotoGp: "motogp-wide",
        Moto2: "moto2",
        Moto3: "moto3",
        WorldRallyChampionship: "wrc-wide",
        GtWorldChallengeEurope: "gtwc-wide",
        WorldEnduranceChampionship: "wec-wide",
        EuropeanLeMansSeries: "elms-wide",
        MichelinLeMansCup: "mlmc-wide",
        Imsa: "imsa-wide",
        Dtm: "dtm-wide-flat",
        IndyCar: "indycar-wide",
        NascarCup: "nascar-wide",
        NascarXfinity: "nascar-wide",
        NascarTrucks: "nascar-wide"
    })
    readonly property var squareAssets: ({
        Formula1: "f1",
        Formula2: "f2",
        Formula3: "f3",
        F1Academy: "f1academy",
        FormulaE: "formulae",
        MotoGp: "motogp",
        Moto2: "motogp",
        Moto3: "motogp",
        WorldRallyChampionship: "wrc",
        GtWorldChallengeEurope: "gtwc",
        WorldEnduranceChampionship: "wec",
        EuropeanLeMansSeries: "elms",
        MichelinLeMansCup: "mlmc",
        Imsa: "imsa",
        Dtm: "dtm",
        IndyCar: "indycar",
        NascarCup: "nascar",
        NascarXfinity: "nascar",
        NascarTrucks: "nascar"
    })
    readonly property string asset: (square ? squareAssets : assets)[championship] || ""
    readonly property bool lightArtwork: Kirigami.Theme.textColor.r * 0.2126
        + Kirigami.Theme.textColor.g * 0.7152
        + Kirigami.Theme.textColor.b * 0.0722 > 0.5
    readonly property bool monochrome: ["MotoGp", "Moto2", "Moto3",
        "EuropeanLeMansSeries", "MichelinLeMansCup"].indexOf(championship) >= 0
    /// Which theme's artwork to draw. NASCAR's wordmark ships its own dark-theme file; its square
    /// mark is colour bars that read on either.
    readonly property string variant: !lightArtwork ? ""
        : monochrome ? "-light"
        : asset === "nascar-wide" ? "-dark" : ""

    Rectangle {
        anchors.fill: parent
        visible: !mark.asset || artwork.status === Image.Error
        radius: Math.min(width, height) * 0.15
        color: mark.accent

        RaceDockText {
            anchors.centerIn: parent
            width: parent.width - 6
            text: mark.shortName
            color: "white"
            font.pixelSize: Math.min(10, parent.height * 0.35)
            font.bold: true
            elide: Text.ElideRight
            horizontalAlignment: Text.AlignHCenter
            maximumLineCount: 1
        }
    }

    Image {
        id: artwork
        anchors.fill: parent
        visible: !!mark.asset
        source: mark.asset
            ? "logos/championships/" + mark.asset + mark.variant + ".png"
            : ""
        fillMode: Image.PreserveAspectFit
        smooth: true
        mipmap: true
    }

    // Drawn over the source, like ManufacturerLogo, so a software renderer still shows the mark.
    MultiEffect {
        anchors.fill: parent
        source: artwork
        visible: mark.muted && !!mark.asset
        saturation: -1
    }
}
