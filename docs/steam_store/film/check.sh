#!/bin/bash
# check.sh <video> : a frame every half second, 42 on a sheet -> pics/check_1.png ...
cd "$(dirname "$0")"; rm -f pics/check_*.png
ffmpeg -v error -y -i "$1" -vf "fps=2:round=down,scale=320:-1,tile=6x7:padding=3" pics/check_%d.png; ls pics/check_*
