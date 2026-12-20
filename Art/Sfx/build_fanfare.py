"""
The fanfare of reaching level 99 (Resources/Moments/level99.ogg): a quick "oh my god" moment, not a piece of music.
About two seconds: a snap of the drum, three trumpet notes straight up, and the whole band on the top one.
Played on the instruments of the songs (Art/Music/build_songs.py) with the bright trumpet of build_sounds.py.

Needs numpy and ffmpeg (with libvorbis) on the path. Blender's own Python will do:
    python build_fanfare.py [--out folder]
"""
import os
import sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_sounds as small                                    # noqa: E402

songs, trumpet = small.songs, small.trumpet
SR, secs, band, shape = songs.SR, songs.secs, songs.band, songs.shape


def swell(seconds, low=2500, high=11000):
    """A cymbal played from soft to loud: the breath before the hit."""
    t = secs(seconds)
    y = band(songs.rng.normal(size=len(t)), low, high) * (t / seconds) ** 2.6
    return y / np.abs(y).max() * shape(len(t), 0.01, 0.03)


def roll(s, name, start, end, per_beat, g0, g1, pan=0.0, wet=0.35):
    n = int(round((end - start) * per_beat))
    for k in range(n):
        u = k / max(1, n - 1)
        s.add(songs.hit(name), start + k / per_beat, g0 + (g1 - g0) * u ** 1.5, pan, wet)


def chord(s, name, beat, length, strings=0.07, low=0.2, choir=0.0):
    c = songs.chords(name)[0]
    root = c[0] if c[0] >= 36 else c[0] + 12
    s.add(songs.ensemble(root, length * s.spb, 700, 0.04, 0.4), beat, low, 0, 0.3)
    for p in songs.spread(c, 55, 4): s.add(songs.ensemble(p, length * s.spb, 3200, 0.04, 0.4), beat, strings, 0.1, 0.5)
    if choir:
        for p in songs.spread(c, 60, 3): s.add(songs.choir(p, length * s.spb), beat, choir, 0, 0.6)


def big(s, name, beat, length, top_notes, hit=0.4, crash=0.14, choir=0.1):
    """The whole band on one chord: trumpets on top, strings, choir, drum and cymbal."""
    chord(s, name, beat, length, 0.08, 0.24, choir)
    for m, g, pan in zip(top_notes, (0.24, 0.16, 0.15), (0.12, -0.25, 0.3)): s.add(trumpet(m, length * s.spb), beat, g, pan, 0.5)
    s.add(songs.brass(top_notes[0] - 12, length * s.spb), beat, 0.13, -0.1, 0.5)
    s.add(songs.hit("taiko"), beat, hit, 0, 0.4)
    if crash:
        cymbal = songs.hit("crash")[:int(1.6 * SR)]
        s.add(cymbal * np.exp(-secs(1.6)[:len(cymbal)] * 1.5), beat, crash, 0, 0.5)


def level99(path):
    songs.rng = np.random.default_rng(981)
    songs._plucks.clear(); songs._drums.clear()
    s = songs.Song(152, 7, room=1.5)
    roll(s, "snare", 0, 1, 12, 0.03, 0.13, 0.2); roll(s, "taiko2", 0.5, 1, 8, 0.08, 0.2)
    s.add(swell(1 * s.spb), 0, 0.09, 0, 0.5)
    for k, (m, u) in enumerate(((72, 67), (76, 72), (79, 76))):                  # C, E, G and the voice under them
        s.add(trumpet(m, 0.24 * s.spb), 1 + k * 0.25, 0.2, 0.12, 0.45)
        s.add(trumpet(u, 0.24 * s.spb), 1 + k * 0.25, 0.13, -0.25, 0.45)
    s.add(songs.hit("taiko"), 1, 0.26, 0, 0.4)
    for k, p in enumerate((60, 64, 67, 72, 76, 79, 84, 88)): s.add(songs.harp(p, 1.0), 1.2 + k * 0.05, 0.13, -0.5 + k / 7, 0.5)
    big(s, "C", 1.75, 2.6, (84, 79, 76))
    for k, p in enumerate((84, 88, 91, 96)): s.add(songs.chime(p, 1), 2.0 + k * 0.4, 0.06, 0.45 if k % 2 else -0.45, 0.7)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    s.finish(path, -14)


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv else os.path.join(small.RESOURCES, "Moments")
    level99(os.path.join(out, "level99.ogg"))
