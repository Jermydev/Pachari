"""Lantern Road: Pachari's original two-minute exploration loop in D minor.

Run with Python, NumPy and an FFmpeg build with libvorbis on PATH:
    python build_lantern_road.py
"""
import argparse
from pathlib import Path
import subprocess

import numpy as np


RATE = 44100
BEAT = 60 / 96
BARS = 48
TAU = 2 * np.pi
DEFAULT_OUTPUT = Path(__file__).resolve().parents[2] / "PachariGame/Assets/Pachari/Resources/Music/lantern_road.ogg"

# Bass and close upper voices. The open ninth in the tonic is the chime's signature.
CHORDS = {
    "Dm": (38, (53, 57, 62, 64)), "Bb": (34, (53, 57, 58, 62)),
    "F": (41, (53, 57, 60, 65)), "C": (36, (52, 55, 60, 62)),
    "Gm": (43, (53, 55, 58, 62)), "A": (33, (52, 57, 61, 64)),
}
ROAD = ("Dm", "Bb", "F", "C", "Gm", "Dm", "Bb", "A")
RIDGE = ("F", "C", "Dm", "Bb", "Gm", "Bb", "C", "A")
NIGHT = ("Gm", "Dm", "Bb", "F", "Gm", "Dm", "Bb", "A")
FORM = (ROAD, ROAD, RIDGE, NIGHT, RIDGE, ROAD)

# (entrance in beats, held beats, MIDI pitch); two distinct eight-bar melodies.
VERSE = (
    ((.5,.65,69),(1.5,.35,72),(2,1.35,74)),
    ((.25,.5,72),(1,.9,69),(2.5,1.1,65)),
    ((0,1.4,67),(1.75,.45,69),(2.5,.9,72)),
    ((0,2.2,67),),
    ((.5,.45,67),(1,.65,70),(2,1.4,74)),
    ((0,.8,72),(1,.4,69),(1.75,1.4,65)),
    ((0,1.3,65),(2,.75,62)),
    ((0,.9,64),(2,.45,61),(2.75,.7,64)),
)
CHORUS = (
    ((0,1.5,72),(1.75,.6,76),(2.75,.9,77)),
    ((.25,.7,76),(1.25,1.7,72)),
    ((0,.7,69),(1,.4,72),(1.75,1.55,74)),
    ((0,2.3,70),),
    ((.25,.65,70),(1.25,.6,74),(2.25,1.15,77)),
    ((0,1.3,77),(2,.7,74)),
    ((.25,1,72),(1.75,1.4,67)),
    ((0,1,69),(1.5,.45,67),(2.5,1,64)),
)


def synthesize():
    count = round(BARS * 4 * BEAT * RATE)
    mix = np.zeros((count, 2), np.float32)
    rng = np.random.default_rng(177)

    def place(start, sound, gain, pan):
        """Circular mix: final note releases and echo tails carry through beat one."""
        i = round(start * RATE) % count
        stereo = sound[:, None] * (gain * np.array([np.cos(pan*np.pi/2), np.sin(pan*np.pi/2)]))
        first = min(len(sound), count-i)
        mix[i:i+first] += stereo[:first]
        if first < len(sound):
            mix[:len(sound)-first] += stereo[first:]

    def tone(beat, midi, beats, voice, gain, pan=.5):
        hold = beats * BEAT
        attack, release = {"bell": (.005,.32), "reed": (.035,.18), "pad": (.28,.55),
                           "bass": (.012,.10), "pluck": (.009,.18)}[voice]
        t = np.arange(round((hold+release)*RATE)) / RATE
        freq = 440 * 2**((midi-69)/12)
        phase = TAU*freq*t
        env = np.minimum(1,t/attack) * np.square(np.clip(1-(t-hold)/release,0,1))
        if voice == "bell":
            wave = np.sin(phase + 1.65*np.exp(-9*t)*np.sin(2.01*phase)) * np.exp(-2.9*t)
        elif voice == "pluck":
            wave = (np.sin(phase)+.42*np.sin(2*phase)+.19*np.sin(3*phase)*np.exp(-5*t)) * np.exp(-3.7*t)
        elif voice == "bass":
            wave = (np.sin(phase)+.24*np.sin(2*phase)+.12*np.sin(3*phase)) * (.6+.4*np.exp(-5*t))
        elif voice == "pad":
            wave = .43*np.sin(phase*.9985)+.42*np.sin(phase*1.0016)+.15*np.sin(2*phase)
        else:
            # A mellow band-limited pulse, with vibrato entering after the attack.
            p = phase+.12*np.sin(TAU*4.6*t)*np.minimum(1,t/.4)
            wave = (np.sin(p)+.24*np.sin(3*p)+.12*np.sin(5*p)+.05*np.sin(7*p))*(.72+.28*np.exp(-4*t))
        signal = wave*env
        place(beat*BEAT,signal,gain,pan)
        if voice in ("bell","reed","pluck"):
            place((beat+.75)*BEAT,signal,.19*gain,1-pan)
            place((beat+1.5)*BEAT,signal,.07*gain,pan)

    def drum(beat, kind, gain, pan):
        t = np.arange(round(.30*RATE))/RATE
        noise = rng.normal(0,1,len(t))
        if kind == "kick":
            wave=np.sin(TAU*(50*t+2.2*(1-np.exp(-32*t))))*np.exp(-16*t)
        elif kind == "rim":
            wave=(.62*np.sin(TAU*280*t)+.24*np.sin(TAU*470*t)+.22*noise)*np.exp(-39*t)
        else:
            wave=(noise-np.roll(noise,1))*.28*np.exp(-64*t)
        place(beat*BEAT,wave*np.minimum(t/.002,1)*np.minimum((.3-t)/.02,1),gain,pan)

    for section, chords in enumerate(FORM):
        for bar,name in enumerate(chords):
            start=(8*section+bar)*4
            root, voices=CHORDS[name]
            for j,n in enumerate(voices):
                tone(start+.025*j,n,3.85,"pad",.046,(.15,.72,.34,.84)[j])
            tone(start,root,2.15,"bass",.23)
            tone(start+2.5,root+(7 if bar%2==0 else 12),.85,"bass",.13)
            # A three-note ostinato leaves space for pickup and gathering sounds.
            for j,k in enumerate((0,2,1,3)):
                tone(start+(.25,1,2.25,3.5)[j],voices[k]+12,.52,"pluck",
                     (.092,.065,.077,.052)[j],.35 if j%2 else .65)
            line=(CHORUS if section in (2,4) else VERSE)[bar]
            for onset,duration,note in line:
                if section==3 and onset>=1.5:
                    continue
                voice="bell" if section in (0,3) else "reed"
                tone(start+onset,note-12 if section==3 else note,duration,voice,.15 if voice=="reed" else .13,.47)
            if section in (2,4,5) and bar%2==1:
                tone(start+3.25,voices[2]+12,.48,"bell",.08,.78)
            if section != 3:
                drum(start,"kick",.18,.5)
                if section in (1,2,4,5):
                    drum(start+2.5,"kick",.105,.5)
                    drum(start+1,"rim",.09,.54)
                    drum(start+3,"rim",.12,.56)
                for off in (.5,1.5,2.5,3.5):
                    drum(start+off,"hat",.042,.65)

    # Short stereo room, wrapped at the loop boundary like the instrument echoes.
    dry=mix.copy()
    for delay,gain in ((.043,.09),(.083,.06),(.137,.04)):
        mix += np.roll(dry[:,::-1], round(delay*RATE),axis=0)*gain
    mix=np.tanh(1.22*mix)
    mix *= .59 / np.abs(mix).max()  # sit a little below the title theme
    return np.rint(mix*32767).astype("<i2")


if __name__ == "__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--ffmpeg",default="ffmpeg")
    parser.add_argument("--output",type=Path,default=DEFAULT_OUTPUT)
    args=parser.parse_args()
    subprocess.run([args.ffmpeg,"-hide_banner","-loglevel","error","-y","-f","s16le",
                    "-ar",str(RATE),"-ac","2","-i","pipe:0","-c:a","libvorbis","-q:a","5",
                    "-metadata","title=Lantern Road",str(args.output)],input=synthesize().tobytes(),check=True)
