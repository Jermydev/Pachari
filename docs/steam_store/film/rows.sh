#!/bin/bash
# rows.sh <out.png> <look pictures...>: one under the other
o=$1; shift; i=(); for p in "$@"; do i+=(-i "$p"); done; ffmpeg -v error -y "${i[@]}" -filter_complex "vstack=inputs=$#" -frames:v 1 "$o"
