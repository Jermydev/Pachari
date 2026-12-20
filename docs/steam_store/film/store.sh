#!/bin/bash
# store.sh <folder> : takes the nine store pictures again and puts them into that folder
cd "$(dirname "$0")"; O=${1:-../../w4/docs/steam_store/screenshots}; mkdir -p $O; [ "$2" = copy ] || bash film.sh p_1 p_2 p_3 p_4 | grep -E "picture|NOT|ERR"
i=1; for p in raid2:nightmaw_raid camp:camp mage6:starfall_tyrant fishing:fishing town:town smith:smithing gear:gear_bonuses bank:bank back:welcome_back; do cp pics/p_${p%%:*}.png $O/0${i}_${p##*:}.png; i=$((i+1)); done; ls -la $O
