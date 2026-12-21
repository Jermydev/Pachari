#!/bin/bash
# cut.sh <plan>  : cuts a trailer from clips/ after cut/<plan>.txt  ->  pachari_trailer_<plan>.mp4
# cut.sh <plan> sound : only the sound, in seconds instead of minutes, for measuring -> cut/work_<plan>/mix.wav (all of it),
#                       own.wav (the clips' own sound alone), raw.wav (all of it before the limiter) and shots.txt (clip, start, length, gain, from)
# cut.sh starts <clip>... : the seconds at which the sounds of a clip start (the last number is the end of the clip), for second@beat
# The plan is counted in beats, so the same plan works with another song (beat=, music=, from=).
#   set beat 0.428571       length of one beat in seconds
#   shot clip from beats [gamma] [gain]   a piece of clips/<clip>.mp4 from that second on; gain is for its own sound (1 = as recorded)
#        from can also be  second@beat   that second of the clip falls on that beat of the shot (beat 1 is the cut), to put a sound on the beat
#                          win-beats     so many beats before the last big change of the picture, such as a won fight
#   black beats             nothing to see or hear
#   in / out seconds        fade the last shot in from black / out to black
#   word|top offset beats text  words below | above; offset in beats from the start of the last shot
#   small offset beats text the small line under the logo
#   hit offset volume       a deep hit, offset in beats from the start of the last shot
#   music song from volume / musicend fade       starts / ends at this place of the plan
#   tail song from volume seconds                the song once more, under the last shot
#   set own 1               also play the clips' own sound (axe, pickaxe, anvil, hits); set own 0 leaves only the music and the deep hits
set -e
cd "$(dirname "$0")"
if [ "$1" = starts ]; then shift; for k in "$@"; do echo "$k: $(ffmpeg -hide_banner -i clips/$k.wav -af silencedetect=noise=-32dB:d=0.15 -f null - 2>&1 | grep -o 'silence_end: [0-9.]*' | cut -d' ' -f2 | tr '\n' ' ')"; done; exit 0; fi
P=$1; O=$2; R=${PACHARI:-../../w4/PachariGame/Assets/Pachari}; W=cut/work_$P; mkdir -p $W; : > $W/shots.txt
F=$R/UI/Fonts/Merriweather-Bold.ttf; cp "$F" cut/font.ttf
c(){ awk "BEGIN{printf \"%.5f\", $*}"; }
# the deep hit: the first beat of our title song and a boss sound, an octave down, with a few echoes (no noise in it)
if [ ! -f cut/hit.wav ]; then
 ffmpeg -v error -y -ss 3.425 -t 0.5 -i $R/Resources/Music/title_theme.ogg -i $R/Resources/Sfx/cue_bossmove_1.ogg -i $R/Resources/Sfx/cue_fall_1.ogg -filter_complex "
 [0]aresample=48000,asetrate=24000,aresample=48000,lowpass=260,afade=t=out:st=0.35:d=0.65,volume=1.5,apad=whole_dur=4.5,aformat=channel_layouts=mono[a];
 [1]aresample=48000,asetrate=21600,aresample=48000,lowpass=1400,volume=0.8,apad=whole_dur=4.5,aformat=channel_layouts=mono[b];
 [2]aresample=48000,asetrate=24000,aresample=48000,lowpass=900,volume=0.9,apad=whole_dur=4.5,aformat=channel_layouts=mono[d];
 [a][b][d]amix=3:normalize=0,aecho=0.9:0.8:83|167|291|463|710:0.42|0.33|0.25|0.18|0.12,alimiter=limit=0.95:level=0,afade=t=out:st=3.2:d=1.3,aformat=channel_layouts=stereo" -t 4.5 cut/hit.wav
fi
now=0; st=0; n=0; beat=0.428571; own=0; in=(); vg=""; vl=""; ag=""; al=""; words=""; k=0; hits=(); M=""; feet=()
while IFS= read -r line; do set -- $line; [ -z "$1" ] && continue; case $1 in
 \#*) ;;
 set) [ $2 = own ] && own=$3 || beat=$3;;
 shot|black)
  [ $1 = shot ] && L=$4 || L=$2
  st=$now; now=$(c "$now+$L*$beat"); fr=$(awk "BEGIN{printf \"%d\", int($now*60+.5)-int($st*60+.5)}"); d=$(c "$fr/60")
  if [ $1 = shot ]; then case $3 in win-*) # so many beats before the last big change of the picture, such as a won fight
    q=$(ffmpeg -hide_banner -i clips/$2.mp4 -vf "select='gt(scene,0.2)',showinfo" -f null - 2>&1 | grep -o "pts_time:[0-9.]*" | tail -1 | cut -d: -f2); w=$(c "$q-${3#win-}*$beat"); echo "  $2 changes at $q";; *@*) w=$(c "${3%@*}-(${3#*@}-1)*$beat");; *) w=$3;; esac; set -- $1 $2 $w "${@:4}"; in+=(-ss $3 -t $(c "$d+0.1") -i clips/$2.mp4 -ss $3 -t $(c "$d+0.1") -i clips/$2.wav); i=$((n*2)); g=${5:-1}; v=$(c "${6:-1}*$own"); echo "$2 $st $d $v $3" >> $W/shots.txt
   vf="[$i:v]fps=60,trim=end_frame=$fr,setpts=PTS-STARTPTS,format=yuv444p,eq=gamma=$g:saturation=0.96,vignette=angle=0.62"
   af="[$((i+1)):a]aresample=48000,aformat=channel_layouts=stereo,atrim=0:$d,apad=whole_dur=$d,volume=$v,afade=t=in:d=0.03,afade=t=out:st=$(c "$d-0.06"):d=0.06"
  else in+=(-f lavfi -t $d -i "color=black:s=1920x1080:r=60" -f lavfi -t $d -i "anullsrc=r=48000:cl=stereo"); i=$((n*2))
   vf="[$i:v]trim=end_frame=$fr,format=yuv444p"; af="[$((i+1)):a]atrim=0:$d"; fi
  V[$n]="$vf"; A[$n]="$af"; n=$((n+1));;
 in) V[$((n-1))]+=",fade=t=in:st=0:d=$2"; A[$((n-1))]+=",afade=t=in:d=$2";;
 out) V[$((n-1))]+=",fade=t=out:st=$(c "$d-$2"):d=$2"; A[$((n-1))]+=",afade=t=out:st=$(c "$d-$2"):d=$2";;
 word|small|top) kind=$1; a=$(c "$st+$2*$beat"); b=$(c "$a+$3*$beat"); shift 3; echo -n "$*" > $W/w$k.txt
  fade="if(lt(t,$a+0.25),(t-$a)/0.25,if(gt(t,$b-0.25),($b-t)/0.25,1))"
  case $kind in word) s=100; y=850;; top) s=100; y=110;; small) s=60; y=836;; esac
  words+=",drawtext=fontfile=cut/font.ttf:textfile=$W/w$k.txt:fontsize=$s:fontcolor=0xF0BE62:borderw=5:bordercolor=0x120603@0.85:shadowx=0:shadowy=5:shadowcolor=black@0.9:x=(w-text_w)/2:y=$y:enable='between(t,$a,$b)':alpha='$fade'"
  [ $kind = small ] || feet+=("$a $(c "$b-$a") $kind")
  k=$((k+1)); echo "  word at $a to $b: $*";;
 hit) hits+=("$(c "$st+$2*$beat") $3");;
 music) M="$2 $3 $4 $now";;
 musicend) Mend=$now; Mf=$2;;
 tail) T="$2 $3 $4 $st $5";;
esac; done < cut/$P.txt
i=0; while [ $i -lt $n ]; do vg+="${V[$i]},setsar=1[v$i];"; ag+="${A[$i]}[a$i];"; vl+="[v$i][a$i]"; al+="[a$i]"; i=$((i+1)); done
x=$((n*2)); g="$vg$ag${vl}concat=n=$n:v=1:a=1[v0x][gameraw];"
[ "$O" = sound ] && { g="$ag${al}concat=n=$n:v=0:a=1,asplit[gameraw][own];"; feet=(); }
# a dark foot under the words so they stay readable
ffmpeg -v error -y -f lavfi -i "color=black:s=1920x1080,format=rgba,geq=r=0:g=0:b=0:a='255*0.78*pow(clip((Y-620)/330,0,1),1.1)'" -frames:v 1 cut/foot.png
p=v0x; for h in "${feet[@]}"; do read a l kind <<< "$h"; in+=(-loop 1 -framerate 60 -t $l -i cut/foot.png); [ $kind = top ] && u=vflip, || u=
 g+="[$x:v]format=rgba,${u}fade=t=in:d=0.3:alpha=1,fade=t=out:st=$(c "$l-0.3"):d=0.3:alpha=1,setpts=PTS+$a/TB[f$x];[$p][f$x]overlay=eof_action=pass[p$x];"; p=p$x; x=$((x+1)); done
[ "$O" = sound ] || g+="[$p]null$words,format=yuv420p[vout];"
mix="[gameraw]"; m=1; L="alimiter=limit=0.84:level=0:attack=3:release=120[aout]"; [ "$O" = sound ] && L="asplit[pre][raw];[pre]$L"
read s f v a <<< "$M"; in+=(-ss $f -i $R/Resources/Music/$s.ogg); ml=$(c "$Mend-$a")
g+="[$x:a]aresample=48000,aformat=channel_layouts=stereo,atrim=0:$ml,volume=$v,afade=t=out:st=$(c "$ml-$Mf"):d=$Mf,adelay=$(c "$a*1000"):all=1[mu];"; mix+="[mu]"; m=$((m+1)); x=$((x+1))
if [ -n "$T" ]; then read s f v a l <<< "$T"; in+=(-ss $f -i $R/Resources/Music/$s.ogg); g+="[$x:a]aresample=48000,aformat=channel_layouts=stereo,atrim=0:$l,volume=$v,afade=t=in:d=0.6,afade=t=out:st=$(c "$l-1.6"):d=1.6,adelay=$(c "$a*1000"):all=1[ta];"; mix+="[ta]"; m=$((m+1)); x=$((x+1)); fi
for h in "${hits[@]}"; do read a v <<< "$h"; in+=(-i cut/hit.wav); g+="[$x:a]volume=$v,adelay=$(c "$a*1000"):all=1[h$x];"; mix+="[h$x]"; m=$((m+1)); x=$((x+1)); done
g+="${mix}amix=inputs=$m:normalize=0:duration=longest,atrim=0:$now,apad=whole_dur=$now,$L"
echo "$g" > $W/graph.txt
if [ "$O" = sound ]; then ffmpeg -v error -y "${in[@]}" -/filter_complex $W/graph.txt -map "[aout]" -t $now $W/mix.wav -map "[own]" -t $now $W/own.wav -map "[raw]" -t $now -c:a pcm_f32le $W/raw.wav
 ffmpeg -hide_banner -i $W/mix.wav -af ebur128=peak=true -f null - 2>&1 | grep -E "^ +(I|LRA|Peak):"; exit 0; fi
ffmpeg -v error -y "${in[@]}" -/filter_complex $W/graph.txt -map "[vout]" -map "[aout]" -t $now -r 60 -c:v libx264 -profile:v high -preset slow -b:v 20M -maxrate 26M -bufsize 40M -pix_fmt yuv420p -color_primaries bt709 -color_trc bt709 -colorspace bt709 -c:a aac -b:a 320k -ar 48000 -movflags +faststart pachari_trailer_$P.mp4
ffprobe -v error -show_entries format=duration,size,bit_rate:stream=codec_name,profile,width,height,r_frame_rate,nb_frames,sample_rate -of compact pachari_trailer_$P.mp4
ffmpeg -hide_banner -i pachari_trailer_$P.mp4 -af ebur128=peak=true -f null - 2>&1 | grep -E "^ +(I|LRA|Peak):"
