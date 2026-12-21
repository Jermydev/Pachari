#!/bin/bash
# store.sh <folder> : takes the nine store pictures again and puts them into that folder
cd "$(dirname "$0")"; O=${1:-../../w4/docs/steam_store/screenshots}; mkdir -p $O; [ "$2" = copy ] || bash film.sh p_1 p_2 p_3 p_4 p_5 | grep -E "picture|NOT|ERR"
i=1; for p in d_raid2:duskwyrm_raid c_1:camp p_mage4:starfall_tyrant p_fishing:fishing p_town:town p_smith:smithing d_party:party_roles p_bank:bank p_back:welcome_back; do cp pics/${p%%:*}.png $O/0${i}_${p##*:}.png; i=$((i+1)); done; ls -la $O
