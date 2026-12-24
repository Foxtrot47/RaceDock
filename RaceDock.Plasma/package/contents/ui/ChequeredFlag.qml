// SPDX-License-Identifier: GPL-3.0-or-later
pragma ComponentBehavior: Bound

import QtQuick

/// Chequered tiles for a finished session, the same mark the Windows widget and flyout draw.
Canvas {
    id: flag

    property real tile: 4
    property real topLeftRadius: 0
    property real topRightRadius: 0
    property real bottomRightRadius: 0
    property real bottomLeftRadius: 0

    onWidthChanged: requestPaint()
    onHeightChanged: requestPaint()

    onPaint: {
        const context = getContext("2d");
        context.reset();
        context.beginPath();
        context.moveTo(topLeftRadius, 0);
        context.lineTo(width - topRightRadius, 0);
        context.arcTo(width, 0, width, topRightRadius, topRightRadius);
        context.lineTo(width, height - bottomRightRadius);
        context.arcTo(width, height, width - bottomRightRadius, height, bottomRightRadius);
        context.lineTo(bottomLeftRadius, height);
        context.arcTo(0, height, 0, height - bottomLeftRadius, bottomLeftRadius);
        context.lineTo(0, topLeftRadius);
        context.arcTo(0, 0, topLeftRadius, 0, topLeftRadius);
        context.closePath();
        context.clip();
        context.fillStyle = "#F5F5F5";
        context.fillRect(0, 0, width, height);
        context.fillStyle = "#16181C";
        for (let row = 0; row * tile < height; ++row) {
            for (let column = row % 2; column * tile < width; column += 2)
                context.fillRect(column * tile, row * tile, tile, tile);
        }
    }
}
