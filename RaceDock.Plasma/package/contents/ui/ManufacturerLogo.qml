// SPDX-License-Identifier: GPL-3.0-or-later
pragma ComponentBehavior: Bound

import QtQuick
import QtQuick.Effects
import QtQuick.Window
import org.kde.kirigami as Kirigami

/// Shared manufacturer mark renderer for the compact strip and classification rows.
/// Monochrome artwork takes its manifest brand tint. Only neutral tints that lack contrast adapt
/// to the active theme; saturated brand accents are never replaced. Manifest-marked artwork keeps
/// its original colors, and championship marks select their own light/dark artwork variants.
Item {
    id: logo

    property string asset: ""
    /// Replaces `asset` on a dark theme, for a mark that is too dark to read there.
    property string darkAsset: ""
    property color accent: "#FFFFFF"
    property bool preserveColors: false

    function luminance(color) {
        function channel(value) {
            return value <= 0.04045 ? value / 12.92 : Math.pow((value + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * channel(color.r) + 0.7152 * channel(color.g) + 0.0722 * channel(color.b);
    }

    readonly property string themedAsset: darkAsset && luminance(Kirigami.Theme.textColor) > 0.5
        ? darkAsset : asset

    readonly property color visibleAccent: {
        const highest = Math.max(accent.r, accent.g, accent.b);
        const lowest = Math.min(accent.r, accent.g, accent.b);
        const foreground = luminance(accent);
        const background = luminance(Kirigami.Theme.backgroundColor);
        const contrast = (Math.max(foreground, background) + 0.05)
            / (Math.min(foreground, background) + 0.05);
        return highest - lowest < 0.12 && contrast < 3
            ? Kirigami.Theme.textColor : accent;
    }

    Image {
        id: artwork
        anchors.fill: parent
        // Windows insets the mark 2 px in its 26 px slot.
        anchors.margins: logo.width / 13
        source: logo.themedAsset ? "logos/" + logo.themedAsset : ""
        // Software renderers cannot run the tint, so they show the artwork itself.
        visible: logo.preserveColors || GraphicsInfo.api === GraphicsInfo.Software
        fillMode: Image.PreserveAspectFit
        asynchronous: true
        smooth: true
        mipmap: true
        sourceSize: Qt.size(Math.ceil(width * Screen.devicePixelRatio),
            Math.ceil(height * Screen.devicePixelRatio))
    }

    // Colorization multiplies by the source's brightness, which leaves black artwork black. Contrast -1
    // flattens every colour to mid grey and brightness 0.5 lifts it to white, so only the shape counts.
    MultiEffect {
        anchors.fill: artwork
        source: artwork
        visible: !logo.preserveColors
        contrast: -1
        brightness: 0.5
        colorization: 1
        colorizationColor: logo.visibleAccent
    }
}
