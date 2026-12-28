#!/bin/sh
# Compile the upstream vector mark into Windows icon sizes with Inkscape and ImageMagick.
set -eu
cd "$(dirname "$0")"
mark=$(sed -n 's/^let markData = "\(.*\)"$/\1/p' ../Icon/icon.swift)
test -n "$mark"
inkscape --pipe --export-type=png --export-filename=- <<SVG | convert png:- -define icon:auto-resize=256,128,64,48,32,24,16 Search.ico
<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024">
<rect x="24" y="24" width="976" height="976" rx="218" fill="white" stroke="#dedede" stroke-width="8"/>
<path fill-rule="evenodd" transform="translate(144 345) scale(1.21)" fill="#171717" d="$mark"/>
</svg>
SVG
