#!/bin/bash
# film.sh <shot> [...]: plays and records shots/<shot>.txt in the running test copy (Play Mode on). film.sh all: every shot.
S=${PACHARI_WORK:-$HOME/pachari_work}; T=$S/r5/trailer; N=${COPY:-4}; G="$(cygpath -w $S/w$N/PachariGame)"
[ "$1" = all ] && set -- $(cd $T/shots; ls *.txt | sed 's/\.txt//')
for s in "$@"; do grep -qx "#stage" $T/shots/$s.txt && cat $T/stage.txt $T/shots/$s.txt > $S/cmd$N/shot.txt || cp $T/shots/$s.txt $S/cmd$N/shot.txt; f=$S/cmd$N/film_$$.cs; echo "Film.Out = @\"$(cygpath -m $T)\"; return await Film.Run(@\"$(cygpath -m $S/cmd$N/shot.txt)\");" > $f; echo "== $s"; unity command --project-path "$G" script eval --file "$(cygpath -w $f)" --timeout 1500 2>&1 | grep -v claude-code-hint; rm -f $f; done
