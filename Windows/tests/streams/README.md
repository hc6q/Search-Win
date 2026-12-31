Silent synthetic fixture generated with FFmpeg. Run in this directory to regenerate.

```sh
ffmpeg -f lavfi -i testsrc2=size=160x90:rate=12 -t 6 -an -c:v libx264 -crf 32 -g 24 -f dash -hls_playlist 1 -seg_duration 2 sample37.mpd
sed -i '/PROGRAM-DATE-TIME/d' media_0.m3u8
```

The lab downloads hls.js and dash.js for this isolated test only. The browser package includes neither the fixture nor the players.
