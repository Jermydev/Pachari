"""
Pachari background sounds: one quiet loop for each kind of place (forest, mine, water, meadow, forge, kitchen,
workshop, camp at night, town, dungeon, and three dungeons of their own: the clockmaker's cellar, the frozen crypt and
the temple of the buried sun). The game fades them into each other (Scripts/Audio/PlaceSounds.cs).

How a loop has no seam: everything is made on a circle. Noise is drawn as a spectrum over the whole length, slow
changes are waves that fit the length a whole number of times, echoes are added around the circle, and whatever
runs over the end goes on at the start.

Kept soft on purpose: little above 4 kHz, birds and bells far away, single sounds many seconds apart. Every loop is
levelled to the same loudness (LUFS below), about 10 dB under the music at the game's own settings.

Needs numpy and ffmpeg (with libvorbis) on the path. Blender's own Python will do:
    python build_ambience.py [place ...] [--out folder]
Writes PachariGame/Assets/Pachari/Resources/Ambience/<place>.ogg.
"""
import os
import subprocess
import sys
import numpy as np

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(REPO, "PachariGame", "Assets", "Pachari", "Resources", "Ambience")

SR = 32000              # nothing here is higher than about 10 kHz
LUFS = -20.0            # average loudness of every loop
PEAK = 0.7              # the loudest single sound, after a soft limit
QUALITY = 1             # Vorbis quality: about 55 kb/s
TAU = 2 * np.pi


class Loop:
    """A stereo buffer that is a circle."""

    def __init__(self, seconds, seed):
        self.n = int(seconds * SR)
        self.seconds = seconds
        self.rng = np.random.default_rng(seed)
        self.out = np.zeros((self.n, 2))
        self.freqs = np.fft.rfftfreq(self.n, 1 / SR)

    # --- beds ---

    def noise(self, gain_of_f, width=0.6):
        """Endless stereo noise with this spectrum, at an average level of 1. width 0 is mono, 1 is two separate sides."""
        shape = gain_of_f(np.maximum(self.freqs, 1.0))
        shape[0] = 0

        def one():
            phase = self.rng.uniform(0, TAU, len(shape))
            x = np.fft.irfft(shape * np.exp(1j * phase), self.n)
            return x / np.sqrt(np.mean(x ** 2))
        middle, left, right = one(), one(), one()
        a, b = np.sqrt(1 - width), np.sqrt(width)
        return np.stack([a * middle + b * left, a * middle + b * right], 1)

    def drift(self, slowest, fastest, low=0.0, high=1.0):
        """A value that wanders between low and high, with waves between these speeds (in Hz). Fits the loop."""
        spec = np.zeros(len(self.freqs), complex)
        pick = (self.freqs >= max(slowest, 0.5 / self.seconds)) & (self.freqs <= fastest)
        f = self.freqs[pick]
        spec[pick] = self.rng.normal(size=len(f)) * np.exp(1j * self.rng.uniform(0, TAU, len(f))) / np.sqrt(f)
        x = np.fft.irfft(spec, self.n)
        x = 0.5 + 0.5 * np.tanh(x / np.sqrt(np.mean(x ** 2)))
        return low + (high - low) * x

    def add(self, x, gain=1.0):
        self.out += gain * (x if x.ndim == 2 else np.stack([x, x], 1))

    # --- single sounds ---

    def times(self, count, jitter=0.35, first=None):
        """count moments spread over the circle, each moved a little, so they neither bunch up nor tick like a clock."""
        step = self.seconds / count
        offset = self.rng.uniform(0, step) if first is None else first
        return [(offset + step * (i + self.rng.uniform(-jitter, jitter))) % self.seconds for i in range(count)]

    def put(self, layer, at, x, gain=1.0, pan=0.0):
        """A mono sound at a moment, running over the end of the loop into its start. pan -1 left, 1 right."""
        i = (int(at * SR) + np.arange(len(x))) % self.n
        angle = (pan + 1) * np.pi / 4
        layer[i, 0] += gain * np.cos(angle) * x
        layer[i, 1] += gain * np.sin(angle) * x

    def layer(self):
        return np.zeros((self.n, 2))

    def far(self, x, seconds=1.5, wet=0.6, dark=2500, dry=1.0):
        """A layer heard in a space: its echo dies away over these seconds and loses its high tones."""
        m = min(int(seconds * 1.6 * SR), self.n)
        t = np.arange(m) / SR
        out = dry * x
        for c in range(2):
            ir = self.rng.standard_normal(m) * np.exp(-6.9 * t / seconds) * np.clip(t / 0.02, 0, 1)
            spec = np.fft.rfft(ir, self.n) / (1 + (self.freqs / dark) ** 2)
            ir_level = np.sqrt(np.mean(np.abs(spec) ** 2))
            out[:, c] += wet * np.fft.irfft(np.fft.rfft(x[:, c]) * spec / ir_level, self.n)
        return out

    def filter(self, x, gain_of_f):
        g = gain_of_f(np.maximum(self.freqs, 1.0))
        return np.stack([np.fft.irfft(np.fft.rfft(x[:, c]) * g, self.n) for c in range(2)], 1)


# --- shapes of spectra ----------------------------------------------------------------------

def band(lo, hi, order=2, tilt=0.0):
    """Passes lo to hi; tilt makes it fall towards the high end (1 = 3 dB an octave)."""
    return lambda f: (1 / np.sqrt(1 + (lo / f) ** (2 * order)) / np.sqrt(1 + (f / hi) ** (2 * order))
                      * np.maximum(f / lo, 0.3) ** (-0.5 * tilt))


def peak(f0, q):
    """One soft resonance."""
    return lambda f: 1 / np.sqrt(1 + (q * (f / f0 - f0 / f)) ** 2) ** 1.5


# --- small sounds ---------------------------------------------------------------------------

def secs(s):
    return np.arange(max(1, int(s * SR))) / SR


def bump(n, rise=0.25):
    """A smooth hill: up in the first part, down in the rest."""
    u = np.linspace(0, 1, n)
    return np.where(u < rise, 0.5 - 0.5 * np.cos(np.pi * u / rise), 0.5 + 0.5 * np.cos(np.pi * (u - rise) / (1 - rise)))


def filtered(x, g):
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(np.fft.rfft(x) * g(np.maximum(f, 1.0)), len(x))


def bubble(f0, r, rise=0.1):
    """A bubble rings at its size's pitch and glides up as it surfaces (the model of build_sfx.py)."""
    d = 0.043 * f0 + 0.0014 * f0 ** 1.5
    t = secs(min(7 / d, 0.4))
    return np.sin(TAU * np.cumsum(f0 * (1 + rise * d * t)) / SR) * np.exp(-d * t) * np.clip(t / 0.003, 0, 1)


def drip(r, f0):
    """A drop into a puddle: a small tick and a bubble that glides up."""
    body = bubble(f0, r, rise=0.28)
    second = bubble(f0 * r.uniform(1.25, 1.5), r, rise=0.3)
    x = np.zeros(int(0.5 * SR))
    x[:len(body)] += body
    at = int(r.uniform(0.07, 0.12) * SR)
    x[at:at + len(second)] += 0.35 * second
    return x


def glide(f0, f1, seconds, vibrato=0.0, rate=6.0, rise=0.25, breath=0.0, r=None):
    """A whistled note that slides from one pitch to another."""
    t = secs(seconds)
    u = t / seconds
    f = f0 * (f1 / f0) ** (0.5 - 0.5 * np.cos(np.pi * u)) * (1 + vibrato * np.sin(TAU * rate * t))
    x = np.sin(TAU * np.cumsum(f) / SR) * bump(len(t), rise)
    if breath and r is not None:
        x = x + breath * filtered(r.standard_normal(len(t)), peak(f0, 6)) * 4 * bump(len(t), rise)
    return x


def song(notes):
    """Notes after each other: (sound, pause after it)."""
    return np.concatenate([np.concatenate([x, np.zeros(int(gap * SR))]) for x, gap in notes])


# Birds, all kept between 1.8 and 3.4 kHz and soft at both ends of every note.
def bird_call(r):
    """Two slow whistles, the second lower."""
    f = r.uniform(2500, 2900)
    return song([(glide(f * 1.02, f, 0.34), 0.06), (glide(f * 0.84, f * 0.82, 0.42), 0)])


def bird_trill(r):
    f = r.uniform(2300, 2700)
    count = r.integers(7, 11)
    return song([((0.5 + 0.5 * np.sin(np.pi * (i + 0.5) / count)) * glide(f * 1.12, f * 0.94, 0.06), 0.028) for i in range(count)])


def bird_warble(r):
    """A few easy notes of one scale, like a robin far away."""
    base = r.uniform(1900, 2150)
    steps = r.choice([0, 2, 4, 7, 9], size=r.integers(4, 7))
    notes = []
    for s in steps:
        f = base * 2 ** (s / 12)
        notes.append((r.uniform(0.6, 1.0) * glide(f, f * 2 ** (r.choice([-3, -2, 0, 2, 3]) / 12), r.uniform(0.11, 0.24), 0.008, 11), r.uniform(0.03, 0.11)))
    return song(notes)


def dove(r):
    """A wood pigeon: low, round and slow."""
    f = r.uniform(440, 480)
    parts = [(0.28, 0.06, 0.8), (0.5, 0.05, 1.0), (0.4, 0.14, 0.9), (0.24, 0.06, 0.7), (0.26, 0, 0.7)]
    return song([(g * glide(f * 1.02, f * 0.97, s, 0.004, 7, 0.3, 0.04, r), gap) for s, gap, g in parts])


def owl(r):
    f = r.uniform(325, 350)
    parts = [(0.42, 0.75, 0.9), (0.16, 0.1, 0.5), (0.16, 0.1, 0.6), (0.85, 0, 1.0)]
    return song([(g * glide(f, f * 0.96, s, 0.012 if s > 0.5 else 0.004, 6.5, 0.2, 0.05, r), gap) for s, gap, g in parts])


def cricket(loop, layer, carrier, per_second, gain, pan, pulses=8):
    """A snowy tree cricket: a round, low chirp of eight short pulses, about twice a second, with long rests."""
    r = loop.rng
    t = secs(pulses * 0.021)
    chirp = np.sin(TAU * carrier * t) * np.sin(np.pi * (t / 0.021 % 1)) ** 2 * bump(len(t), 0.45)
    count = int(loop.seconds * per_second)
    awake = loop.drift(0.5 / loop.seconds, 0.05)
    for i in range(count):
        at = (i + r.uniform(-0.03, 0.03)) / per_second
        level = np.clip((awake[int(at * SR) % loop.n] - 0.35) / 0.3, 0, 1)
        if level > 0.02: loop.put(layer, at, chirp, gain * level * r.uniform(0.85, 1.0), pan)


def fire(loop, crackles, roar=1.0, lo=500, hi=3800, size=1.0):
    """A wood fire: a low flutter and soft, uneven crackles, now and then a small pop."""
    r = loop.rng
    flutter = loop.drift(2.0, 9.0, 0.45, 1.0) * loop.drift(0.05, 0.4, 0.6, 1.0)
    loop.add(loop.noise(band(80, 380, 1, 1.0), 0.35) * flutter[:, None], roar * 0.5)
    loop.add(loop.noise(band(400, 1800, 1, 1.0), 0.5) * (flutter ** 2)[:, None], roar * 0.12)
    ticks = loop.layer()
    busy = loop.drift(0.08, 0.7) ** 1.6
    for _ in range(int(loop.seconds * crackles)):
        at = r.uniform(0, loop.seconds)
        if r.uniform() > 0.15 + 0.85 * busy[int(at * SR) % loop.n]: continue
        f = np.exp(r.uniform(np.log(lo), np.log(hi)))
        tau = r.uniform(5, 14) / (np.pi * f)
        t = secs(min(7 * tau, 0.06))
        tick = np.sin(TAU * f * t + r.uniform(0, TAU)) * np.exp(-t / tau) * np.clip(t / 0.0006, 0, 1)
        loop.put(ticks, at, tick, min(0.25 + 0.3 * r.pareto(2.2), 2.2) * size, r.uniform(-0.45, 0.45))
    loop.add(loop.far(ticks, 0.35, 0.25, 3000), 1.5)


def breeze(loop, level=1.0, leaves=0.0, lo=140, hi=700):
    """Wind that comes and goes, with the leaves answering it a little stronger."""
    gust = 0.65 * loop.drift(0.5 / loop.seconds, 0.09) + 0.35 * loop.drift(0.1, 0.5)
    loop.add(loop.noise(band(lo, hi, 1, 1.3), 0.7) * (0.35 + 0.65 * gust)[:, None], level)
    if leaves:
        flutter = loop.drift(1.5, 6.0, 0.7, 1.0)
        loop.add(loop.noise(band(900, 3600, 1, 1.2), 0.85) * ((0.15 + 0.85 * gust ** 2) * flutter)[:, None], leaves)
    return gust


# --- the places -----------------------------------------------------------------------------

def forest(loop):
    breeze(loop, 0.5, 0.5, 180, 800)
    r, birds = loop.rng, loop.layer()
    singers = [bird_call, bird_warble, bird_trill, dove, bird_warble, bird_call, dove, bird_warble, bird_trill, bird_call]
    for at, sing in zip(loop.times(len(singers)), singers):
        loop.put(birds, at, sing(r), (0.5 if sing is dove else 0.42) * r.uniform(0.6, 1.0), r.uniform(-0.8, 0.8))
    loop.add(loop.far(birds, 1.1, 0.45, 2400, 0.6), 1.15)


def mine(loop):
    loop.add(loop.noise(band(38, 110, 2, 0.5), 0.3) * loop.drift(0.02, 0.2, 0.45, 1.0)[:, None], 0.3)
    loop.add(loop.noise(band(130, 480, 1, 1.5), 0.8) * loop.drift(0.02, 0.12, 0.5, 1.0)[:, None], 0.32)
    r, drops = loop.rng, loop.layer()
    for spot, (pitch, pan, gain, count) in enumerate([(900, -0.5, 0.9, 9), (1250, 0.55, 0.6, 7), (680, 0.15, 0.8, 5)]):
        for at in loop.times(count): loop.put(drops, at, drip(r, pitch * r.uniform(0.96, 1.04)), gain * r.uniform(0.6, 1.0), pan)
    # A few pebbles roll somewhere, twice in the loop.
    for at in loop.times(2):
        side = r.uniform(-0.7, 0.7)
        for k in range(r.integers(5, 9)):
            f = r.uniform(700, 1500)
            t = secs(0.03)
            loop.put(drops, at + k * r.uniform(0.05, 0.11), np.sin(TAU * f * t) * np.exp(-t / 0.005) * np.clip(t / 0.001, 0, 1), 0.28 * 0.88 ** k, side)
    loop.add(loop.far(drops, 2.4, 0.75, 1900, 0.8), 1.5)


def water(loop):
    r = loop.rng
    loop.add(loop.noise(band(180, 1300, 1, 1.2), 0.75) * loop.drift(0.03, 0.3, 0.6, 1.0)[:, None], 0.3)
    # Small waves reach the bank: a soft swell, longer on its way out than in.
    waves = loop.layer()
    for at in loop.times(int(loop.seconds / 3.4), 0.3):
        s = r.uniform(1.8, 2.9)
        wash = filtered(r.standard_normal(int(s * SR)), band(260, r.uniform(1000, 1700), 1, 1.0)) * bump(int(s * SR), 0.35) ** 1.5
        loop.put(waves, at, wash / np.sqrt(np.mean(wash ** 2)), r.uniform(0.5, 1.0), r.uniform(-0.7, 0.7))
        for _ in range(r.integers(3, 8)):
            loop.put(waves, at + s * r.uniform(0.2, 0.7), bubble(np.exp(r.uniform(np.log(380), np.log(1100))), r), r.uniform(0.6, 2.2), r.uniform(-0.6, 0.6))
    loop.add(waves, 0.26)
    # The stream trickles in further off.
    trickle = loop.layer()
    for _ in range(int(loop.seconds * 22)):
        loop.put(trickle, r.uniform(0, loop.seconds), bubble(np.exp(r.uniform(np.log(450), np.log(1500))), r, 0.15), min(0.1 + 0.15 * r.pareto(2.5), 0.9), r.uniform(0.1, 0.9))
    loop.add(loop.far(trickle, 0.6, 0.4, 2200, 0.7), 1.0)


def meadow(loop):
    breeze(loop, 0.5, 0.2, 160, 900)
    r, life = loop.rng, loop.layer()
    for carrier, speed, gain, pan in [(3050, 1.9, 0.20, -0.7), (2880, 1.75, 0.15, 0.75), (3200, 2.1, 0.09, 0.2)]:
        cricket(loop, life, carrier, speed, gain, pan)
    for at, sing in zip(loop.times(5), [bird_warble, dove, bird_trill, bird_warble, bird_call]):
        loop.put(life, at, sing(r), (0.4 if sing is dove else 0.3) * r.uniform(0.6, 1.0), r.uniform(-0.8, 0.8))
    loop.add(loop.far(life, 0.7, 0.35, 2500, 0.7), 1.3)


def forge(loop):
    # The bellows breathe: every breath makes the coals roar a little.
    breaths = round(loop.seconds / 6.5)
    t = np.arange(loop.n) / loop.n
    breath = (0.5 + 0.5 * np.sin(TAU * breaths * t + 1.2 * np.sin(TAU * 2 * t))) ** 2
    loop.add(loop.noise(band(60, 420, 2, 1.0), 0.4) * (0.4 + 0.6 * breath)[:, None] * loop.drift(1.5, 7, 0.75, 1.0)[:, None], 0.6)
    loop.add(loop.noise(band(350, 1500, 1, 1.3), 0.6) * (breath ** 1.5)[:, None], 0.16)
    fire(loop, 9, 0.35, 500, 3000, 0.75)
    # Iron ticks as it cools, now and then.
    r, ticks = loop.rng, loop.layer()
    for at in loop.times(7):
        f, s = r.uniform(1100, 1700), secs(0.5)
        loop.put(ticks, at, sum(a * np.sin(TAU * f * k * s) * np.exp(-s / d) for k, a, d in [(1, 1, 0.09), (2.32, 0.4, 0.05)]) * np.clip(s / 0.002, 0, 1), r.uniform(0.15, 0.3), r.uniform(-0.6, 0.6))
    loop.add(loop.far(ticks, 0.8, 0.5, 2200, 0.7), 1.0)


def kitchen(loop):
    r = loop.rng
    fire(loop, 6, 0.7, 500, 2800, 0.5)
    pot = loop.layer()
    heat = loop.drift(0.05, 0.5, 0.35, 1.0)
    for _ in range(int(loop.seconds * 16)):
        at = r.uniform(0, loop.seconds)
        if r.uniform() > heat[int(at * SR) % loop.n]: continue
        loop.put(pot, at, bubble(np.exp(r.uniform(np.log(170), np.log(620))), r, 0.12), min(0.25 + 0.2 * r.pareto(2.5), 1.0), r.uniform(-0.05, 0.4))
    loop.add(loop.far(pot, 0.35, 0.3, 1800), 1.3)
    loop.add(loop.noise(band(900, 2600, 1, 1.0), 0.4) * heat[:, None], 0.07)     # steam


def creak(r, f0):
    """Old wood takes the weight: slow catches and slips that make the beam sound."""
    s = r.uniform(0.35, 0.6)
    x, t = np.zeros(int((s + 0.3) * SR)), 0.0
    while t < s:
        x[int(t * SR)] += np.sin(np.pi * t / s) ** 1.5 * r.uniform(0.6, 1.0)
        t += 1 / (r.uniform(0.85, 1.15) * (34 + 30 * t / s))
    tt = secs(0.25)
    modes = sum(a * np.sin(TAU * f0 * k * tt) * np.exp(-tt * f0 * k / 9) for k, a in [(1, 1), (1.83, 0.7), (2.9, 0.5), (4.4, 0.25)])
    size = len(x) + len(modes)
    return np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(modes, size), size)[:len(x)]


def workshop(loop):
    r = loop.rng
    loop.add(loop.noise(band(90, 380, 1, 1.5), 0.5) * loop.drift(0.02, 0.15, 0.7, 1.0)[:, None], 0.3)       # the room
    fire(loop, 4, 0.45, 450, 2200, 0.45)                                                                   # a small stove
    wood = loop.layer()
    for at in loop.times(5): loop.put(wood, at, creak(r, r.uniform(210, 330)), r.uniform(0.2, 0.36), r.uniform(-0.7, 0.7))
    for at in loop.times(4):                                                                               # something is set down
        t, f = secs(0.2), r.uniform(190, 280)
        loop.put(wood, at, sum(a * np.sin(TAU * f * k * t) * np.exp(-t * f * k / 7) for k, a in [(1, 1), (2.1, 0.5), (3.7, 0.2)]) * np.clip(t / 0.002, 0, 1), r.uniform(0.35, 0.6), r.uniform(-0.7, 0.7))
    loop.add(loop.far(wood, 0.5, 0.45, 1500, 0.7), 0.8)
    outside = loop.layer()                                                                                 # birds behind the window
    for at, sing in zip(loop.times(5), [bird_warble, dove, bird_call, bird_warble, bird_trill]):
        loop.put(outside, at, sing(r), 0.6 if sing is dove else 0.5, 0.65)
    loop.add(loop.filter(loop.far(outside, 0.8, 0.6, 1300, 0.6), band(200, 1500, 1)), 1.1)


def camp(loop):
    fire(loop, 12, 0.9, 450, 3600, 1.0)
    breeze(loop, 0.28, 0.05, 120, 600)
    r, night = loop.rng, loop.layer()
    for carrier, speed, gain, pan in [(2780, 1.55, 0.20, -0.85), (2950, 1.7, 0.14, 0.85), (2650, 1.45, 0.10, 0.35)]:
        cricket(loop, night, carrier, speed, gain, pan)
    loop.add(loop.far(night, 0.8, 0.4, 2400, 0.6), 1.1)
    trees = loop.layer()
    for at, pan in zip(loop.times(2, 0.12), (-0.6, 0.5)): loop.put(trees, at, owl(r), 1.0, pan)
    loop.add(loop.far(trees, 2.0, 0.9, 900, 0.35), 0.24)


VOWELS = [(700, 1150), (500, 1700), (320, 2000), (480, 900), (340, 800), (600, 1400)]


def talker(loop, layer, pitch, gain, pan):
    """Someone across the square: the tune and rhythm of talking without any words."""
    r, at = loop.rng, 0.0
    start = r.uniform(0, loop.seconds)
    while at < loop.seconds - 4:
        syllables = r.integers(4, 12)
        tune = pitch * r.uniform(0.95, 1.1)
        for k in range(syllables):
            s = r.uniform(0.15, 0.27)
            t = secs(s * 1.5)
            f = tune * (1.08 - 0.16 * k / syllables) * (1 + 0.05 * np.sin(np.pi * t / t[-1]) * r.uniform(-1, 1))
            saw = 2 * ((np.cumsum(f) / SR) % 1) - 1
            a, b = VOWELS[r.integers(len(VOWELS))]
            x = filtered(saw, lambda q: peak(a, 5)(q) + 0.45 * peak(b, 7)(q)) * bump(len(t), 0.4)
            loop.put(layer, start + at, x, gain * r.uniform(0.5, 1.0), pan)
            at += s
        at += r.uniform(0.5, 3.5)


def bell(f0, seconds=7.0):
    """A church bell far away: the low tones of a bell, coming up softly."""
    t = secs(seconds)
    parts = [(0.5, 0.8, 4.0), (1.0, 1.0, 2.6), (1.2, 0.55, 2.0), (1.5, 0.3, 1.4), (2.0, 0.45, 1.2), (2.67, 0.12, 0.7)]
    x = sum(a * np.exp(-t / d) * (np.sin(TAU * f0 * k * t) + 0.6 * np.sin(TAU * f0 * k * 1.0017 * t + 1)) for k, a, d in parts)
    return x * np.clip(t / 0.03, 0, 1) ** 1.5 * np.clip((seconds - t) / 1.0, 0, 1)


def town(loop):
    r, square = loop.rng, loop.layer()
    for _ in range(9): talker(loop, square, r.uniform(95, 135), r.uniform(0.5, 1.0), r.uniform(-0.9, 0.9))
    for _ in range(7): talker(loop, square, r.uniform(170, 225), r.uniform(0.35, 0.8), r.uniform(-0.9, 0.9))
    people = loop.filter(loop.far(square, 1.1, 0.9, 1300, 0.35), band(140, 1100, 1))
    loop.add(people / np.sqrt(np.mean(people ** 2)), 0.6)
    breeze(loop, 0.4, 0.08, 140, 700)
    # Steps on the stones pass by now and then.
    steps = loop.layer()
    for at in loop.times(4):
        side, pace = r.choice([-1, 1]), r.uniform(0.5, 0.58)
        for k in range(12):
            t = secs(0.09)
            tap = filtered(r.standard_normal(len(t)), band(180, 900, 1)) * np.exp(-t / 0.014) * np.clip(t / 0.002, 0, 1)
            loop.put(steps, at + k * pace + r.uniform(-0.015, 0.015), tap, 1.6 * np.sin(np.pi * (k + 0.5) / 12), side * (0.8 - 1.6 * k / 11))
    loop.add(loop.far(steps, 0.5, 0.35, 1500, 0.8), 1.2)
    tower = loop.layer()
    for k in range(2): loop.put(tower, loop.seconds * 0.62 + 3.4 * k, bell(262), 0.8 - 0.15 * k, -0.35)
    loop.add(loop.far(tower, 2.5, 0.6, 1100, 0.5), 0.4)


def dungeon(loop):
    loop.add(loop.noise(band(40, 130, 2, 0.5), 0.3) * loop.drift(0.02, 0.15, 0.5, 1.0)[:, None], 0.4)
    # The wind finds its tones in the passages: soft bands, each swelling in its own time.
    for f, g in [(150, 0.8), (205, 0.7), (285, 0.5), (390, 0.3), (540, 0.16)]:
        loop.add(loop.noise(peak(f, 7), 0.8) * (loop.drift(0.5 / loop.seconds, 0.13) ** 2)[:, None], g)
    r, drops = loop.rng, loop.layer()
    for pitch, pan, gain, count in [(760, 0.5, 0.8, 6), (1020, -0.6, 0.5, 4)]:
        for at in loop.times(count): loop.put(drops, at, drip(r, pitch * r.uniform(0.96, 1.04)), gain * r.uniform(0.6, 1.0), pan)
    loop.add(loop.far(drops, 3.4, 0.95, 1500, 0.6), 1.1)


def clockcellar(loop):
    """Clocks of every size behind the walls: one great slow pendulum, smaller ones that never quite agree."""
    r = loop.rng
    loop.add(loop.noise(band(45, 160, 2, 0.5), 0.3) * loop.drift(0.02, 0.15, 0.6, 1.0)[:, None], 0.3)
    loop.add(loop.noise(band(140, 480, 1, 1.5), 0.7) * loop.drift(0.02, 0.12, 0.5, 1.0)[:, None], 0.2)

    def tick(f, decay, seconds):
        t = secs(seconds)
        return sum(a * np.sin(TAU * f * k * t) * np.exp(-t * k / decay) for k, a in [(1, 1), (2.3, 0.45), (4.1, 0.15)]) * np.clip(t / 0.002, 0, 1)
    clocks = loop.layer()
    # (swings in the loop, low tone, high tone, how long it rings, gain, side): whole numbers, so the beat has no seam either
    for swings, low, high, ring, gain, pan in [(54, 130, 165, 0.05, 1.0, -0.15), (131, 390, 450, 0.016, 0.16, 0.65), (173, 560, 640, 0.012, 0.09, -0.7), (227, 800, 860, 0.009, 0.05, 0.3)]:
        near = loop.drift(0.5 / loop.seconds, 0.06, 0.35, 1.0)
        for i in range(swings):
            at = loop.seconds * (i + 0.5) / swings
            loop.put(clocks, at, tick(high if i % 2 else low, ring, 0.25 if ring > 0.03 else 0.1), gain * near[int(at * SR) % loop.n] * r.uniform(0.92, 1.0), pan)
    for at in loop.times(4):                                   # a wheel is wound: a short run of soft clicks
        side, count = r.uniform(-0.7, 0.7), r.integers(9, 15)
        for k in range(count): loop.put(clocks, at + k * 0.075, tick(r.uniform(500, 560), 0.01, 0.08), 0.18 * np.sin(np.pi * (k + 0.5) / count), side)
    loop.add(loop.far(clocks, 1.4, 0.5, 1700, 0.7), 1.1)
    chimes = loop.layer()                                      # an old clock strikes three, rooms away
    for k in range(3): loop.put(chimes, loop.seconds * 0.4 + 2.2 * k, bell(392, 5.0), 0.7 - 0.08 * k, 0.45)
    loop.add(loop.far(chimes, 2.6, 0.8, 1200, 0.35), 0.3)


def frostcrypt(loop):
    """Still, frozen air: a thin wind, ice that settles, and now and then a glassy drop."""
    loop.add(loop.noise(band(40, 120, 2, 0.5), 0.3) * loop.drift(0.02, 0.12, 0.5, 1.0)[:, None], 0.28)
    for f, g in [(230, 0.6), (345, 0.55), (520, 0.4), (780, 0.24), (1170, 0.12)]:
        loop.add(loop.noise(peak(f, 9), 0.85) * (loop.drift(0.5 / loop.seconds, 0.12) ** 2)[:, None], g)
    loop.add(loop.noise(band(1500, 3800, 1, 1.0), 0.9) * (loop.drift(0.03, 0.25) ** 2)[:, None], 0.05)        # snow blown over stone
    r, ice = loop.rng, loop.layer()
    for at in loop.times(6):                                   # the ice settles: a low creak that slides down
        s = r.uniform(0.5, 0.9)
        x = glide(r.uniform(330, 420), r.uniform(170, 220), s, 0.03, r.uniform(17, 24), 0.15, 0.15, r)
        loop.put(ice, at, x, r.uniform(0.25, 0.45), r.uniform(-0.8, 0.8))
    for at in loop.times(9):                                   # a drop on ice rings like a small glass
        f, t = r.choice([1175, 1318, 1568, 1760]) * r.uniform(0.995, 1.005), secs(1.2)
        x = (np.sin(TAU * f * t) * np.exp(-t / 0.22) + 0.3 * np.sin(TAU * f * 2.4 * t) * np.exp(-t / 0.07)) * np.clip(t / 0.004, 0, 1)
        loop.put(ice, at, x, r.uniform(0.12, 0.26), r.uniform(-0.8, 0.8))
    loop.add(loop.far(ice, 3.6, 0.9, 2000, 0.55), 1.1)


def suntemple(loop):
    """Under the desert: warm stone that hums, sand running somewhere, torches, a bronze bowl far inside."""
    r = loop.rng
    t = np.arange(loop.n) / SR
    for note, g in [(73.4, 0.34), (110.0, 0.26), (146.8, 0.16), (220.0, 0.06)]:
        f = round(note * loop.seconds) / loop.seconds            # whole swings in the loop
        swell = loop.drift(0.5 / loop.seconds, 0.08, 0.25, 1.0)
        hum = np.stack([np.sin(TAU * f * t), np.sin(TAU * (f + round(0.22 * loop.seconds) / loop.seconds) * t + 1)], 1)
        loop.add(hum * swell[:, None], g)
    loop.add(loop.noise(band(60, 340, 1, 1.2), 0.6) * loop.drift(0.02, 0.2, 0.4, 1.0)[:, None], 0.34)
    fire(loop, 4, 0.3, 450, 2400, 0.4)
    sand = loop.layer()
    for at in loop.times(8):
        s = r.uniform(2.0, 4.5)
        x = filtered(r.standard_normal(int(s * SR)), band(1300, 3600, 1, 1.0)) * bump(int(s * SR), 0.2) ** 1.3 * (0.7 + 0.3 * np.sin(TAU * 13 * secs(s)[:int(s * SR)]))
        loop.put(sand, at, x / np.sqrt(np.mean(x ** 2)), r.uniform(0.05, 0.11), r.uniform(-0.8, 0.8))
    loop.add(loop.far(sand, 0.8, 0.35, 2600, 0.8), 1.0)
    bowls = loop.layer()
    for at, note in zip(loop.times(4, 0.2), (293.7, 220.0, 329.6, 220.0)):
        s = secs(6.0)
        x = sum(a * np.sin(TAU * note * k * s + 0.4 * np.sin(TAU * 0.9 * s)) * np.exp(-s / d) for k, a, d in [(1, 1, 2.2), (2.71, 0.25, 1.0), (5.2, 0.05, 0.4)])
        loop.put(bowls, at, x * np.clip(s / 0.08, 0, 1) * np.clip((6 - s) / 1.0, 0, 1), r.uniform(0.5, 0.8), r.uniform(-0.6, 0.6))
    loop.add(loop.far(bowls, 3.2, 0.8, 1300, 0.4), 0.26)


# place: how it is made, how long (longer where single sounds would be recognised), loudness beside the others
PLACES = {
    "forest": (forest, 110, 0), "mine": (mine, 80, 0), "water": (water, 75, 0), "meadow": (meadow, 90, 0),
    "forge": (forge, 65, 0), "kitchen": (kitchen, 65, 0), "workshop": (workshop, 80, -1), "camp": (camp, 100, -1),
    "town": (town, 110, -1), "dungeon": (dungeon, 90, 0),
    "clockcellar": (clockcellar, 95, -1), "frostcrypt": (frostcrypt, 90, 0), "suntemple": (suntemple, 95, 0),
}


# --- finishing ------------------------------------------------------------------------------

def loudness(x, sr=SR):
    """Average loudness in LUFS, close enough to the standard (its two filters drawn as curves)."""
    f = np.maximum(np.fft.rfftfreq(len(x), 1 / sr), 1.0)
    weight = 1 / np.sqrt(1 + (60 / f) ** 4) * (1 + 0.58 / (1 + (1500 / f) ** 4))
    return -0.691 + 10 * np.log10(sum(np.mean(np.fft.irfft(np.fft.rfft(x[:, c]) * weight, len(x)) ** 2) for c in range(2)) + 1e-12)


def finish(loop, trim):
    x = loop.filter(loop.out, lambda f: 1 / np.sqrt(1 + (40 / f) ** 4) / np.sqrt(1 + (f / 9000) ** 6))
    for turn in range(2):      # the limit takes a little away, so level twice
        x = x * 10 ** ((LUFS + trim - loudness(x)) / 20)
        soft = PEAK * 0.6
        over = np.abs(x) > soft
        if turn == 1: print(f"  loudest before the limit {np.abs(x).max():.2f}, limited {100 * np.mean(over):.3f}% of the time")
        x = np.where(over, np.sign(x) * (soft + (PEAK - soft) * np.tanh((np.abs(x) - soft) / (PEAK - soft))), x)
    return x.astype(np.float32)


def write(path, x, sr=SR, quality=QUALITY):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    channels = 1 if x.ndim == 1 else x.shape[1]
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(sr), "-ac", str(channels), "-i", "-", "-map_metadata", "-1",
                    "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", str(quality), path],
                   input=x.astype("<f4").tobytes(), check=True)


def build(places=None, folder=OUT_DIR):
    for place in places or PLACES:
        make, seconds, trim = PLACES[place]
        loop = Loop(seconds, sum(map(ord, place)))
        make(loop)
        x = finish(loop, trim)
        path = os.path.join(folder, place + ".ogg")
        write(path, x)
        print(f"{place}: {seconds} s, {loudness(x):.1f} LUFS, peak {20 * np.log10(np.abs(x).max()):.1f} dB, {os.path.getsize(path) // 1024} KB")


if __name__ == "__main__":
    args = sys.argv[1:]
    out = OUT_DIR
    if "--out" in args:
        i = args.index("--out")
        out = args[i + 1]
        del args[i:i + 2]
    build(args or None, out)
