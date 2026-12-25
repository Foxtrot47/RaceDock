#!/usr/bin/env bash
# Renders the artwork the Android app ships: small PNG copies of the shared logos, and the launcher icon.
# Android cannot draw SVG files, and the desktop artwork is far larger than a phone row needs.
# Needs rsvg-convert (librsvg). Run it again whenever a logo changes.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
app="$root/RaceDock.Android"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# render <source> <output> <max width> <max height>
render() {
  local source="$1" output="$2" width="$3" height="$4" input="$1" type
  case "$source" in
    *.svg) ;;
    *)
      # librsvg only reads SVG, so a bitmap is wrapped in one to be scaled.
      type="${source##*.}"
      local size; size="$(file -b "$source" | grep -oE '[0-9]+ ?x ?[0-9]+' | head -1 | tr -d ' ')"
      input="$(mktemp "$work/XXXXXX.svg")"
      printf '<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="%s" height="%s"><image width="%s" height="%s" xlink:href="data:image/%s;base64,%s"/></svg>' \
        "${size%x*}" "${size#*x}" "${size%x*}" "${size#*x}" "$type" "$(base64 -w0 "$source")" > "$input" ;;
  esac
  rsvg-convert --unlimited --keep-aspect-ratio --width "$width" --height "$height" --output "$output" "$input"
}

rm -rf "$app/Assets/logos"
mkdir -p "$app/Assets/logos/championships" "$app/Resources/mipmap-xxxhdpi"
for logo in "$root"/RaceDock/Assets/ManufacturerLogos/*.{svg,png,webp}; do
  name="$(basename "$logo")"
  # Some marks exist in two formats, so the original extension stays in the name: ferrari.svg.png.
  render "$logo" "$app/Assets/logos/${name%.png}.png" 96 96
done
for logo in "$root"/RaceDock.Plasma/package/contents/ui/logos/championships/*.png; do
  render "$logo" "$app/Assets/logos/championships/$(basename "$logo")" 216 108
done

icon="$root/RaceDock/Assets/AppIcon/racedock.svg"
body="$(sed '1d;$d' "$icon")"
# An adaptive icon keeps its artwork inside the middle 66 of 108 units.
printf '<svg xmlns="http://www.w3.org/2000/svg" viewBox="-168 -168 1360 1360">%s</svg>' "$body" > "$work/foreground.svg"
rsvg-convert -w 432 -h 432 -o "$app/Resources/mipmap-xxxhdpi/ic_launcher_foreground.png" "$work/foreground.svg"
# The themed icon only uses the shape, so the face is cut out of a plain ring.
shape='<g fill="none" stroke="#fff" stroke-linecap="round"><circle cx="512" cy="512" r="374" stroke-width="58"/><g stroke-width="30"><path d="M512 178v70"/><path d="M512 178v70" transform="rotate(45 512 512)"/><path d="M512 178v70" transform="rotate(90 512 512)"/><path d="M512 178v70" transform="rotate(270 512 512)"/><path d="M512 178v70" transform="rotate(315 512 512)"/></g></g><path d="M512 512 716 278 567 548Z" fill="#fff" stroke="#fff" stroke-width="16"/><circle cx="512" cy="512" r="74" fill="#fff"/>'
printf '<svg xmlns="http://www.w3.org/2000/svg" viewBox="-168 -168 1360 1360">%s</svg>' "$shape" > "$work/mono.svg"
rsvg-convert -w 432 -h 432 -o "$app/Resources/mipmap-xxxhdpi/ic_launcher_monochrome.png" "$work/mono.svg"
