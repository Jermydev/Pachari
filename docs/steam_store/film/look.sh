#!/bin/bash
# look.sh <clip> [per second] [cols] [width]: a sheet of pictures out of a clip, to check it with your own eyes -> pics/look_<clip>.png
T=${PACHARI_WORK:-$HOME/pachari_work}/r5/trailer; f=${2:-2}; c=${3:-6}; w=${4:-320}; p=$T/clips/$1.mp4; [ -f $p ] || p=$T/$1.mp4; n=$(ffprobe -v error -show_entries format=duration -of csv=p=0 $p | awk "{printf \"%d\", (\$1*$f+$c-0.5)/$c}"); [ $n -lt 1 ] && n=1
ffmpeg -v error -y -i $p -vf "fps=$f,scale=$w:-1,tile=${c}x$n" -frames:v 1 $T/pics/look_$(basename $1).png
