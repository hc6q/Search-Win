Silent synthetic fixture generated with FFmpeg. Run in this directory to regenerate.

```sh
ffmpeg -f lavfi -i testsrc2=size=160x90:rate=12 -t 6 -an -c:v libx264 -crf 32 -g 24 -f dash -hls_playlist 1 -seg_duration 2 sample37.mpd
sed -i '/PROGRAM-DATE-TIME/d' media_0.m3u8
```

The lab downloads hls.js and dash.js for this isolated test only. The browser package includes neither the fixture nor the players.

To test automatic Picture in Picture locally, install Python Playwright and
Chromium with H.264 playback. Use the lab's hls.js 1.5.18 and dash.js 4.7.4
builds (`hls.min.js` and `dash.all.min.js`) in a temporary directory. Run
`python Windows/tests/stream_pip.py /path/to/players` from the repository root.
The test serves the local segments through Playwright, scrolls the playing
video out of view and back, and verifies playback continues after PiP closes.
