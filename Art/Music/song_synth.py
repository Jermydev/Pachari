"""Instruments and mixing desk for build_new_songs.py. Everything is made here from sines and very short bits of
noise: no samples, nothing downloaded. Needs numpy, and ffmpeg for writing the OGG."""
import os, subprocess, wave
import numpy as np

SR = 44100
rng = np.random.default_rng(1)
NAMES = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def reseed(n):
    global rng
    rng = np.random.default_rng(n); _cache.clear()


def midi(name):
    n, rest = NAMES[name[0]], name[1:]
    while rest[0] in "#b": n += 1 if rest[0] == "#" else -1; rest = rest[1:]
    return 12 * (int(rest) + 1) + n


def hz(m): return 440.0 * 2 ** ((m - 69) / 12)


def good(n):
    """The next length that is quick for the Fourier transform."""
    best = 1 << int(np.ceil(np.log2(max(n, 2))))
    for a in (1, 3, 5, 9, 15):
        k = a
        while k < n: k *= 2
        best = min(best, k)
    return best


def filt(x, gain):
    """Runs x through any gain curve given as a function of the frequency."""
    n = good(len(x) + 2048); f = np.fft.rfftfreq(n, 1 / SR)
    return np.fft.irfft(np.fft.rfft(x, n, axis=0) * (gain(f) if x.ndim == 1 else gain(f)[:, None]), n, axis=0)[:len(x)]


def lowcut(f, c, o=2): return 1 / np.sqrt(1 + (c / np.maximum(f, 1e-3)) ** (2 * o))
def highcut(f, c, o=2): return 1 / np.sqrt(1 + (f / c) ** (2 * o))
def bell_eq(f, c, db, width): return 10 ** (db / 20 * np.exp(-(np.log2(np.maximum(f, 1) / c) / width) ** 2))


def noise(length, lo, hi):
    n = int(length * SR)
    y = filt(rng.normal(size=n), lambda f: lowcut(f, lo, 3) * highcut(f, hi, 3))
    return y / (np.sqrt((y ** 2).mean()) + 1e-9)


def partials(f0, length, parts, release_at=None, release=0.12):
    """Sum of ringing sines. parts: (frequency ratio, strength, seconds to fall to a third)."""
    n = int(length * SR); y = np.zeros(n)
    t = np.arange(n) / SR
    for ratio, amp, tau in parts:
        f = f0 * ratio
        if f > 13000 or amp < 1e-4: continue
        k = min(n, int(tau * 7.5 * SR))
        y[:k] += amp * np.exp(-t[:k] / tau) * np.sin(2 * np.pi * f * t[:k])
    if release_at is not None and release_at < length:
        y *= np.exp(-np.maximum(0, t - release_at) / release)
    fade = min(n, int(0.03 * SR)); y[n - fade:] *= np.linspace(1, 0, fade)
    a = min(n, int(0.0012 * SR)); y[:a] *= np.linspace(0, 1, a)
    return y


_cache = {}


def kept(fn):
    """Four takes of each note and strength, used in turn: quick to build, and never the same note twice running."""
    turn = {}
    def make(m, d, v=0.7):
        step = max(0.1, round(d * 5) / 5); key = (fn.__name__, m, step, round(v * 8))
        i = turn[key] = turn.get(key, -1) + 1; key += (i % 4,)
        if key not in _cache: _cache[key] = fn(m, step, round(v * 8) / 8).astype(np.float32)
        return _cache[key]
    make.__name__ = fn.__name__
    return make


def norm(y): return y / (np.abs(y).max() + 1e-9)


def string(m, d, v, place, ring, bright, stiff, body=0.0, knock=0.0, release=0.10, count=30):
    """A plucked or struck string. place: where along it, ring: seconds, bright: where the overtones thin out (Hz)."""
    f = hz(m); p = place * rng.uniform(0.93, 1.07); fc = bright * (0.55 + 0.75 * v)
    ring *= (262 / f) ** 0.45; parts = []
    for k in range(1, count + 1):
        fk = f * k * np.sqrt(1 + stiff * k * k)
        if fk > 11000: break
        a = abs(np.sin(np.pi * k * p)) / k ** 1.05 * np.exp(-fk / fc)
        a *= 1 + body * (np.exp(-((np.log2(fk / 520)) / 0.45) ** 2) - 0.5 * np.exp(-((np.log2(fk / 240)) / 0.5) ** 2))
        tau = ring / (1 + 0.10 * k + (fk / 3800) ** 1.4)
        parts += [(fk / f, a * 0.62, tau * 0.55), (fk / f * (1 + rng.uniform(1, 4) * 1e-4), a * 0.38, tau * 1.5)]
    y = norm(partials(f * 2 ** (rng.normal() * 1.6 / 1200), min(d + 5 * release, 5.5), parts, d, release))
    if knock:
        k = int(0.03 * SR); y[:k] += knock * noise(0.03, 500, 3000)[:k] * np.exp(-np.arange(k) / SR / 0.006) * 0.25
    return y * (0.35 + 0.65 * v)


@kept
def nylon(m, d, v): return string(m, d, v, 0.21, 1.25, 1900, 4e-5, 0.5, 0.25)
@kept
def steel(m, d, v): return string(m, d, v, 0.16, 1.7, 3000, 6e-5, 0.6, 0.2, 0.14)
@kept
def uke(m, d, v): return string(m, d, v, 0.23, 0.42, 2300, 5e-5, 0.4, 0.3, 0.06)
@kept
def harp(m, d, v): return string(m, d + 0.8, v, 0.30, 1.5, 2400, 2e-5, 0.1, 0.05, 0.3)
@kept
def dulcimer(m, d, v):
    """Two strings a hair apart, struck with a small hammer."""
    a, b = (string(m + c, d + 0.5, v, 0.12, 1.0, 3300, 7e-5, 0.4, 0.2, 0.22) for c in (-0.02, 0.022))
    return 0.55 * a + 0.5 * b


@kept
def jazz(m, d, v):
    """A mellow electric guitar with the tone turned down a little."""
    y = string(m, d, v, 0.27, 1.5, 1500, 3e-5, 0.35, 0.1, 0.09)
    return np.tanh(y * 1.15) / 1.05


@kept
def felt(m, d, v):
    """A piano with felt between hammers and strings."""
    f = hz(m); fc = 650 + 1050 * v; parts = []
    ring = 2.2 * (262 / f) ** 0.55
    for k in range(1, 16):
        fk = f * k * np.sqrt(1 + 3.5e-4 * k * k)
        if fk > 8000: break
        a = np.exp(-fk / fc) / k ** 0.45 * (0.35 + abs(np.sin(np.pi * k * 0.122)) * 1.4)
        tau = ring / (1 + 0.16 * k)
        for c, share, long in ((0, .5, .42), (rng.uniform(.2, .5), .3, 1.0), (-rng.uniform(.2, .5), .2, 1.6)):
            parts.append((fk / f * 2 ** (c / 1200), a * share, tau * long))
    y = norm(partials(f, min(d + 0.6, 5.5), parts, d, 0.12))
    a = int(0.005 * SR); y[:a] *= np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    k = int(0.04 * SR); y[:k] += 0.05 * noise(0.04, 250, 1200)[:k] * np.exp(-np.arange(k) / SR / 0.009)
    return y * (0.35 + 0.65 * v)


@kept
def rhodes(m, d, v):
    """Electric piano: a tine in front of a pickup. Struck harder, it barks a little; struck softly, it is nearly pure."""
    n = int(min(d + 0.5, 5) * SR); t = np.arange(n) / SR; f = hz(m) * 2 ** (rng.normal() * 1.5 / 1200)
    swing = np.exp(-t / (1.5 * (262 / f) ** 0.4)) * (0.32 + 0.55 * v)
    x = swing * np.sin(2 * np.pi * f * t)
    y = 1 / (1 + ((x + 0.24) / 0.62) ** 2); y -= y[-1]            # the bell-shaped field of the pickup, off centre
    y = -np.diff(y, prepend=y[0]) * SR / (2 * np.pi * f)          # it hears how fast the field changes
    y = y / (np.abs(y).max() + 1e-9)
    y += (0.03 + 0.10 * v) * np.exp(-t / 0.16) * np.sin(2 * np.pi * min(f * 7.1, 5200) * t)
    y = filt(y, lambda q: highcut(q, 4200, 1))
    y *= np.exp(-np.maximum(0, t - d) / 0.09); a = int(0.003 * SR); y[:a] *= np.linspace(0, 1, a)
    y[-600:] *= np.linspace(1, 0, 600)
    return norm(y) * (0.35 + 0.65 * v)


def bars(m, d, v, modes, attack=0.0015, release=0.25, length=4.0):
    f = hz(m) * 2 ** (rng.normal() * 1.2 / 1200)
    parts = [(r * (1 + rng.normal() * 2e-4), a * (v ** 0.8 if i else 1) * rng.uniform(.88, 1.1), tau) for i, (r, a, tau) in enumerate(modes)]
    y = norm(partials(f, min(d + 4 * release, length), parts, d, release))
    k = max(1, int(attack * SR)); y[:k] *= np.linspace(0, 1, k)
    return y * (0.35 + 0.65 * v)


@kept
def vibes(m, d, v):
    s = (440 / hz(m)) ** 0.4
    y = bars(m, d + 0.3, v, [(1, 1, 1.9 * s), (4, .16, .55 * s), (9.9, .035, .09)], 0.002, 0.22, 5)
    t = np.arange(len(y)) / SR
    return y * (1 - 0.13 * (0.5 + 0.5 * np.sin(2 * np.pi * 4.3 * t + rng.uniform(0, 6.28))))
@kept
def marimba(m, d, v): return bars(m, 1.2, v, [(1, 1, .28 * (330 / hz(m)) ** .5), (3.95, .20, .07), (9.2, .05, .025)], 0.0015, 0.2, 1.6)
@kept
def kalimba(m, d, v):
    s = (523 / hz(m)) ** 0.35
    y = bars(m, 2.2, v, [(1, 1, .75 * s), (2.0, .10, .35 * s), (5.4, .13, .07), (3.0, .05, .22)], 0.0012, 0.3, 2.6)
    k = int(0.02 * SR); y[:k] += 0.08 * noise(0.02, 700, 2600)[:k] * np.exp(-np.arange(k) / SR / 0.004)
    return y
@kept
def musicbox(m, d, v):
    s = (1046 / hz(m)) ** 0.4
    return bars(m, 2.4, v * .8, [(1, 1, .85 * s), (2.0, .20, .5 * s), (3.0, .10, .25 * s), (5.2, .05, .05)], 0.001, 0.4, 3)
@kept
def glock(m, d, v): return bars(m, 1.6, v * .7, [(1, 1, .6), (2.76, .12, .12), (5.4, .03, .04)], 0.0015, 0.3, 2.0)
@kept
def handpan(m, d, v):
    s = (262 / hz(m)) ** 0.4
    return bars(m, 2.0, v, [(1, 1, .8 * s), (2.0, .42, .6 * s), (3.0, .22, .4 * s), (5.1, .04, .06)], 0.003, 0.3, 2.6)


@kept
def bass(m, d, v):
    """Short, round and quiet: almost a sine, with just enough second and third overtone for small speakers."""
    f = hz(m); tau = 0.42 * (55 / f) ** 0.3
    y = partials(f, min(d, 0.9) + 0.25, [(1, 1, tau), (2, .26, tau * .6), (3, .09, tau * .3), (4, .03, .06)], min(d, 0.9), 0.08)
    a = int(0.006 * SR); y[:a] *= np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    return norm(y) * (0.4 + 0.6 * v)


# --- wind: a whole phrase in one breath ----------------------------------------------------------
WIND = {  # overtones, vibrato (rate, cents), glide seconds, breath at the start of a note, softness of the start
    "flute": ([1, .34, .13, .045, .02], (4.9, 15), .022, .11, .045),
    "ocarina": ([1, .07, .10, .012], (5.3, 11), .030, .07, .030),
    "clarinet": ([1, .035, .42, .05, .20, .04, .09, .02, .04], (4.6, 6), .018, .03, .040),
}


def wind(kind, notes, spb):
    """notes: (beat, beats, midi, strength), in one breath."""
    over, (rate, cents), glide, breath, soft = WIND[kind]
    t0 = notes[0][0]; end = notes[-1][0] + notes[-1][1]
    n = int(((end - t0) * spb + 0.35) * SR); t = np.arange(n) / SR
    pitch = np.full(n, float(notes[0][2])); amp = np.zeros(n); vib = np.zeros(n); chiff = np.zeros(n)
    for i, (b, d, m, v) in enumerate(notes):
        s = int((b - t0) * spb * SR); e = min(n, int((b - t0 + d) * spb * SR)); last = i == len(notes) - 1
        pitch[s:] = m; q = np.arange(e - s) / SR; held = d * spb
        amp[s:e] = v * (1 - 0.14 * np.clip(q / max(held, .2), 0, 1)) * (1 + 0.10 * np.sin(np.pi * np.clip(q / max(held, .3), 0, 1)))
        gap = int(min(0.028, held * .15) * SR) if not last else 0
        if gap: amp[e - gap:e] *= 0.35
        vib[s:e] = np.clip((q - 0.22) / 0.35, 0, 1) if held > 0.4 else 0
        k = min(n - s, int(0.05 * SR)); chiff[s:s + k] += v * np.exp(-np.arange(k) / SR / 0.013)
    def smooth(x, sec):
        k = max(3, int(sec * SR)); w = np.hanning(k + 2)[1:-1]; w /= w.sum()
        p = np.concatenate([np.full(k, x[0]), x, np.full(k, x[-1])]); L = good(len(p) + k)
        return np.fft.irfft(np.fft.rfft(p, L) * np.fft.rfft(w, L), L)[k + (k - 1) // 2:][:len(x)]
    pitch = smooth(pitch, glide * 2)
    amp = np.concatenate([np.zeros(int(.03 * SR)), amp])[:n]; amp = np.maximum(smooth(amp, soft * 1.6), 0)
    edge = int(0.02 * SR); amp[:edge] *= np.linspace(0, 1, edge); amp[-edge:] *= np.linspace(1, 0, edge)
    vib = smooth(vib, 0.1); slow = np.sin(2 * np.pi * 0.7 * t + rng.uniform(0, 6))
    wob = vib * cents * np.sin(2 * np.pi * np.cumsum(rate * (1 + .05 * slow)) / SR) + 2 * slow
    ph = 2 * np.pi * np.cumsum(hz(pitch + wob / 100)) / SR
    y = np.zeros(n); top = hz(pitch.max())
    for k, a in enumerate(over, 1):
        if top * k < 9000: y += a * amp ** (1 + 0.42 * (k - 1)) * np.sin(k * ph)
    y *= 1 + 0.05 * vib * np.sin(2 * np.pi * rate * t + 1)
    c = noise(n / SR + .01, 1300, 4200)[:n] * smooth(chiff, .004)
    return y + breath * c


# --- drums: soft, short ---------------------------------------------------------------------------
def _env(n, a, tau):
    t = np.arange(n) / SR
    return np.minimum(1, t / a) * np.exp(-np.maximum(0, t - a) / tau)


def _take(name):
    N = lambda s: int(s * SR); r = lambda s=.06: rng.uniform(1 - s, 1 + s)
    if name == "kick":
        n = N(.36); t = np.arange(n) / SR; p = 2 * np.pi * np.cumsum(54 * r(.02) * (1 + 1.5 * np.exp(-t / .016))) / SR
        y = np.sin(p) * _env(n, .002, .085) + .05 * noise(.36, 900, 2600)[:n] * _env(n, .001, .004)
    elif name == "snare":      # a brush tapped on the drum
        n = N(.3); t = np.arange(n) / SR
        grain = 1 + .5 * np.interp(t, np.arange(0, .31, .006), rng.uniform(-1, 1, 52))
        y = .42 * noise(.3, 900, 4300)[:n] * _env(n, .007, .042 * r()) * grain + .30 * np.sin(2 * np.pi * 205 * r(.02) * t) * _env(n, .002, .032)
    elif name == "brush":      # a short stroke across it
        n = N(.26); y = .4 * noise(.26, 1800, 6200)[:n] * np.sin(np.pi * np.clip(np.arange(n) / N(.17 * r()), 0, 1)) ** 2
    elif name == "rim":
        y = partials(1, .12, [(430 * r(.02), .5, .02), (1010 * r(.02), .8, .014), (1730, .5, .009), (2900, .2, .005)])
    elif name == "hat":
        n = N(.09); y = .26 * noise(.09, 4600, 8000)[:n] * _env(n, .004, .013 * r(.15))
    elif name == "shaker":
        n = N(.13); y = .3 * noise(.13, 3200, 6800)[:n] * np.sin(np.pi * np.clip(np.arange(n) / N(.065 * r()), 0, 1)) ** 2
    elif name == "wood":
        y = partials(1, .14, [(690 * r(.015), 1, .022), (1560, .35, .012), (2600, .12, .006)])
    elif name == "snap":
        n = N(.12); y = .4 * noise(.12, 1500, 3400)[:n] * _env(n, .001, .012) + .1 * noise(.12, 900, 2500)[:n] * _env(n, .02, .02)
    elif name == "frame":      # a hand drum, played softly
        n = N(.4); t = np.arange(n) / SR; p = 2 * np.pi * np.cumsum(88 * r(.02) * (1 + .35 * np.exp(-t / .02))) / SR
        y = np.sin(p) * _env(n, .003, .09) + .12 * np.sin(2.3 * p) * _env(n, .002, .03) + .05 * noise(.4, 500, 1800)[:n] * _env(n, .001, .01)
    elif name == "tap":
        n = N(.14); t = np.arange(n) / SR
        y = .7 * np.sin(2 * np.pi * 330 * r(.03) * t) * _env(n, .0015, .022) + .10 * noise(.14, 900, 3200)[:n] * _env(n, .001, .008)
    y = np.asarray(y); k = min(len(y), 300); y[-k:] *= np.linspace(1, 0, k)
    return y


_n = {}


def hit(name):
    _n[name] = _n.get(name, 0) + 1; key = ("drum", name, _n[name] % 6)
    if key not in _cache: _cache[key] = _take(name)
    return _cache[key]


# --- the desk --------------------------------------------------------------------------------------
def kweight(f):
    """Loudness curve of the ear (as in the broadcast norm), as a plain gain curve."""
    s = 1j * np.maximum(f, 1e-3)
    hp = (s / 38.1) ** 2 / ((s / 38.1) ** 2 + 2 * (s / 38.1) + 1)
    return np.abs(hp) * np.sqrt((1 + (f / 1500) ** 4 * 1.585) / (1 + (f / 1500) ** 4))


def loudness(x):
    """Loudness of the parts where it plays, in dB (400 ms blocks, silent ones left out)."""
    y = filt(x.astype(np.float64), kweight); c = np.concatenate([[0], np.cumsum((y ** 2).sum(1))]); w, h = int(.4 * SR), int(.1 * SR)
    p = (c[w::h] - c[:-w:h][:len(c[w::h])]) / w
    p = p[p > 1e-7]
    if not len(p): return -99.
    p = p[p > p.mean() * 0.1]
    return -0.691 + 10 * np.log10(p.mean())


class Song:
    """Notes go to tracks, by beat. Each track is set to its loudness (against the lead) at the end."""

    def __init__(self, bpm, beats, swing=0.5, pair=1.0, room=0.9, wet=-13, human=0.007, tail=4.0):
        self.spb, self.swing, self.pair, self.room, self.wetdb, self.human = 60 / bpm, swing, pair, room, wet, human
        self.n = int((beats * self.spb + tail) * SR); self.tracks = {}; self.set = {}; self.marks = []

    def warp(self, b):
        """Swing: the second half of each pair comes a little late."""
        k, r = np.floor(b / self.pair), (b / self.pair) % 1
        r = r / 0.5 * self.swing if r < 0.5 else self.swing + (r - 0.5) / 0.5 * (1 - self.swing)
        return (k + r) * self.pair

    def track(self, name, db, pan=0.0, wet=0.0, low=None, high=None, width=0.0):
        """db: loudness against the lead (0). wet: dB more or less into the room. low, high: cuts in Hz."""
        self.set[name] = (db, pan, wet, low, high, width); self.tracks[name] = np.zeros((self.n, 2), np.float32)

    def put(self, name, sound, beat, v=1.0, pan=0.0, late=0.0, loose=1.0, straight=False):
        at = .07 + (beat if straight else self.warp(beat)) * self.spb + late + float(np.clip(rng.normal(), -2, 2)) * self.human * loose
        s = max(0, int(at * SR)); sound = sound[:self.n - s]; p = np.clip(self.set[name][1] + pan, -1, 1)
        a = (p + 1) * np.pi / 4; buf = self.tracks[name][s:s + len(sound)]
        buf[:, 0] += sound * (v * np.cos(a) * 1.414); buf[:, 1] += sound * (v * np.sin(a) * 1.414)

    def note(self, name, inst, m, beat, beats, v=0.7, pan=0.0, late=0.0):
        v = float(np.clip(v * rng.uniform(.90, 1.08), .1, 1)); self.put(name, inst(m, beats * self.spb, v), beat, 1, pan, late)

    def drum(self, name, kind, beat, v=0.7, pan=0.0, late=0.0):
        self.put(name, hit(kind), beat, v * rng.uniform(.82, 1.08), pan, late, .7)

    def tune(self, name, inst, notes, beat, v=0.75, move=0, legato=1.0, late=0.0, pan=0.0):
        """Plays a written line; long and high notes a little stronger, as one would."""
        if isinstance(inst, str): return self.breath(name, inst, notes, beat, v, move)
        for m, b, d in notes:
            s = v * (0.90 + 0.10 * (b % 1 == 0) + 0.05 * min(d, 2)) * (1 + 0.006 * (m - 74))
            self.note(name, inst, m + move, beat + b, d * legato, s, pan, late)

    def breath(self, name, kind, notes, beat, v, move):
        group = []
        def out():
            if not group: return
            start = group[0][0]; self.put(name, wind(kind, [(w, max(.12, d), m, a) for w, d, m, a in group], self.spb).astype(np.float32), start, 1, straight=True); group.clear()
        for i, (m, b, d) in enumerate(notes):
            w = self.warp(beat + b); e = self.warp(beat + b + d)
            if group and w - (group[-1][0] + group[-1][1]) > 0.02: out()
            if len(group) >= 4 and group[-1][1] >= 1.4 or len(group) > 11:   # a breath after a long note
                g = group[-1]; group[-1] = (g[0], g[1] - min(.22, g[1] * .2), g[2], g[3]); out()
            group.append((w, e - w, m + move, v * rng.uniform(.92, 1.06) * (1 + 0.004 * (m - 74))))
        out()

    def mix(self, lead_first=True):
        out = np.zeros((self.n, 2)); send = np.zeros((self.n, 2)); self.levels = {}
        self.stems = {}
        for name, (db, pan, wet, low, high, width) in self.set.items():
            x = self.tracks[name].astype(np.float64); own = loudness(x)
            if own < -90: continue
            if low or high: x = filt(x, lambda f: (lowcut(f, low, 2) if low else 1) * (highcut(f, high, 1) if high else 1) * np.ones_like(f))
            x *= 10 ** ((db - 20 - loudness(x)) / 20)
            if width: x = widen(x, width)
            self.stems[name] = x.astype(np.float32); out += x; send += x * 10 ** (wet / 20)
        send = filt(send, lambda f: lowcut(f, 420, 2) * highcut(f, 5200, 1))
        n = int(self.room * 1.3 * SR); t = np.arange(n) / SR; pre = int(.014 * SR); L = good(self.n + n)
        ir = np.zeros((n, 2)); rr = np.random.default_rng(5)
        for c in (0, 1):
            z = rr.normal(size=n); dull = filt(z, lambda f: highcut(f, 2200, 1))
            ir[pre:, c] = (.6 * z * np.exp(-t * 6.9 / (self.room * .6)) + dull * np.exp(-t * 6.9 / self.room))[:n - pre]
            for d in (.017, .029, .041, .053): ir[int((d + .003 * c) * SR), c] += rr.choice((-1, 1)) * 6 * (1 - d * 9)
            ir[:, c] /= np.sqrt((ir[:, c] ** 2).sum())
            out[:, c] += np.fft.irfft(np.fft.rfft(send[:, c], L) * np.fft.rfft(ir[:, c], L), L)[:self.n] * 10 ** (self.wetdb / 20)
        return out


def widen(x, amount):
    """Spreads an instrument to the sides. What is added cancels out in mono, so nothing gets lost on a phone."""
    r = np.random.default_rng(9); n = int(.024 * SR); v = np.zeros(n)
    for k in range(18): v[int((k + r.uniform()) / 18 * n)] = r.choice((-1, 1)) * np.exp(-k / 9)
    v /= np.sqrt((v ** 2).sum()); L = good(len(x) + n)
    side = np.fft.irfft(np.fft.rfft(x.mean(1), L) * np.fft.rfft(v, L), L)[:len(x)]
    side = filt(side, lambda f: lowcut(f, 320, 2)) * amount
    return x + np.stack([side, -side], 1)


def limiter(x, top):
    """Turns loud moments down gently, looking 5 ms ahead."""
    p = np.abs(x).max(1); k = int(.005 * SR); need = np.minimum(1, top / np.maximum(p, 1e-9))
    pad = np.pad(need, (k, k), constant_values=1)
    m = pad.copy(); w = 1                                              # running minimum by doubling
    while w < 2 * k:
        s = min(w, 2 * k - w); m[:-s] = np.minimum(m[:-s], m[s:]); w += s
    m = m[:len(x)]
    r = np.exp(-1 / (.12 * SR)); B = 64; q = len(m) // B + 1            # release worked out in small steps
    blocks = np.pad(m, (0, q * B - len(m)), constant_values=1).reshape(q, B).min(1); g = np.ones(q); cur = 1.
    for i, b in enumerate(blocks): cur = min(b, 1 - (1 - cur) * r ** B); g[i] = cur
    g = np.minimum(np.interp(np.arange(len(m)), np.arange(q) * B + B / 2, g), 1); g = np.minimum(g, m)
    h = np.hanning(k); h /= h.sum(); L = good(len(g) + 2 * k)
    gp = np.pad(g, (k, 0), mode='edge'); g = np.fft.irfft(np.fft.rfft(gp, L) * np.fft.rfft(h, L), L)[k:k + len(x)]
    return x * np.minimum(g, 1)[:, None]


def save(path, x, lufs=-16.0, eq=None, top=0.80, title=None, q=5):
    x = filt(x, lambda f: lowcut(f, 36, 2) * highcut(f, 14500, 3) * (eq(f) if eq else 1))
    big = np.abs(x).max(1) > np.abs(x).max() * 10 ** (-58 / 20); last = len(big) - big[::-1].argmax()
    x = x[:min(len(x), last + int(.3 * SR))]; k = int(1.2 * SR); x[-k:] *= np.cos(np.linspace(0, np.pi / 2, k))[:, None] ** 2
    raw = path[:-4] + ".tmp.wav"
    gain = 10 ** ((lufs - loudness(x)) / 20)
    for _ in range(2):
        y = limiter(x * gain, top)
        with wave.open(raw, "wb") as f:
            f.setnchannels(2); f.setsampwidth(2); f.setframerate(SR); f.writeframes(np.rint(np.clip(y, -1, 1) * 32767 + np.random.default_rng(3).uniform(-.5, .5, y.shape)).clip(-32768, 32767).astype("<i2").tobytes())
        seen = subprocess.run(["ffmpeg", "-hide_banner", "-i", raw, "-af", "ebur128", "-f", "null", "-"], capture_output=True, text=True).stderr
        gain *= 10 ** ((lufs - float(seen.rsplit("I:", 1)[1].split("LUFS")[0])) / 20)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", raw, "-map_metadata", "-1"] + (["-metadata", f"title={title}"] if title else []) +
                   ["-fflags", "+bitexact", "-c:a", "libvorbis", "-q:a", str(q), path], check=True)
    os.remove(raw)
    return y
