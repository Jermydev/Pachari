#!/bin/bash
# sheet.sh <out.png> <cols> <width> <pictures...>
o=$1; c=$2; w=$3; shift 3; n=$#; r=$(( (n+c-1)/c )); i=(); f=""; k=0; for p in "$@"; do i+=(-i "$p"); f="$f[$k:v]scale=$w:-1,format=rgb24[a$k];"; k=$((k+1)); done
l=""; for j in $(seq 0 $((n-1))); do l="$l[a$j]"; done
ffmpeg -v error -y "${i[@]}" -filter_complex "$f$l concat=n=$n:v=1,tile=${c}x$r" -frames:v 1 "$o"
