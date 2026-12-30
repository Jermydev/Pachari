"""
Pachari's small sounds: one for every skill's action, the level up, and the cues for moments and clicks
(Scripts/Audio/Cues.cs names them).

The rule they are made by: you must hear that you did something. Every sound has a sharp bright front (so the ear
knows at once what it is), a body, and a short tail; none is a single dull tick. They sit about as loud as the songs.
What a sound is made of follows the thing itself: iron rings, wood knocks, water splashes, and the rewards are played
on the instruments of the songs (Art/Music/build_songs.py) so they belong to the same world.

Levels are set by each sound's loudest 100 ms, in dB (SOUNDS below).

Needs numpy and ffmpeg (with libvorbis) on the path. Blender's own Python will do:
    python build_sounds.py [name ...] [--out folder]
Writes Resources/Sfx/<name>_<take>.ogg. The fanfare of level 99 is in build_fanfare.py.
"""
import importlib.util
import os
import subprocess
import sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
RESOURCES = os.path.join(os.path.dirname(os.path.dirname(HERE)), "PachariGame", "Assets", "Pachari", "Resources")
spec = importlib.util.spec_from_file_location("build_songs", os.path.join(HERE, "..", "Music", "build_songs.py"))
songs = importlib.util.module_from_spec(spec)
spec.loader.exec_module(songs)
SR, band, hz = songs.SR, songs.band, songs.hz
TAU = 2 * np.pi


def n_of(s): return int(s * SR)
def t_of(s): return np.arange(n_of(s)) / SR
def top(x): return x / (np.abs(x).max() + 1e-9)


# --- what the sounds are made of ----------------------------------------------------------------
def ring(freqs, seconds, decay, r, gains=None, drift=0.01):
    """Something hard that rings: each tone dies at its own speed, the high ones first."""
    t = t_of(seconds)
    y = np.zeros(len(t))
    for i, f in enumerate(freqs):
        f = f * r.uniform(1 - drift, 1 + drift)
        y += (gains[i] if gains else 1 / (1 + i * 0.5)) * np.sin(TAU * f * t + r.uniform(0, 6)) * np.exp(-t * decay * (1 + 0.35 * i))
    return y


def crack(seconds, low, high, decay, r, attack=0.001):
    """The sharp front of a hit: this is what makes a sound clear."""
    t = t_of(seconds)
    return top(band(r.normal(size=len(t)), low, high) * np.exp(-t * decay) * np.clip(t / attack, 0, 1))


def thump(f, drop, seconds):
    """The weight under a hit: a low tone that falls as it lands."""
    t = t_of(seconds)
    return np.sin(TAU * np.cumsum(f * (1 + drop * np.exp(-t * 40))) / SR) * np.exp(-t * 5 / seconds)


def swish(seconds, f0, f1, r, bow=1.0):
    """Something moving through the air: its pitch goes from f0 to f1."""
    n = n_of(seconds)
    x, y, steps = r.normal(size=n), np.zeros(n), 8
    for i in range(steps):
        fc = f0 * (f1 / f0) ** ((i + 0.5) / steps)
        y += band(x, fc * 0.6, fc * 1.7) * np.clip(1 - np.abs(np.arange(n) / n * steps - (i + 0.5)), 0, 1)
    return top(y * np.sin(np.pi * np.linspace(0, 1, n)) ** bow)


def rustle(seconds, low, high, r, grains=30):
    """Leaves, cloth, paper: many small touches, never a steady hiss."""
    n = n_of(seconds)
    e = np.zeros(n)
    for _ in range(grains):
        size = n_of(r.uniform(0.006, 0.025))
        at = r.integers(0, max(1, n - size))
        e[at:at + size] += np.hanning(size)[:n - at] * r.uniform(0.3, 1)
    return top(band(r.normal(size=n), low, high) * e * np.sin(np.pi * np.linspace(0, 1, n)) ** 0.6)


def bits(r, count, start, gap, low=900, high=5000, gain=(0.12, 0.3)):
    """Small things falling after the hit."""
    return [(start + i * r.uniform(*gap), crack(0.03, low, high, 140, r), r.uniform(*gain)) for i in range(count)]


def wood(r, f, seconds=0.14, decay=42, snap=0.5):
    """A knock on wood: a clear tock."""
    return mix(seconds + 0.02, (0, crack(0.02, 1800, 9000, 260, r), snap), (0, ring([f, f * 2.4, f * 4.1], seconds, decay, r), 1.0))


def metal(r, f, seconds=0.4, decay=12, snap=0.8):
    """Iron struck: a hard front and a ring that is not in tune with itself."""
    return mix(seconds, (0, crack(0.03, 1500, 10000, 170, r), snap), (0, ring([f, f * 1.58, f * 2.37, f * 3.4, f * 4.6], seconds, decay, r), 0.55))


def coin(r, f=None, seconds=0.3):
    f = f or r.uniform(2300, 3600)
    return mix(seconds, (0, ring([f, f * 1.52, f * 2.21, f * 2.9], seconds, 16, r, drift=0.02), 1.0), (0, crack(0.008, 4000, 12000, 500, r), 0.3))


def mix(seconds, *parts):
    y = np.zeros(n_of(seconds))
    for at, x, g in parts:
        a = n_of(at)
        x = x[:len(y) - a]
        y[a:a + len(x)] += x * g
    return y


def play(make, r, m, d, cut=None):
    """One note on an instrument of the songs."""
    songs.rng = r
    songs._plucks.clear()
    y = make(m, d)
    return y[:n_of(cut)] if cut else y


def harp(r, m, d=0.5): return play(songs.harp, r, m, d)
def bell(r, m, cut=0.9): return play(songs.chime, r, m, 1, cut)
def lute(r, m, d=0.6): return play(songs.lute, r, m, d)


def trumpet(m, d):
    """Bright brass: a quick tongue and a lot of shine."""
    t = songs.secs(d + 0.12)
    p = songs.vibrato(m, t, 5.6, 6, 0.3)
    swell = np.clip(t / 0.035, 0, 1) * (0.8 + 0.2 * np.exp(-t * 3))
    y = sum(np.sin(k * p) / k ** 0.8 * swell ** (0.35 * k) for k in range(1, 24) if k * hz(m) < 9000)
    return band(y, 180, 5400) * songs.shape(len(t), 0.012, 0.12) * 0.5


def key(take, steps=(0, 2, -1, 3, -3)): return steps[take % len(steps)]


def tune(r, start, step, notes, who=harp, gain=0.8):
    return [(start + i * step, who(r, m), gain) for i, m in enumerate(notes)]


# --- the skills: what you hear each time an action is done --------------------------------------
def mining(r, k):
    """The pick bites rock: iron rings, stone answers, a few bits fall."""
    return mix(0.6, (0, metal(r, r.uniform(1500, 1900), 0.5, 11), 1.0), (0, thump(130, 0.8, 0.18), 0.9), *bits(r, 5, 0.09, (0.03, 0.07)))


def woodcutting(r, k):
    """The axe goes in: a deep knock, the crack of the grain, the trunk humming a moment."""
    f = r.uniform(230, 290)
    return mix(0.55, (0, crack(0.045, 1200, 8000, 110, r), 1.0), (0, thump(105, 0.9, 0.28), 1.0), (0.004, ring([f, f * 2.3, f * 3.7, f * 5.2], 0.35, 22, r), 0.7),
               (0.13 + r.uniform(0, 0.04), crack(0.02, 2500, 9000, 220, r), 0.25), (0.2 + r.uniform(0, 0.05), crack(0.015, 3000, 9000, 260, r), 0.15))


def fishing(r, k):
    """A fish pulled out: a splash that opens and falls back, then drops."""
    t = t_of(0.5)
    splash = band(r.normal(size=len(t)), 700, 7500) * np.clip(t / 0.012, 0, 1) * np.exp(-t * 9) * (1 + 0.5 * np.sin(TAU * 23 * t + r.uniform(0, 6)))
    return mix(0.75, (0, top(splash), 1.0), (0, thump(170, 1.2, 0.16), 0.6), *bits(r, 4, 0.28, (0.05, 0.09), 2000, 8000, (0.12, 0.25)))


def cooking(r, k):
    """Food dropped into a hot pan: the pan sounds once, then it spits and sizzles down."""
    t = t_of(0.6)
    spit = band(r.normal(size=len(t)), 2500, 10000) * np.exp(-t * 6) * (0.35 + 0.65 * (r.uniform(size=len(t)) > 0.93))
    f = r.uniform(520, 640)
    return mix(0.7, (0, ring([f, f * 2.76, f * 5.4], 0.3, 20, r), 0.5), (0, thump(140, 0.6, 0.12), 0.5), (0.02, top(spit), 0.9), *bits(r, 6, 0.06, (0.04, 0.09), 3000, 10000, (0.15, 0.4)))


def alchemy(r, k):
    """A cork pulled, glass touching glass, and the potion fizzing up."""
    f = r.uniform(2000, 2500)
    t = t_of(0.45)
    fizz = band(r.normal(size=len(t)), 4000, 11000) * np.exp(-t * 7) * np.clip(t / 0.03, 0, 1) * (0.3 + 0.7 * (r.uniform(size=len(t)) > 0.9))
    return mix(0.8, (0, thump(420, 1.6, 0.07), 0.9), (0, crack(0.015, 1500, 8000, 300, r), 0.6), (0.11, ring([f, f * 1.61, f * 2.45, f * 3.3], 0.45, 13, r), 0.7),
               (0.11, crack(0.006, 5000, 12000, 600, r), 0.3), (0.16, top(fizz), 0.5), (0.3, bell(r, 84 + key(k), 0.45), 0.25))


def smithing(r, k):
    """The hammer on the anvil: one hard clang and the bounce after it."""
    f = r.uniform(900, 1060)
    return mix(0.75, (0, crack(0.03, 1200, 10000, 150, r), 1.0), (0, ring([f, f * 2.69, f * 4.18, f * 6.0, f * 7.5], 0.6, 9, r), 0.6), (0, thump(150, 0.8, 0.14), 0.9),
               (0.15, crack(0.012, 2500, 10000, 300, r), 0.3), (0.15, ring([f * 1.01, f * 2.7], 0.25, 22, r), 0.22))


def woodworking(r, k):
    """Two strokes of the saw, there and back, and a tap of the mallet."""
    def stroke(seconds, f0, f1):
        t = t_of(seconds)
        return swish(seconds, f0, f1, r, 0.7) * (0.45 + 0.55 * (np.sin(TAU * r.uniform(85, 110) * t) > 0))
    return mix(0.7, (0, stroke(0.17, 1800, 3200), 0.8), (0.19, stroke(0.17, 2900, 1600), 0.7), (0.42, wood(r, r.uniform(430, 520), 0.16, 34), 1.0), (0.42, thump(160, 0.5, 0.1), 0.5))


# A chisel in stone. The owner wanted to hear real chiseling, so nothing here has a note: every stroke is made of many knocks that are too short for one.
def grain(r, f, gone):
    """One tiny damped knock at about this height, gone after so many seconds."""
    t = t_of(gone * 1.3)
    return np.sin(TAU * f * t + r.uniform(0, TAU)) * np.exp(-t * 4.6 / gone) * np.clip(t / 0.00012, 0, 1)


def put(y, at, x, g):
    a = n_of(at)
    if a < len(y):
        x = x[:len(y) - a]
        y[a:a + len(x)] += x * g


def chisel(r, low, high, count=6):
    """The steel of one chisel: a few heights far from any simple ratio, so together they are a tick and no note."""
    while True:
        f = np.sort(np.exp(r.uniform(np.log(low), np.log(high), count)))
        if (f[1:] / f[:-1]).min() > 1.09 and all(abs(a / c - n) > 0.07 for a in f for c in f if a > c for n in (1.5, 2, 3)): return f


def hammer_on(r, steel):
    """The hammer on the head of the chisel. The hand holds it, so it is gone at once."""
    y = np.zeros(n_of(0.06))
    for i, f in enumerate(steel):                           # each stroke lands a little elsewhere on the head
        put(y, r.uniform(0, 0.0003), grain(r, f * r.uniform(0.985, 1.015), r.uniform(0.028, 0.046) * (steel[0] / f) ** 0.3), r.uniform(0.35, 1) / (1 + 0.18 * i))
    for _ in range(9): put(y, r.uniform(0, 0.0012), grain(r, r.uniform(3500, 11500), 0.0022), r.uniform(0.3, 0.9))
    return top(y)


def crunch(r, seconds, low=700, high=5000, count=130):
    """The stone gives way: many small breaks close together, some much stronger than others, fewer towards the end."""
    y = np.zeros(n_of(seconds + 0.012))
    for _ in range(count):
        at = seconds * r.beta(0.75, 2.1)
        f = np.exp(r.uniform(np.log(low), np.log(high)))
        put(y, at, grain(r, f, r.uniform(2.2, 5.5) / f + 0.0009), min(5, (1 + r.pareto(1.7)) * 0.4) * (1 - at / seconds * 0.8) * (f / 2000) ** 0.75)
    return top(np.tanh(y / (np.abs(y).max() + 1e-9) * 2.4))


def slab(r, f, seconds):
    """The weight of the stone under it, short and dry."""
    t = t_of(seconds * 1.3)
    y = sum(g * np.sin(TAU * f * m * t * r.uniform(0.98, 1.02) + p) * np.exp(-t * 4.6 / (seconds / m ** 0.6)) for m, g, p in ((1, 1, 0), (1.63, 0.55, 1.1), (2.37, 0.3, 2.3)))
    return top(y * np.clip(t / 0.0012, 0, 1))


def chip(r, f):
    """A splinter of stone that lands."""
    gone = r.uniform(0.002, 0.005)
    y = np.zeros(n_of(gone * 1.6))
    for m, g in ((1, 1), (r.uniform(1.31, 1.42), 0.7), (r.uniform(1.75, 1.9), 0.55), (r.uniform(2.5, 2.8), 0.3)): put(y, 0, grain(r, min(f * m, 14000), gone / m ** 0.5), g)
    return top(y)


def chips(r, count, start, end, loud, bouncing):
    """What falls after a stroke: single splinters, fewer and quieter with time, and some of them bounce."""
    parts = []
    for _ in range(count):
        p = r.beta(1.0, 2.2)
        parts.append((start + p * (end - start), chip(r, np.exp(r.uniform(np.log(1500), np.log(6500)))), loud * (1 - 0.75 * p) * r.uniform(0.25, 1)))
    for _ in range(bouncing):
        at, gap, g, f = start + r.uniform(0.1, 0.35) * (end - start), r.uniform(0.045, 0.07), loud * r.uniform(0.8, 1.1), r.uniform(2300, 4800)
        for _ in range(r.integers(3, 5)):
            parts.append((at, chip(r, f * r.uniform(0.97, 1.03)), g))
            at += gap
            gap *= r.uniform(0.55, 0.68)
            g *= r.uniform(0.55, 0.7)
    return parts


def stroke(r, steel, hard, weight, f, after, count, bouncing, bite, tick):
    """One stroke: steel, stone, weight and what falls. A harder one (hard, 0 to 1) is louder and breaks more."""
    parts = [(0, hammer_on(r, steel), tick * (0.75 + 0.25 * hard)), (0.0006, crunch(r, bite * (0.65 + 0.45 * hard), count=int(70 + 90 * hard)), 1.0),
             (0.0004, slab(r, f * r.uniform(0.95, 1.05), r.uniform(0.040, 0.048)), weight * (0.6 + 0.4 * hard)), (r.uniform(0.028, 0.042), crunch(r, 0.007, 1200, 6000, 16), 0.16 * hard)]
    parts += chips(r, count, after[0] * r.uniform(0.7, 1), after[1], 0.26 * (0.5 + 0.5 * hard), bouncing)
    return mix(after[1] + 0.25, *[(at, x, g * hard) for at, x, g in parts])


def runecarving(r, k):
    """A few quick strokes of the chisel, uneven as a hand makes them, the last one the strongest, then the chips fall."""
    times, hard, f, rounded = (((0, .172, .331, .545), (.55, .42, .62, 1), 245, 1.60067), ((0, .214, .405), (.5, .68, 1), 262, 1.62627), ((0, .138, .322, .468), (.48, .36, .58, 1), 230, 1.70868))[(k - 1) % 3]
    r = np.random.default_rng(12560 + k)                    # the very takes that the owner heard and chose
    steel, last = chisel(r, 2700, 8000), times[-1]
    x = mix(last + 0.72, *[(at, stroke(r, steel, h, 0.40, f, (0.06, 0.15), 4, 0, 0.022, 1.75), 1) for at, h in zip(times[:-1], hard)],
            (last, stroke(r, steel, 1, 0.46, f, (0.075, 0.34), 15, 2, 0.030, 1.6), 1))
    y, soft = np.r_[x, np.zeros(n_of(0.06))], np.convolve(x, np.hanning(9) / np.hanning(9).sum(), "same")
    for at, g in ((0.0071, .13), (0.0118, .10), (0.0193, .075), (0.0287, .05), (0.0402, .03)): put(y, at * r.uniform(0.95, 1.05), soft, g)     # the nearest wall: single answers, no hiss
    y, n = top(y), len(y) * 2
    f = np.fft.rfftfreq(n, 1 / SR)
    y = top(np.fft.irfft(np.fft.rfft(y, n) * f ** 2 / (f ** 2 + 95 ** 2) / np.sqrt(1 + (f / 13500) ** 6))[:len(y)])
    x = np.tanh(y * rounded) / np.tanh(rounded) * 0.85      # as loud as the other skills: -18.3 LUFS
    live = np.where(np.abs(x) > 0.0022)[0]
    x = x[max(0, live[0] - n_of(0.001)):live[-1] + n_of(0.02)]
    x[:n_of(0.0004)] *= np.linspace(0, 1, n_of(0.0004))
    x[-n_of(0.03):] *= np.linspace(1, 0, n_of(0.03)) ** 1.5
    return x


def herbalism(r, k):
    """A hand goes into the leaves and a stem snaps."""
    return mix(0.6, (0, rustle(0.3, 2000, 9000, r, 34), 0.7), (0.2, crack(0.02, 2500, 10000, 200, r), 1.0), (0.2, ring([r.uniform(1300, 1700), 3300], 0.08, 60, r), 0.5),
               (0.25, rustle(0.25, 1500, 7000, r, 16), 0.35))


def leatherworking(r, k):
    """The awl punched through the hide, the thread drawn tight, and the knot."""
    t = t_of(0.2)
    pull = swish(0.2, 900, 2400, r, 0.8) * (0.5 + 0.5 * np.sin(TAU * 70 * t) ** 2)
    return mix(0.65, (0, crack(0.02, 1500, 8000, 200, r), 1.0), (0, thump(210, 0.9, 0.09), 1.0), (0.12, pull, 0.6), (0.36, crack(0.012, 2500, 10000, 300, r), 0.6),
               (0.36, ring([r.uniform(700, 850), 1900], 0.1, 45, r), 0.6))


def weaving(r, k):
    """The loom: the shuttle slides across, then the beam knocks the thread home, twice."""
    f = r.uniform(380, 460)
    return mix(0.6, (0, swish(0.16, 800, 1900, r, 0.9), 0.55), (0.17, wood(r, f, 0.14, 36), 1.0), (0.17, thump(140, 0.5, 0.09), 0.5), (0.31, wood(r, f * 1.06, 0.14, 38), 0.8))


def melee(r, k):
    """The blade swings and meets steel."""
    return mix(0.7, (0, swish(0.14, 700, 3200, r, 1.3), 0.6), (0.12, metal(r, r.uniform(1200, 1500), 0.5, 13, 1.0), 1.0), (0.12, thump(120, 1.0, 0.16), 0.7))


def ranged(r, k):
    """The bowstring snaps forward, the arrow hisses off and knocks into its mark."""
    f = r.uniform(170, 200)
    return mix(0.6, (0, crack(0.01, 1500, 8000, 350, r), 0.7), (0, ring([f, f * 2, f * 3, f * 4.02], 0.2, 22, r), 0.9), (0.04, swish(0.18, 4200, 1500, r, 1.0), 0.5),
               (0.27, wood(r, r.uniform(480, 560), 0.15, 36, 0.8), 1.0), (0.27, thump(150, 0.7, 0.1), 0.7))


def magic(r, k):
    """The spell gathers and goes off: air rushing up, three bells, a spark."""
    base = 79 + key(k, (0, 2, -2))
    return mix(0.95, (0, swish(0.3, 900, 4200, r, 1.4), 0.45), *tune(r, 0.08, 0.075, (base, base + 5, base + 9), bell, 0.45), (0.3, bell(r, base + 12, 0.6), 0.7),
               (0.3, crack(0.02, 3000, 12000, 180, r), 0.5), (0.3, thump(180, 1.0, 0.14), 0.45))


def defence(r, k):
    """The shield takes the blow: boards and the iron rim."""
    f = r.uniform(240, 290)
    return mix(0.45, (0, crack(0.035, 1000, 8000, 120, r), 1.0), (0, thump(150, 0.9, 0.2), 1.0), (0, ring([f, f * 2.3, f * 3.6], 0.22, 28, r), 0.7),
               (0.004, ring([r.uniform(1600, 1900), 2900, 4300], 0.25, 24, r), 0.3))


def hunting(r, k):
    """The bow is loosed, the arrow lands with a thud, and the brush stirs."""
    f = r.uniform(150, 175)
    return mix(0.8, (0, crack(0.01, 1500, 8000, 350, r), 0.7), (0, ring([f, f * 2, f * 3, f * 4.02], 0.2, 22, r), 0.9), (0.04, swish(0.2, 3800, 1300, r, 1.0), 0.45),
               (0.3, thump(95, 1.2, 0.22), 1.0), (0.3, crack(0.03, 600, 4000, 110, r), 0.6), (0.38, rustle(0.35, 1800, 8000, r, 22), 0.4))


def levelup(r, k):
    """A level: a run up the harp, a bright call of two notes, a drum under it."""
    base = 60 + key(k, (0, 2, 4))
    return mix(1.5, *tune(r, 0, 0.065, (base, base + 4, base + 7, base + 12, base + 16), harp, 0.6), (0.3, trumpet(base + 19, 0.14), 0.6), (0.47, trumpet(base + 24, 0.55), 0.75),
               (0.47, trumpet(base + 16, 0.55), 0.4), (0.47, bell(r, base + 36, 0.9), 0.3), (0.3, thump(95, 0.7, 0.3), 0.5), (0.47, thump(70, 1.0, 0.6), 0.8),
               (0.47, crack(0.5, 3000, 11000, 6, r, 0.004), 0.12))


# --- moments ------------------------------------------------------------------------------------
def raredrop(r, k):
    """Something glints: a spark, and bells running up."""
    base = 79 + key(k)
    return mix(1.1, (0, crack(0.012, 4000, 12000, 350, r), 0.4), *tune(r, 0, 0.08, (base, base + 7, base + 12), bell, 0.6), *tune(r, 0.02, 0.08, (base - 12, base - 5, base), harp, 0.5),
               (0.26, coin(r, 3100), 0.25))


def questdone(r, k):
    """The stamp comes down on the contract, then a small tune of four notes."""
    base = 72 + key(k)
    return mix(1.4, (0, thump(110, 0.9, 0.2), 1.0), (0, crack(0.04, 800, 6000, 100, r), 0.9), (0, ring([300, 720], 0.15, 34, r), 0.5),
               *tune(r, 0.22, 0.1, (base, base + 4, base + 7, base + 12), harp, 0.75), (0.52, bell(r, base + 24, 0.8), 0.4))


def legendary(r, k):
    """A golden moment: a deep bell, a run over the harp, brass opening up and a shine that stays."""
    base = 60 + key(k, (0, 2))
    low = hz(base - 12)
    return mix(1.6, (0, ring([low, low * 2.0, low * 2.76, low * 5.4], 1.5, 2.6, r), 0.7), (0, crack(0.03, 1500, 9000, 150, r), 0.5), (0, thump(65, 1.0, 0.7), 0.9),
               *tune(r, 0.05, 0.06, (base, base + 4, base + 7, base + 12, base + 16, base + 19, base + 24), harp, 0.6),
               (0.47, trumpet(base + 12, 0.8), 0.5), (0.47, trumpet(base + 16, 0.8), 0.45), (0.47, trumpet(base + 19, 0.8), 0.45), (0.47, trumpet(base + 24, 0.8), 0.6),
               (0.47, crack(0.6, 3000, 11000, 5, r, 0.004), 0.14), *tune(r, 0.55, 0.11, (base + 36, base + 31, base + 36, base + 40), bell, 0.3))


def fall(r, k):
    """Defeated: the body goes down and two low strings follow it. No drama."""
    base = 52 + key(k, (0, -1, 1))
    return mix(1.3, (0, thump(85, 1.2, 0.3), 1.0), (0, crack(0.05, 400, 3500, 80, r), 0.7), (0.05, rustle(0.25, 600, 4000, r, 14), 0.3),
               (0.25, lute(r, base, 0.5), 0.8), (0.5, lute(r, base - 5, 0.8), 0.9), (0.5, thump(60, 0.5, 0.4), 0.4))


def golden(r, k):
    """A golden enemy steps out: coins glint and small bells go up after them."""
    base = 84 + key(k)
    return mix(1.1, (0, coin(r, 2500), 0.6), (0.06, coin(r, 3300), 0.6), *tune(r, 0.12, 0.085, (base, base + 4, base + 7, base + 12), bell, 0.6), (0.37, coin(r, 3900), 0.3))


def special(r, k):
    """A special attack goes off: a swing that rises and one bright strike at its end."""
    base = 76 + key(k)
    return mix(0.75, (0, swish(0.22, 500, 3800, r, 1.6), 0.7), (0.2, crack(0.03, 1500, 11000, 150, r), 1.0), (0.2, metal(r, hz(base), 0.4, 14, 0.3), 0.7), (0.2, bell(r, base + 12, 0.5), 0.5),
               (0.2, thump(110, 1.2, 0.18), 0.8))


def bossmove(r, k):
    """A boss strikes the ground: deep, and stones roll after it."""
    return mix(1.0, (0, thump(55, 1.6, 0.6), 1.0), (0, thump(110, 1.0, 0.25), 0.7), (0, crack(0.08, 200, 3500, 50, r), 0.9), (0, crack(0.02, 2000, 9000, 200, r), 0.35),
               *bits(r, 8, 0.15, (0.04, 0.09), 300, 2800, (0.15, 0.4)))


def friend(r, k):
    """News of a friend: a call of two notes, answered by the whole chord."""
    base = 72 + key(k)
    whistle = lambda m, d: play(songs.whistle, r, m, d)
    return mix(1.3, (0, whistle(base + 7, 0.13), 0.6), (0.17, whistle(base + 12, 0.3), 0.7), (0, harp(r, base + 7), 0.4), (0.17, harp(r, base + 12), 0.5),
               *[(0.5 + i * 0.03, harp(r, m, 0.6), 0.7) for i, m in enumerate((base, base + 4, base + 7, base + 12))], (0.5, bell(r, base + 24, 0.7), 0.3))


def gift(r, k):
    """Paper is pulled open, and something nice is in it."""
    base = 76 + key(k)
    return mix(1.1, (0, rustle(0.24, 2500, 10000, r, 26), 0.6), (0.1, crack(0.015, 3000, 11000, 250, r), 0.4), *tune(r, 0.28, 0.1, (base, base + 3, base + 8), harp, 0.75),
               (0.48, bell(r, base + 20, 0.6), 0.45))


def tradeasked(r, k):
    """Somebody knocks on the door, twice, and waits: one note that asks."""
    f = r.uniform(225, 250)
    knock = lambda: mix(0.2, (0, wood(r, f * r.uniform(0.98, 1.03), 0.16, 30, 0.6), 1.0), (0, thump(120, 0.6, 0.12), 0.8))
    base = 67 + key(k)
    return mix(1.1, (0, knock(), 1.0), (0.17, knock(), 0.9), (0.42, harp(r, base), 0.6), (0.54, harp(r, base + 5), 0.75), (0.54, bell(r, base + 17, 0.5), 0.25))


def tradedone(r, k):
    """Hands are shaken on it: two chords, the second one home, and a coin."""
    base = 67 + key(k)
    return mix(1.2, (0, thump(140, 0.6, 0.12), 0.6), (0, harp(r, base), 0.7), (0, harp(r, base + 4), 0.6), (0.01, harp(r, base + 10), 0.5),
               (0.2, harp(r, base + 5), 0.75), (0.2, harp(r, base + 9), 0.65), (0.21, harp(r, base + 12), 0.75), (0.2, bell(r, base + 24, 0.7), 0.35), (0.3, coin(r, 2900), 0.3))


def goal(r, k):
    """As much as was asked for: the last one is put down, and two notes close the list."""
    base = 79 + key(k)
    return mix(1.0, (0, wood(r, 520, 0.14, 38), 0.9), (0, thump(150, 0.5, 0.1), 0.6), (0.13, harp(r, base - 5), 0.75), (0.27, harp(r, base), 0.85), (0.27, bell(r, base + 12, 0.7), 0.4))


def page(r, k):
    """An old piece of paper is unfolded, and something about it glows."""
    base = 74 + key(k)
    return mix(1.2, (0, rustle(0.3, 2200, 9000, r, 22), 0.65), (0.05, crack(0.012, 3000, 10000, 300, r), 0.3), (0.22, crack(0.012, 3000, 10000, 300, r), 0.25),
               *tune(r, 0.34, 0.13, (base, base + 7), bell, 0.55), *tune(r, 0.34, 0.13, (base - 12, base - 5), harp, 0.5))


def dig(r, k):
    """The spade goes into the soil twice, and the earth falls beside the hole."""
    def cut(f):
        return mix(0.3, (0, crack(0.09, 300, 4500, 38, r, 0.004), 1.0), (0, thump(f, 0.8, 0.16), 0.8), (0.004, ring([r.uniform(1700, 2100), 3100], 0.1, 50, r), 0.2))
    return mix(0.95, (0, cut(115), 1.0), (0.3, cut(100), 0.9), *bits(r, 6, 0.48, (0.03, 0.07), 500, 3500, (0.15, 0.35)))


# --- money, goods and the fight -----------------------------------------------------------------
def coins(r, k):
    """Selling: a handful of coins landing on each other."""
    parts, at = [(0, crack(0.01, 3000, 11000, 400, r), 0.25)], 0.0
    for i in range(5 + k % 2):
        parts.append((at, coin(r), r.uniform(0.5, 1.0) * 0.95 ** i))
        at += r.uniform(0.045, 0.075)
    return mix(0.7, *parts)


def buy(r, k):
    """Buying: a coin laid on the counter, and the goods pushed over."""
    return mix(0.6, (0, coin(r, r.uniform(2400, 3000)), 0.8), (0.01, wood(r, r.uniform(330, 390), 0.12, 44, 0.3), 0.7), (0.14, swish(0.18, 900, 1800, r, 0.8), 0.35),
               (0.31, wood(r, r.uniform(260, 300), 0.12, 40, 0.4), 0.8), (0.31, thump(130, 0.5, 0.09), 0.6))


def donate(r, k):
    """A sack set down on the boards for the town, and two warm notes of thanks."""
    base = 67 + key(k)
    return mix(1.0, (0, thump(85, 0.9, 0.25), 1.0), (0, crack(0.06, 400, 3500, 70, r), 0.6), (0.01, rustle(0.2, 800, 5000, r, 16), 0.4), (0.02, ring([210, 480], 0.2, 26, r), 0.4),
               (0.25, harp(r, base), 0.6), (0.37, harp(r, base + 5), 0.7))


def claim(r, k):
    """A reward taken: three rising harp notes and a bell on top."""
    base = 72 + key(k, (0, 2, -1))
    return mix(1.2, *tune(r, 0, 0.09, (base, base + 4, base + 7), harp, 0.85), (0.27, bell(r, base + 12), 0.5), (0.27, crack(0.01, 4000, 11000, 400, r), 0.12))


def harvest(r, k):
    """The crop is pulled out with a pop, shaken, and dropped into the basket."""
    return mix(0.75, (0, rustle(0.16, 1800, 8000, r, 14), 0.6), (0.1, thump(330, 1.4, 0.07), 0.9), (0.1, crack(0.015, 1500, 8000, 250, r), 0.7), (0.2, rustle(0.18, 2200, 9000, r, 14), 0.5),
               (0.42, wood(r, r.uniform(290, 350), 0.13, 38, 0.5), 1.0), (0.42, thump(150, 0.5, 0.09), 0.6))


def hit(r, k):
    """A blow landing: thick and short, with a slap on the front."""
    return mix(0.3, (0, crack(0.05, 900, 7000, 90, r), 1.0), (0, thump(r.uniform(110, 130), 1.3, 0.2), 1.0), (0.002, ring([310, 640], 0.12, 40, r), 0.4))


def block(r, k):
    """A shield takes it: boards, and the iron rim ringing."""
    f = r.uniform(250, 300)
    return mix(0.4, (0, crack(0.03, 1200, 9000, 140, r), 1.0), (0, thump(160, 0.8, 0.15), 0.9), (0, ring([f, f * 2.3], 0.18, 32, r), 0.7), (0.003, ring([r.uniform(1700, 2100), 3100, 4600], 0.28, 20, r), 0.45))


def error(r, k):
    """No: two low knocks, the second lower. Clear, but not a scolding."""
    def knock(f): return mix(0.16, (0, crack(0.012, 800, 4000, 300, r), 0.35), (0, ring([f, f * 2, f * 3.01], 0.15, 30, r, [1, 0.5, 0.25]), 1.0), (0, thump(f / 2, 0.3, 0.1), 0.5))
    return mix(0.38, (0, knock(233), 1.0), (0.14, knock(175), 1.0))


def equip(r, k):
    """Gear put on: leather pulled, a buckle snapping shut."""
    t = t_of(0.16)
    pull = top(band(r.normal(size=len(t)), 500, 4500) * np.sin(np.pi * t / 0.16) ** 2)
    f = r.uniform(2100, 2600)
    return mix(0.45, (0, pull, 0.45), (0.15, crack(0.012, 2500, 11000, 350, r), 0.8), (0.15, ring([f, f * 1.6, f * 2.7], 0.25, 28, r), 0.6), (0.15, thump(180, 0.5, 0.08), 0.5))


def unequip(r, k):
    """Gear taken off: the buckle let go, the strap sliding out."""
    f = r.uniform(1700, 2000)
    return mix(0.42, (0, crack(0.012, 2500, 10000, 350, r), 0.7), (0, ring([f, f * 1.6], 0.14, 38, r), 0.5), (0.05, swish(0.2, 2600, 800, r, 0.8), 0.5), (0.24, thump(140, 0.5, 0.09), 0.5))


def eat(r, k):
    """Three good bites."""
    def bite(low): return mix(0.09, (0, crack(0.06, low, low * 6, 70, r, 0.002), 1.0), (0.012, crack(0.03, low * 2, low * 8, 150, r), 0.5), (0, thump(low / 4, 0.6, 0.05), 0.4))
    return mix(0.5, (0, bite(800), 1.0), (0.13, bite(700), 0.9), (0.26, bite(600), 0.85))


# --- the player's own clicks: heard all the time, so short, but each is a clear knock ------------
def click(r, k):
    """An ordinary button: a wooden tock, two woods a hair apart."""
    f = 820 * 2 ** (r.uniform(-1, 1) / 12)
    return mix(0.14, (0, wood(r, f, 0.12, 46), 1.0), (0.012, ring([f * 1.5, f * 3.2], 0.1, 60, r), 0.35))


def tab(r, k):
    """Another page: a lighter, higher tock."""
    return wood(r, 1250 * 2 ** (r.uniform(-1, 1) / 12), 0.11, 55)


def hover(r, k):
    """The pointer passing over: the smallest tick there is."""
    return ring([r.uniform(1700, 2100), 3900], 0.04, 110, r)


def opened(r, k):
    """A lid lifts: two tocks going up."""
    f = r.uniform(470, 540)
    return mix(0.3, (0, wood(r, f, 0.12, 44), 0.8), (0.07, wood(r, f * 1.5, 0.14, 40), 1.0), (0, swish(0.12, 900, 2400, r), 0.2))


def closed(r, k):
    """And comes down: two tocks going down, the last one with weight."""
    f = r.uniform(470, 540)
    return mix(0.3, (0, wood(r, f * 1.5, 0.1, 48), 0.8), (0.07, wood(r, f, 0.14, 40), 1.0), (0.07, thump(130, 0.5, 0.09), 0.6))


def switchon(r, k):
    """A switch thrown on: click, and a higher one."""
    return mix(0.22, (0, wood(r, 900, 0.07, 70), 0.8), (0.06, wood(r, 1350, 0.12, 48), 1.0))


def switchoff(r, k):
    return mix(0.22, (0, wood(r, 1350, 0.07, 70), 0.8), (0.06, wood(r, 900, 0.12, 48), 1.0))


def pin(r, k):
    """A small lock snapping shut."""
    f = r.uniform(2500, 2900)
    return mix(0.25, (0, crack(0.01, 3000, 12000, 400, r), 1.0), (0, ring([f, f * 1.57, f * 2.4], 0.16, 34, r), 0.7), (0.035, crack(0.008, 2000, 9000, 450, r), 0.6), (0.035, thump(220, 0.5, 0.05), 0.6))


def chat(r, k):
    """A word between friends: two small wooden notes, the second higher."""
    base = 81 + key(k)
    def bar(m): return mix(0.25, (0, crack(0.006, 2500, 9000, 500, r), 0.25), (0, ring([hz(m), hz(m) * 4.0, hz(m) * 9.2], 0.24, 16, r, [1, 0.3, 0.1]), 1.0))
    return mix(0.42, (0, bar(base), 0.9), (0.09, bar(base + 5), 1.0))


# name: how it is made, takes, loudest 100 ms in dB (None: it comes finished), room
SOUNDS = {
    "mining": (mining, 3, -14, 0.12), "woodcutting": (woodcutting, 3, -14, 0.12), "fishing": (fishing, 3, -15, 0.1), "cooking": (cooking, 3, -15, 0.08),
    "alchemy": (alchemy, 3, -15, 0.1), "smithing": (smithing, 3, -14, 0.12), "woodworking": (woodworking, 3, -15, 0.08), "herbalism": (herbalism, 3, -16, 0.08),
    "leatherworking": (leatherworking, 3, -15, 0.08), "weaving": (weaving, 5, -15, 0.08), "runecarving": (runecarving, 3, None, 0), "melee": (melee, 3, -14, 0.1), "ranged": (ranged, 3, -14, 0.1),
    "magic": (magic, 3, -14, 0.14), "defence": (defence, 3, -14, 0.1), "hunting": (hunting, 3, -14, 0.1), "levelup": (levelup, 3, -12, 0.16),
    "cue_raredrop": (raredrop, 3, -13, 0.16), "cue_questdone": (questdone, 3, -13, 0.14), "cue_legendary": (legendary, 2, -11, 0.18), "cue_fall": (fall, 3, -14, 0.14),
    "cue_golden": (golden, 3, -13, 0.16), "cue_special": (special, 4, -14, 0.1), "cue_bossmove": (bossmove, 3, -12, 0.14), "cue_friend": (friend, 3, -13, 0.16),
    "cue_gift": (gift, 3, -14, 0.14), "cue_tradeasked": (tradeasked, 3, -14, 0.12), "cue_tradedone": (tradedone, 3, -13, 0.14), "cue_goal": (goal, 3, -14, 0.14),
    "cue_page": (page, 3, -14, 0.14), "cue_dig": (dig, 3, -14, 0.08),
    "cue_coins": (coins, 4, -15, 0.1), "cue_buy": (buy, 4, -16, 0.08), "cue_donate": (donate, 3, -14, 0.1), "cue_claim": (claim, 3, -14, 0.14),
    "cue_harvest": (harvest, 4, -15, 0.08), "cue_hit": (hit, 4, -15, 0.08), "cue_block": (block, 4, -15, 0.08), "cue_error": (error, 3, -17, 0.06),
    "cue_equip": (equip, 3, -16, 0.08), "cue_unequip": (unequip, 3, -17, 0.08), "cue_eat": (eat, 4, -16, 0.06),
    "cue_wood": (click, 3, -19.5, 0.05), "cue_tab": (tab, 4, -21, 0.05), "cue_open": (opened, 4, -19, 0.06), "cue_close": (closed, 4, -19, 0.06),
    "cue_switchon": (switchon, 3, -20, 0.05), "cue_switchoff": (switchoff, 3, -20, 0.05), "cue_pin": (pin, 3, -19, 0.05), "cue_chat": (chat, 3, -17, 0.08),
    "cue_hover": (hover, 4, -32, 0.0),
}
LONGEST = 1.9           # seconds: the game takes no small sound of two seconds or more


def room(x, r, wet, seconds=0.35):
    """A little air around it, so it is not a dry tick."""
    if not wet: return x
    n = n_of(seconds)
    t = np.arange(n) / SR
    tail = band(r.normal(size=n), 300, 7000) * np.exp(-t * 14 * 0.35 / seconds)
    tail[:n_of(0.008)] = 0
    tail /= np.sqrt((tail ** 2).sum())
    y = np.r_[x, np.zeros(n)]
    return y + wet * np.fft.irfft(np.fft.rfft(y) * np.fft.rfft(tail, len(y)), len(y))


def level(x, db):
    w = n_of(0.1)
    e = np.convolve(x ** 2, np.ones(w) / w, "valid") if len(x) > w else np.array([(x ** 2).mean()])
    x = x * 10 ** ((db - 10 * np.log10(e.max())) / 20)
    return np.tanh(x * 1.2) / 1.2 if np.abs(x).max() > 0.6 else x


def render(name, take):
    make, _, db, wet = SOUNDS[name]
    r = np.random.default_rng(sum(map(ord, name)) * 10 + take)
    raw = make(r, take)
    if db is None: return raw
    # The filter works on the whole spectrum, so the hard start of a sound would come round again as a faint tick
    # at its end. A stretch of silence takes that tick, and is cut off again.
    dry = band(np.r_[raw, np.zeros(n_of(0.25))], 50, 13000)[:len(raw)]
    x = level(room(dry, r, wet, 0.35 if len(dry) > n_of(0.2) else 0.05), db)      # a click is over before the next one
    live = np.where(np.abs(x) > np.abs(x).max() * 0.003)[0]
    x = x[:min(len(x), live[-1] + n_of(0.03), n_of(LONGEST))]
    start, end = n_of(0.001), n_of(min(0.08, len(x) / SR * 0.3))
    x[:start] *= np.linspace(0, 1, start)                   # no click at either end
    x[-end:] *= np.linspace(1, 0, end) ** 1.5
    return x


def write(path, x):
    """One sound as an Ogg Vorbis file, the same bytes on every run."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-", "-map_metadata", "-1",
                    "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", "5", path], input=x.astype("<f4").tobytes(), check=True)


def build(names=None, folder=None):
    for name in names or SOUNDS:
        for take in range(1, SOUNDS[name][1] + 1):
            write(os.path.join(folder or os.path.join(RESOURCES, "Sfx"), f"{name}_{take}.ogg"), render(name, take))
        print(name, "done", flush=True)


if __name__ == "__main__":
    args = sys.argv[1:]
    out = None
    if "--out" in args:
        i = args.index("--out")
        out = args[i + 1]
        del args[i:i + 2]
    build(args or None, out)
