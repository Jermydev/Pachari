"""
The voices of the raid bosses Galeshriek (the storm bird of the sea cliffs) and Duskwyrm (a dragon made of night):
one sound each for arriving, for a special move that lands, and for falling. SoundEffects.PlayBoss plays them.

Made like the other small sounds (build_sounds.py): a sharp front, a body, a short tail, about as loud as the songs.
A cry is sung, not hissed: a throat of tones whose pitch moves, shaped by the resonances of a beak or a jaw (voice()).
There are two versions of each, a and b, with a few takes, and the game plays all of them by chance. Every fall ends
with the same small jingle.

Needs numpy and ffmpeg (with libvorbis) on the path. Blender's own Python will do:
    python build_boss_sounds.py [name ...] [--out folder]
Writes Resources/Sfx/cue_<boss>_<moment>_<version><take>.ogg.
"""
import os
import sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_sounds as small                                    # noqa: E402
from build_sounds import SR, TAU, band, bell, bits, crack, harp, hz, metal, mix, n_of, ring, rustle, songs, swish, t_of, thump, top  # noqa: E402

CRY_UNDER_JINGLE = 0.62 # how loud a last cry is heard, measured against the jingle that follows it
ROOM = 0.18


# --- what the beasts are made of ----------------------------------------------------------------
def curve(points, n, log=False):
    """A line through (part of the way, value) points, without corners you could hear."""
    at, v = zip(*points)
    y = np.interp(np.linspace(0, 1, n), at, np.log(v) if log else v)
    w = max(3, n // 40)
    y = np.convolve(np.pad(y, w, "edge"), np.hanning(w) / np.hanning(w).sum(), "same")[w:-w]
    return np.exp(y) if log else y


def wander(n, speed, r):
    """A slow random line around 0: no throat holds still."""
    k = max(4, int(n / SR * speed) + 2)
    return np.interp(np.linspace(0, k - 1, n), np.arange(k), r.normal(size=k))


def voice(seconds, pitch, throat, loud, r, tilt=0.7, growl=0.0, rasp=0.0, breath=0.0, shake=0.012):
    """
    A cry or a roar. pitch: its melody in Hz; throat: the resonances (points in Hz, width in Hz, strength); loud: its
    swell. growl: every second beat of the throat is weaker, which gives a big animal its depth. rasp: the voice
    flutters fast. breath: a little air, only while the throat is open.
    """
    n = n_of(seconds)
    t = t_of(seconds)
    f = curve(pitch, n, True) * (1 + shake * wander(n, 24, r))
    p = TAU * np.cumsum(f) / SR + r.uniform(0, 6)
    paths = [(curve(points, n, True), width, strength) for points, width, strength in throat]

    def open_at(freq):
        return 0.04 + sum(g / (1 + ((freq - c) / w) ** 2) for c, w, g in paths)
    y = np.zeros(n)
    for k in range(1, int(11000 / f.min()) + 1):
        fk = k * f
        y += np.sin(k * p + (k * k) % 7) * k ** -tilt * open_at(fk) * np.clip((11500 - fk) / 2500, 0, 1)
    if breath:
        air = sum(g * band(r.normal(size=n), max(80, c.mean() - w), c.mean() + w) for c, w, g in paths)
        y = top(y) + breath * top(air) * (0.5 + 0.5 * np.sin(p)) ** 2
    if growl: y = y * (1 - growl * (0.5 + 0.5 * np.sin(p / 2 + 0.6 * wander(n, 30, r))))
    if rasp: y = y * (1 - rasp * (0.5 + 0.5 * np.sin(TAU * np.cumsum(58 + 9 * wander(n, 12, r)) / SR)))
    return top(y * curve(loud, n) * np.clip(t / 0.006, 0, 1))


def screech(seconds, pitch, loud, r, rough=0.45, shift=1.0):
    """The storm bird. A bird has two throats: the second sings a little beside the first, and one an octave lower makes it huge."""
    beak = lambda s: [([(0, 1500 * s), (0.4, 2300 * s), (1, 1600 * s)], 500, 1.0), ([(0, 3400 * s), (1, 3000 * s)], 700, 0.55), ([(0, 5600 * s), (1, 5000 * s)], 900, 0.2)]
    pitch = [(a, f * shift) for a, f in pitch]
    side = [(a, f * 1.063) for a, f in pitch]
    deep = [(a, f * 0.5) for a, f in pitch]
    return top(voice(seconds, pitch, beak(1), loud, r, 0.8, rasp=rough) + 0.5 * voice(seconds, side, beak(1.05), loud, r, 0.8, rasp=rough * 0.6)
               + 0.7 * voice(seconds, deep, beak(0.6), loud, r, 0.6, growl=0.3, breath=0.12))


def roar(seconds, pitch, loud, r, jaw=((0, 0.7), (0.25, 1.25), (1, 0.65)), shift=1.0, growl=0.6, rasp=0.35):
    """The dragon: a deep throat that opens and closes, a deeper one under it, and one above that carries the melody of the call."""
    mouth = [([(a, 520 * j) for a, j in jaw], 170, 1.0), ([(a, 1150 * j) for a, j in jaw], 240, 0.8), ([(a, 2500 * (0.5 + 0.5 * j)) for a, j in jaw], 420, 0.55),
             ([(a, 3900 * (0.6 + 0.4 * j)) for a, j in jaw], 700, 0.4)]
    pitch = [(a, f * shift) for a, f in pitch]
    under = [(a, f * 0.62) for a, f in pitch]
    over = [(a, f * 2) for a, f in pitch]
    return top(voice(seconds, pitch, mouth, loud, r, 0.4, growl, rasp, 0.1) + 0.5 * voice(seconds, under, mouth, loud, r, 0.4, growl * 0.7, 0.0, 0.05)
               + 0.45 * voice(seconds, over, mouth, loud, r, 0.5, growl * 0.5, rasp))


def wing(r, f=75, low=260, high=1300, seconds=0.24):
    """One beat of a great wing: the air pushed away, and its weight."""
    return mix(seconds + 0.05, (0, swish(seconds, low, high, r, 0.8), 0.7), (0.05, thump(f, 0.7, 0.2), 1.0), (0.05, crack(0.03, 500, 4500, 130, r), 0.35))


def thunder(r, seconds=0.9):
    """The bolt tears the air in a few quick cracks, then it rolls away in single claps that get weaker, never a steady rumble."""
    parts = [(0, crack(0.05, 1200, 11000, 90, r), 1.0), (0.018, crack(0.04, 1800, 11000, 120, r), 0.7), (0.045, crack(0.06, 700, 8000, 70, r), 0.8),
             (0, thump(62, 1.8, 0.5), 1.0), (0, crack(0.18, 150, 1800, 22, r), 0.8)]
    at, g = 0.2, 0.55
    while at < seconds - 0.15:
        parts += [(at, crack(0.16, 90, 900, 26, r, 0.012), g), (at, thump(r.uniform(48, 66), 0.6, 0.18), g * 0.8)]
        at, g = at + r.uniform(0.1, 0.19), g * 0.68
    return top(mix(seconds, *parts))


def scales(r, seconds, count, low=1900, high=4200, up=True):
    """Hard scales sliding over each other: a run of small plates, each one ringing for a moment."""
    parts = []
    for i in range(count):
        u = i / max(1, count - 1)
        f = low * (high / low) ** (u if up else 1 - u) * r.uniform(0.9, 1.1)
        parts.append((u * (seconds - 0.12), mix(0.12, (0, crack(0.008, 2500, 11000, 420, r), 0.6), (0, ring([f, f * 1.47, f * 2.09], 0.11, 34, r), 0.7)), r.uniform(0.6, 1)))
    return top(mix(seconds, *parts))


def body(r, f=58):
    """Something huge meets the ground."""
    return mix(0.7, (0, thump(f, 1.5, 0.6), 1.0), (0, thump(f * 2.1, 1.0, 0.25), 0.7), (0, crack(0.1, 250, 4500, 42, r), 0.8), (0, crack(0.02, 2000, 10000, 200, r), 0.5))


def star(r, m, seconds):
    """A small bell that is let go before it is cut."""
    return fade(bell(r, m, seconds), seconds * 0.4)


def fade(x, start):
    """Everything after start sinks to nothing: an ending, not a cut."""
    a = n_of(start)
    x = x.copy()
    x[a:] *= np.cos(np.linspace(0, np.pi / 2, len(x) - a)) ** 1.5
    return x


def heard(x):
    """The loudest 100 ms of what the ear takes in: the deepest rumble counts little."""
    w = n_of(0.1)
    return np.sqrt(np.convolve(band(x, 250, 8000) ** 2, np.ones(w) / w, "valid").max())


def jingle():
    """The boss is beaten: three calm notes on the harp and a bell on the last, in the same room. The very same every time."""
    r = np.random.default_rng(6)
    notes = mix(1.02, *[(i * 0.12, harp(r, m, 0.6), 0.75) for i, m in enumerate((69, 74, 78))], (0.24, star(r, 90, 0.64), 0.4))
    return small.room(fade(notes, 0.4), r, ROOM)


def beaten(r, cry, lands, *parts):
    """A fall: the last cry, whatever happens around it, and the jingle once the body lies there, always as much louder than the cry."""
    at, end = lands + 0.32, jingle()
    beast = small.room(mix(at + 0.3, (0, cry, 1.0), *parts), r, ROOM)
    beast *= CRY_UNDER_JINGLE * heard(end) / heard(beast[:n_of(lands)])
    return mix(at + 1.1, (0, beast, 1.0), (at, end, 1.0))


def drift(k): return (1.0, 1.04, 0.965)[k % 3]     # each take a little higher or lower


# --- Galeshriek ---------------------------------------------------------------------------------
def gale_arrive_a(r, k):
    """One long scream over the cliffs, two beats of the wings under it, and thunder far behind."""
    cry = screech(1.05, [(0, 760), (0.12, 1500), (0.4, 1380), (1, 720)], [(0, 0.9), (0.12, 1), (0.55, 0.85), (1, 0)], r, shift=drift(k))
    return mix(1.85, (0, cry, 1.0), (0, crack(0.02, 2000, 10000, 200, r), 0.5), (0.3, wing(r), 0.6), (0.72, wing(r, 68), 0.65), (0.98, thunder(r, 0.8), 0.7))


def gale_arrive_b(r, k):
    """Lightning first; out of it the bird calls twice, short and then long and higher."""
    s = drift(k)
    first = screech(0.24, [(0, 900), (0.4, 1300), (1, 950)], [(0, 1), (0.6, 0.9), (1, 0)], r, shift=s)
    second = screech(0.85, [(0, 1000), (0.18, 1750), (0.45, 1600), (1, 820)], [(0, 0.8), (0.2, 1), (0.6, 0.8), (1, 0)], r, 0.55, s)
    return mix(1.8, (0, thunder(r, 0.7), 0.8), (0.2, first, 0.75), (0.52, second, 1.0), (0.6, wing(r), 0.45), (1.0, wing(r, 66), 0.45))


def gale_move_a(r, k):
    """The dive: a falling cry, very quick, and the bolt strikes where it lands."""
    cry = screech(0.36, [(0, 1900), (0.3, 1700), (1, 620)], [(0, 1), (0.8, 0.9), (1, 0)], r, 0.35, drift(k))
    return mix(1.2, (0, cry, 0.9), (0, crack(0.012, 2500, 11000, 300, r), 0.5), (0.05, swish(0.25, 3200, 700, r, 1.2), 0.3), (0.29, thunder(r, 0.85), 1.0))


def gale_move_b(r, k):
    """The thunder cry: the bolt and the scream at the same moment, and feathers whirling after it."""
    cry = screech(0.7, [(0, 1250), (0.15, 1650), (0.5, 1450), (1, 900)], [(0, 1), (0.5, 0.8), (1, 0)], r, 0.6, drift(k))
    return mix(1.15, (0, thunder(r, 0.9), 1.0), (0.05, cry, 0.8), *[(0.42 + i * 0.13, rustle(0.13, 1800, 8000, r, 9), 0.3 - i * 0.05) for i in range(4)])


def gale_fall_a(r, k):
    """The last cry slides down and breaks, the wings beat once more, and it hits the rocks."""
    cry = screech(0.9, [(0, 1500), (0.2, 1350), (0.45, 900), (0.5, 1050), (1, 380)], [(0, 1), (0.45, 0.8), (0.5, 0.35), (0.6, 0.65), (1, 0)], r, 0.65, drift(k))
    return beaten(r, cry, 0.88, (0, crack(0.02, 2000, 10000, 200, r), 0.5), (0.4, wing(r, 80), 0.45), (0.88, body(r, 60), 0.72), (0.92, rustle(0.3, 1500, 7000, r, 12), 0.2),
                  *bits(r, 3, 1.02, (0.05, 0.09), 700, 5000, (0.12, 0.25)))


def gale_fall_b(r, k):
    """The cry falls away and it hits the sea."""
    cry = screech(0.7, [(0, 1450), (0.25, 1200), (1, 400)], [(0, 1), (0.5, 0.7), (1, 0)], r, 0.5, drift(k))
    t = t_of(0.45)
    splash = top(band(r.normal(size=len(t)), 600, 8000) * np.clip(t / 0.01, 0, 1) * np.exp(-t * 11))
    return beaten(r, cry, 0.68, (0, crack(0.02, 2000, 10000, 200, r), 0.5), (0.68, body(r, 64), 0.9), (0.7, splash, 0.55))


# --- Duskwyrm -----------------------------------------------------------------------------------
def dusk_arrive_a(r, k):
    """The scales stir, the jaw opens, and one great roar rolls out over a deep bell."""
    call = roar(1.35, [(0, 105), (0.18, 165), (0.5, 140), (1, 78)], [(0, 0.6), (0.12, 1), (0.6, 0.85), (1, 0)], r, shift=drift(k))
    low = hz(38)
    return mix(1.88, (0, scales(r, 0.32, 9), 0.6), (0.24, call, 1.0), (0.24, crack(0.04, 1200, 9000, 110, r), 0.6), (0.24, thump(52, 1.4, 0.6), 0.8),
               (0.24, ring([low, low * 2.0, low * 2.76, low * 5.4], 1.4, 2.4, r), 0.3))


def dusk_arrive_b(r, k):
    """Two beats of the wings coming closer, then a roar that climbs instead of falling."""
    call = roar(1.15, [(0, 88), (0.35, 130), (0.6, 205), (1, 120)], [(0, 0.8), (0.5, 1), (0.75, 0.9), (1, 0)], r, ((0, 0.6), (0.55, 1.4), (1, 0.8)), drift(k), 0.5, 0.45)
    return mix(1.85, (0, wing(r, 66, 200, 1000), 0.8), (0, crack(0.02, 2000, 10000, 200, r), 0.6), (0.33, wing(r, 60, 200, 1200), 1.0), (0.62, call, 1.0), (0.62, crack(0.03, 1200, 9000, 130, r), 0.5), (1.1, scales(r, 0.4, 9), 0.25))


def dusk_move_a(r, k):
    """A snarl, and three claws of night drawn through steel."""
    snarl = roar(0.62, [(0, 150), (0.25, 215), (1, 110)], [(0, 1), (0.5, 0.8), (1, 0)], r, ((0, 0.9), (0.2, 1.4), (1, 0.7)), drift(k), 0.5, 0.5)
    f = 1350 * drift(k)
    claws = [(0.16 + i * 0.12, mix(0.45, (0, swish(0.09, 900, 4200, r, 1.2), 0.4), (0.05, metal(r, f * (1, 0.89, 0.75)[i], 0.4, 12), 1.0)), (0.55, 0.6, 0.75)[i]) for i in range(3)]
    return mix(1.1, (0, snarl, 1.0), (0, crack(0.03, 1500, 10000, 150, r), 0.7), (0, thump(75, 1.4, 0.3), 0.8), *claws, (0.45, thump(58, 1.4, 0.4), 0.8))


def dusk_move_b(r, k):
    """The breath of dusk: the roar bursts out and sinks, a low choir under it, and small cold stars falling after."""
    burst = roar(0.8, [(0, 190), (0.15, 175), (1, 82)], [(0, 1), (0.4, 0.85), (1, 0)], r, ((0, 1.35), (0.3, 1.1), (1, 0.6)), drift(k), 0.55, 0.3)
    base = 50 + (0, 1, -1)[k % 3]
    dark = sum(small.play(songs.choir, r, m, 0.5) for m in (base, base + 3, base + 6))
    return mix(1.25, (0, burst, 1.0), (0, crack(0.05, 900, 9000, 90, r), 0.8), (0, thump(50, 1.8, 0.5), 1.0), (0.05, top(dark), 0.24),
               *[(0.4 + i * 0.09, star(r, base + m, 0.45), 0.28) for i, m in enumerate((42, 39, 36, 30))])


def dusk_fall_a(r, k):
    """The roar loses its strength step by step, the great body goes down, and a few scales run off it."""
    last = roar(0.95, [(0, 170), (0.2, 150), (0.55, 105), (1, 48)], [(0, 1), (0.4, 0.85), (0.47, 0.4), (0.55, 0.75), (0.75, 0.3), (0.82, 0.4), (1, 0)], r, ((0, 1.25), (0.5, 0.9), (1, 0.5)), drift(k), 0.7, 0.4)
    return beaten(r, last, 0.9, (0, crack(0.03, 1500, 10000, 150, r), 0.6), (0, thump(70, 1.2, 0.25), 0.5), (0.9, body(r, 50), 0.68), (0.96, scales(r, 0.32, 7, up=False), 0.35))


def dusk_fall_b(r, k):
    """Its breath runs out while it goes down."""
    last = roar(0.85, [(0, 160), (0.3, 125), (1, 50)], [(0, 1), (0.4, 0.75), (1, 0)], r, ((0, 1.2), (1, 0.5)), drift(k), 0.65, 0.3)
    return beaten(r, last, 0.66, (0, crack(0.03, 1500, 10000, 150, r), 0.6), (0.66, body(r, 52), 0.68))


# name: version a, version b, takes of each, loudest 100 ms in dB, room (a fall brings its own)
SOUNDS = {
    "cue_galeshriek_arrive": (gale_arrive_a, gale_arrive_b, 2, -12.5, 0.18), "cue_galeshriek_move": (gale_move_a, gale_move_b, 3, -12.5, 0.14),
    "cue_galeshriek_fall": (gale_fall_a, gale_fall_b, 2, -12.5, 0.0),
    "cue_duskwyrm_arrive": (dusk_arrive_a, dusk_arrive_b, 2, -12.5, 0.18), "cue_duskwyrm_move": (dusk_move_a, dusk_move_b, 3, -12.5, 0.14),
    "cue_duskwyrm_fall": (dusk_fall_a, dusk_fall_b, 2, -12.5, 0.0),
}


def render(name, version, take):
    a, b, takes, db, wet = SOUNDS[name]
    small.LONGEST = 2.4 if name.endswith("_fall") else 1.9      # a fall is a moment of its own and may be longer
    small.SOUNDS[name] = (a if version == "a" else b, takes, db, wet)
    # A breath of silence first: packing the file smears a hard front a little forward, and without room it would click.
    return np.r_[np.zeros(n_of(0.004)), small.render(name, take)]


if __name__ == "__main__":
    args = sys.argv[1:]
    out = os.path.join(small.RESOURCES, "Sfx")
    if "--out" in args:
        i = args.index("--out")
        out = args[i + 1]
        del args[i:i + 2]
    for name in args or SOUNDS:
        for version in "ab":
            for take in range(1, SOUNDS[name][2] + 1):
                small.write(os.path.join(out, f"{name}_{version}{take}.ogg"), render(name, version, take))
        print(name, "done", flush=True)
