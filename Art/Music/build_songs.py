"""
The songs of Pachari's music player. Original tunes: every melody and chord is written out below and every
instrument is synthesised here from sines, noise and plucked strings (no samples), so a song can be changed like code.

Run with any Python that has numpy (Blender's own does) and ffmpeg on the path:
    python build_songs.py [song ...] [--out folder]
Writes <song>.ogg; without names it builds all eight. Later songs are in build_new_songs.py.
"""
import os, subprocess, sys, wave
import numpy as np

SR = 44100
rng = np.random.default_rng(11)
NAMES = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def midi(name):
    n, rest = NAMES[name[0]], name[1:]
    while rest[0] in "#b":
        n += 1 if rest[0] == "#" else -1
        rest = rest[1:]
    return 12 * (int(rest) + 1) + n


def hz(m): return 440.0 * 2 ** ((m - 69) / 12)
def secs(n): return np.arange(int(n * SR)) / SR


def band(sig, low=0, high=20000):
    """Soft low and high cut through the spectrum."""
    f = np.fft.rfftfreq(len(sig), 1 / SR)
    g = 1 / np.sqrt(1 + (f / max(high, 1)) ** 6)
    if low: g = g * (1 - 1 / np.sqrt(1 + (f / low) ** 4))
    return np.fft.irfft(np.fft.rfft(sig) * g, len(sig))


def shape(n, attack, release):
    e = np.ones(n)
    a, r = min(n, max(1, int(attack * SR))), min(n, max(1, int(release * SR)))
    e[:a] *= np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    e[n - r:] *= np.cos(np.linspace(0, np.pi / 2, r)) ** 2
    return e


# --- instruments: each gives a mono note at a level of about 1 -----------------------------------
_plucks = {}


def pluck(m, dur, bright=3500, decay=0.996, body=True):
    """A plucked string (Karplus-Strong), worked out one period at a time."""
    key = (m, bright, decay)
    if key not in _plucks:
        period = int(SR / hz(m))
        n = int(3.2 * SR)
        x = band(rng.uniform(-1, 1, period * 8), 0, bright)[:period]
        x -= x.mean()
        out, cur = [x], x
        for _ in range(n // period):
            cur = decay * (0.5 * cur + 0.5 * np.roll(cur, 1))
            out.append(cur)
        y = np.concatenate(out)
        # The loop rings half a sample low and only at whole periods: stretch it to the true pitch.
        true = SR / (period + 0.5)
        y = np.interp(np.arange(0, len(y) - 1, hz(m) / true), np.arange(len(y)), y)
        if body: y = y + 0.5 * band(y, 90, 260)
        _plucks[key] = y / np.abs(y).max()
    y = _plucks[key]
    n = min(len(y), int((dur + 0.9) * SR))
    return y[:n] * shape(n, 0.001, min(0.8, n / SR * 0.6))


def guitar(m, d): return pluck(m, d, 2600, 0.995)
def harp(m, d): return pluck(m, d + 0.8, 5200, 0.998, False)
def lute(m, d): return pluck(m, d * 0.7, 4200, 0.990)
def plucked_bass(m, d): return band(pluck(m, d, 900, 0.994), 0, 700) * 1.6


_notes = 0


def soft_bass(m, d):
    """A round bass. The plucked one growled under calm songs: its low strings flutter."""
    global _notes
    plucked_bass(m, d)   # still drawn, so every other note keeps its place and its strength
    if m < 33: m += 12
    d, f = min(d, 0.55), hz(m)
    n = int((d + 0.35) * SR)
    t = np.arange(n) / SR
    _notes += 1
    c = 1 + 0.03 * np.sin(_notes * 2.4)
    y = np.sin(2 * np.pi * f * t) * np.exp(-t / 0.5) + 0.24 * c * np.sin(4 * np.pi * f * t) * np.exp(-t / 0.28) + 0.07 * np.sin(6 * np.pi * f * t) * np.exp(-t / 0.13)
    return y * shape(n, 0.007, 0.3) * 0.48


SOFT = {"hearthlight", "mossy_path", "market_day"}   # the songs with the round bass
upright = plucked_bass


def vibrato(m, t, rate, cents, delay=0.25):
    wobble = cents * np.clip((t - delay) / 0.4, 0, 1) * np.sin(2 * np.pi * rate * t + rng.uniform(0, 6))
    return 2 * np.pi * np.cumsum(hz(m) * 2 ** (wobble / 1200)) / SR


def flute(m, d, breath=0.05):
    t = secs(d + 0.12)
    p = vibrato(m, t, 4.8, 14)
    y = np.sin(p) + 0.28 * np.sin(2 * p) + 0.10 * np.sin(3 * p) + 0.03 * np.sin(4 * p)
    y += breath * band(rng.normal(size=len(t)), 1500, 5000) * 2
    return y * shape(len(t), 0.06, 0.13) * 0.75


def whistle(m, d):
    t = secs(d + 0.05)
    p = vibrato(m, t, 5.5, 10)
    return (np.sin(p) + 0.18 * np.sin(2 * p) + 0.06 * np.sin(3 * p)) * shape(len(t), 0.018, 0.06) * 0.8


def bowed(m, d, cut=3200, attack=0.07, cents=16):
    t = secs(d + 0.10)
    p = vibrato(m, t, 5.6, cents)
    y = sum(np.sin(k * p + k) / k for k in range(1, 16) if k * hz(m) < 9000)
    y = band(y, 180, cut) + 0.6 * band(y, 380, 620) + 0.35 * band(y, 2000, 3000)
    return y * shape(len(t), attack, 0.12) * 0.55


def fiddle(m, d): return bowed(m, d, 4200, 0.03, 12)
def cello(m, d): return bowed(m, d, 1500, 0.12, 18)


def ensemble(m, d, cut=1800, attack=0.5, release=0.7):
    """Many detuned voices: a string section or a soft pad."""
    t = secs(d + release * 0.8)
    y = np.zeros(len(t))
    for c in (-9, -4, 0, 5, 10):
        p = 2 * np.pi * hz(m + c / 100) * t + rng.uniform(0, 6)
        y += sum(np.sin(k * p) / k for k in range(1, 10) if k * hz(m) < 8000)
    return band(y, 0, cut) * shape(len(t), attack, release) * 0.17


def choir(m, d):
    t = secs(d + 0.5)
    y = np.zeros(len(t))
    for c in (-11, -3, 4, 12):
        p = vibrato(m + c / 100, t, rng.uniform(4.3, 5.4), 13)
        y += sum(np.sin(k * p) / k ** 0.8 for k in range(1, 22) if k * hz(m) < 5000)
    y = band(y, 350, 800) * 1.2 + 0.8 * band(y, 850, 1250) + 0.16 * band(y, 2400, 3000) + 0.35 * band(y, 0, 320)
    return y * shape(len(t), 0.22, 0.5) * 0.24


def brass(m, d):
    t = secs(d + 0.14)
    p = vibrato(m, t, 5, 7)
    swell = np.clip(t / 0.09, 0, 1) * (0.75 + 0.25 * np.exp(-t * 2))
    y = sum(np.sin(k * p) / k * swell ** (0.6 * k) for k in range(1, 14) if k * hz(m) < 7000)
    return band(y, 100, 2600) * shape(len(t), 0.025, 0.14) * 0.62


def reed(m, d):
    """A squeeze box: two reeds a little apart."""
    t = secs(d + 0.06)
    y = sum(np.sign(np.sin(2 * np.pi * hz(m + c) * t)) for c in (-0.05, 0.06))
    return band(y, 250, 2300) * shape(len(t), 0.03, 0.07) * 0.34


def keys(m, d):
    """An electric piano."""
    t = secs(d + 0.6)
    f = hz(m)
    bell = np.sin(2 * np.pi * f * 14 * t) * np.exp(-t * 14) * 0.25
    y = np.sin(2 * np.pi * f * t + 1.1 * np.exp(-t * 2.2) * np.sin(2 * np.pi * f * t) + bell)
    return y * np.exp(-t * 1.1) * shape(len(t), 0.005, 0.5) * (1 + 0.12 * np.sin(2 * np.pi * 4.2 * t))


def chime(m, d):
    t = secs(1.8)
    f = hz(m)
    return (np.sin(2 * np.pi * f * t) * np.exp(-t * 3) + 0.3 * np.sin(2 * np.pi * f * 3.9 * t) * np.exp(-t * 9)) * shape(len(t), 0.002, 0.4) * 0.8


def drum(f, drop, length, noise=0.2, cut=900):
    t = secs(length)
    p = 2 * np.pi * np.cumsum(f * (1 + drop * np.exp(-t * 34))) / SR
    y = np.sin(p) * np.exp(-t * 5.2 / length) + noise * band(rng.normal(size=len(t)), 60, cut) * np.exp(-t * 34) * 3
    return y * shape(len(t), 0.002, length * 0.3)


def hiss(length, low, high, fade):
    t = secs(length)
    y = band(rng.normal(size=len(t)), low, high) * np.exp(-t * fade)
    return y / np.abs(y).max()


_drums = {}


def hit(name):
    make = {
        "frame": lambda: drum(82, 0.7, 0.45, 0.25, 1200), "tap": lambda: drum(175, 0.4, 0.14, 0.5, 2600) * 0.7,
        "taiko": lambda: drum(58, 1.1, 1.1, 0.5, 900) * 1.2, "taiko2": lambda: drum(92, 0.7, 0.6, 0.5, 1400),
        "kick": lambda: drum(52, 1.6, 0.34, 0.1, 500), "snare": lambda: hiss(0.2, 900, 5200, 24) * 0.7 + np.pad(drum(185, 0.3, 0.12, 0), (0, int(0.2 * SR) - int(0.12 * SR))) * 0.5,
        "hat": lambda: hiss(0.06, 6000, 11000, 70), "tamb": lambda: hiss(0.14, 5000, 12000, 30),
        "shaker": lambda: hiss(0.09, 3500, 9000, 36), "crash": lambda: hiss(2.4, 2500, 12000, 2.0),
        "rim": lambda: drum(820, 0, 0.05, 0.6, 5000) * 0.6,
    }[name]
    if name not in _drums: _drums[name] = make()
    return _drums[name]


# --- the mix -------------------------------------------------------------------------------------
class Song:
    """Sounds are placed by beat. Swing delays the second half of each beat."""

    def __init__(self, bpm, beats, swing=0.0, room=1.6, human=0.006):
        self.spb, self.swing, self.room, self.human = 60 / bpm, swing, room, human
        n = int((beats * self.spb + 5) * SR)
        self.dry, self.wet = np.zeros((n, 2)), np.zeros((n, 2))

    def add(self, sound, beat, gain=0.2, pan=0.0, wet=0.3):
        part = beat % 1
        if self.swing and 0.4 < part < 0.6: beat += self.swing
        start = max(0, int((beat * self.spb + rng.normal() * self.human) * SR))
        sound = sound[:len(self.dry) - start]
        a = (pan + 1) * np.pi / 4
        s = np.outer(sound * gain * rng.uniform(0.92, 1.05), (np.cos(a) * 1.3, np.sin(a) * 1.3))
        self.dry[start:start + len(s)] += s
        self.wet[start:start + len(s)] += s * wet

    def tune(self, who, notes, beat, gain, pan=0.0, wet=0.35, move=0, legato=0.97):
        for name, length in notes:
            if name != "-": self.add(who(midi(name) + move, length * self.spb * legato), beat, gain, pan, wet)
            beat += length
        return beat

    def finish(self, path, loud):
        n = int(self.room * SR)
        t = np.arange(n) / SR
        out = self.dry.copy()
        for side in (0, 1):
            echo = band(rng.normal(size=n), 160, 5200) * np.exp(-t * 6.0 / self.room)
            echo[:int(0.012 * SR)] = 0
            echo /= np.sqrt((echo ** 2).sum())
            size = len(out) + n
            out[:, side] += np.fft.irfft(np.fft.rfft(self.wet[:, side], size) * np.fft.rfft(echo, size), size)[:len(out)]
        for side in (0, 1): out[:, side] = band(out[:, side], 28, 15000)
        quiet = np.abs(out).max(axis=1) > np.abs(out).max() * 0.0015
        out = out[:min(len(out), len(quiet) - quiet[::-1].argmax() + SR // 4)]
        out[-SR:] *= np.linspace(1, 0, SR)[:, None]
        out *= 0.12 / np.sqrt((out ** 2).mean())
        out = np.tanh(out * 1.15) / 1.15
        raw = path[:-4] + ".wav"
        with wave.open(raw, "wb") as f:
            f.setnchannels(2); f.setsampwidth(2); f.setframerate(SR)
            f.writeframes((np.clip(out, -1, 1) * 32767).astype("<i2").tobytes())
        # As loud as the game's other songs: measure, then one fixed gain, so quiet parts stay quiet.
        seen = subprocess.run(["ffmpeg", "-hide_banner", "-i", raw, "-af", "ebur128", "-f", "null", "-"], capture_output=True, text=True).stderr
        gain = loud - float(seen.rsplit("I:", 1)[1].split("LUFS")[0])
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", raw, "-af", f"volume={gain:.2f}dB,alimiter=limit=0.84:level=false",
                        "-ar", str(SR), "-c:a", "libvorbis", "-q:a", "4", path], check=True)
        os.remove(raw)


def line(text):
    """"E5 G5:.5 -:2" gives notes with their length in beats (1 if none is given); bars are only for reading."""
    out = []
    for word in text.replace("|", " ").split():
        name, _, length = word.partition(":")
        out.append((name, float(length or 1)))
    return out


KINDS = {"": (0, 4, 7), "m": (0, 3, 7), "7": (0, 4, 10), "maj7": (0, 4, 7, 11), "m7": (0, 3, 7, 10), "m9": (0, 3, 7, 10, 14),
         "maj9": (0, 4, 7, 11, 14), "9": (0, 4, 7, 10, 14), "sus": (0, 5, 7)}


def chords(text):
    out = []
    for word in text.split():
        root = word[:2] if len(word) > 1 and word[1] in "#b" else word[:1]
        out.append((midi(root + "2"), KINDS[word[len(root):]]))
    return out


def spread(chord, low, count):
    """The chord's notes from `low` upwards."""
    root, kind = chord
    pool = sorted(root % 12 + k + 12 * o for k in kind for o in range(1, 9))
    return [p for p in pool if p >= low][:count]


def check(name, beats, *parts):
    for i, p in enumerate(parts):
        total = sum(l for _, l in p)
        assert abs(total - beats) < 1e-6, f"{name}: tune {i} has {total} beats, not {beats}"


# --- the songs -----------------------------------------------------------------------------------
def hearthlight():
    """A slow waltz by the fire: guitar, flute and harp."""
    a = line("F#5:2 A5 | B5:2 G5 | A5:2 F#5 | E5:3 | D5:2 F#5 | G5 F#5 E5 | C#5:2 E5 | D5:3")
    a2 = line("F#5:2 A5 | B5:2 D6 | A5:2 F#5 | E5:2 C#5 | D5 E5 F#5 | G5:2 B5 | A5 G5 C#5 | D5:3")
    b = line("D5 F#5 B5 | A5:2 C#5 | B4 D5 G5 | F#5:3 | E5 G5 B5 | A5:2 G5 | F#5:2 C#5 | E5:3")
    under = line("D4:3 | G4:3 | F#4:3 | C#4:3 | F#4:3 | E4:3 | A4:3 | F#4:3")
    check("hearthlight", 24, a, a2, b, under)
    ca, cb = chords("D G D A Bm G A D"), chords("Bm F#m G D Em A F#m A")
    form = [(ca, None, 0), (ca, a, 1), (ca, a2, 1), (cb, b, 1), (ca, a2, 2), (cb, None, 2), (ca, a, 2), (cb, b, 2), (ca, a2, 2)]
    s = Song(92, len(form) * 24 + 6, room=2.2)
    for i, (prog, tune, full) in enumerate(form):
        at = i * 24
        for bar, c in enumerate(prog):
            x = at + bar * 3
            v = spread(c, 50, 5)
            s.add(upright(c[0], 2.4), x, 0.22, 0, 0.15)
            for k, p in enumerate((v[0], v[2], v[3], v[1], v[4], v[2])): s.add(guitar(p, 0.9), x + k * 0.5, 0.17 if k else 0.21, -0.3)
            if full:
                for p in spread(c, 55, 3): s.add(ensemble(p, 3 * s.spb, 1200), x, 0.05, 0.1, 0.6)
            if full == 2:
                for k, p in enumerate(spread(c, 74, 4)): s.add(harp(p, 1), x + 1 + k * 0.5, 0.07, 0.5, 0.6)
        if tune: s.tune(flute, tune, at, 0.17, 0.12, 0.5)
        elif full: s.tune(cello, b, at, 0.17, 0.1, 0.45, -12)
        else: s.tune(harp, a, at, 0.12, 0.3, 0.6)
        if full == 2 and tune and prog is ca: s.tune(cello, under, at, 0.09, -0.15, 0.5)
    end = len(form) * 24
    for k, p in enumerate(spread((midi("D2"), KINDS[""]), 50, 7)): s.add(harp(p, 3), end + k * 0.25, 0.14, -0.2 + k * 0.08, 0.6)
    return s


def mossy_path():
    """A light walk in the woods: pizzicato, whistle and chimes."""
    a = line("G5 E5:.5 G5:.5 C6:1.5 B5:.5 | D5 G5:.5 B5:.5 D5:2 | C5 E5:.5 A5:.5 G5 E5 | F5:.5 E5:.5 D5:.5 C5:.5 A4:2 | "
             "G4:.5 C5:.5 E5 G5 E5 | D5:1.5 E5:.5 D5 B4 | C5:.5 D5:.5 F5 A5 G5:.5 F5:.5 | D5 E5:.5 D5:.5 G5:2")
    a2 = \
        line("G5 E5:.5 G5:.5 C6:1.5 B5:.5 | D5 G5:.5 B5:.5 D5:2 | C5 E5:.5 A5:.5 G5 E5 | F5:.5 E5:.5 D5:.5 C5:.5 A4:2 | "
             "G4:.5 C5:.5 E5 G5 E5 | A5 F5:.5 A5:.5 C6:2 | B5 G5 F5 D5 | C5:4")
    b = line("A5:2 C6 B5 | G5:3 E5 | F5 A5 C6 A5 | G5:4 | F5:2 D5 F5 | E5:2 C5 E5 | D5 F5 A5 F5 | G5:2 D5:2")
    check("mossy_path", 32, a, a2, b)
    ca, ca2, cb = chords("C G Am F C G F G"), chords("C G Am F C F G C"), chords("Am Em F C Dm Am Dm G")
    form = [(ca, None, None, 0), (ca, a, whistle, 1), (ca2, a2, whistle, 1), (cb, b, flute, 2), (ca2, a2, whistle, 2), (cb, b, cello, 1), (ca, a, chime, 2), (ca2, a2, whistle, 2)]
    s = Song(104, len(form) * 32 + 4, swing=0.07, room=1.5)
    for i, (prog, tune, who, full) in enumerate(form):
        at = i * 32
        for bar, c in enumerate(prog):
            x, v = at + bar * 4, spread(c, 55, 5)
            fifth = c[0] + 7 if c[0] + 7 < 48 else c[0] - 5
            s.add(upright(c[0], 0.6), x, 0.26, 0, 0.12); s.add(upright(fifth, 0.6), x + 2, 0.2, 0, 0.12)
            for k in (1, 3):
                for p in v[:3]: s.add(lute(p, 0.25), x + k, 0.09, -0.35)
            for k, p in enumerate((v[1], v[3], v[2], v[4])): s.add(harp(p, 0.4), x + k + 0.5, 0.08, 0.4, 0.5)
            if full:
                for k in range(8): s.add(hit("shaker"), x + k * 0.5, 0.022 if k % 2 else 0.035, 0.3, 0.2)
                s.add(hit("frame"), x, 0.13, 0, 0.2); s.add(hit("tap"), x + 2.5, 0.06, -0.1, 0.3)
            if full == 2:
                for p in v[:3]: s.add(ensemble(p, 4 * s.spb, 1100), x, 0.045, 0, 0.6)
        if tune: s.tune(who, tune, at, {whistle: 0.15, flute: 0.17, cello: 0.17, chime: 0.17}[who], 0.1, 0.45, {cello: -12}.get(who, 0))
        if i == len(form) - 1: s.tune(chime, tune, at, 0.06, 0.5, 0.6, 12)
    for p in ("C3", "G3", "C4", "E4", "G4", "C5"): s.add(harp(midi(p), 3), len(form) * 32, 0.12, 0, 0.6)
    return s


def river_at_dusk():
    """Slow and a little sad: cello, harp and a guitar."""
    a = line("B4:1.5 E5:.5 G5:2 | F#5 E5 C5:2 | D5:1.5 G5:.5 B5:2 | A5:3 F#5 | G5:1.5 F#5:.5 E5:2 | C5 E5 G5:2 | A5 G5:.5 E5:.5 C5:2 | B4:4")
    a2 = line("B4:1.5 E5:.5 G5:2 | F#5 E5 C5:2 | D5:1.5 G5:.5 B5:2 | A5:3 F#5 | G5:1.5 A5:.5 B5:2 | C6 B5 G5:2 | F#5:1.5 G5:.5 A5 D#5 | E5:4")
    b = line("D6:2 B5 G5 | A5:3 F#5 | G5 F#5:.5 E5:.5 B5:2 | F#5:4 | E5 G5 C6:2 | B5:2 D5:2 | C5 E5 A5 G5 | F#5:2 D#5:2")
    check("river_at_dusk", 32, a, a2, b)
    ca, ca2, cb = chords("Em C G D Em C Am B"), chords("Em C G D Em C B7 Em"), chords("G D Em Bm C G Am B")
    form = [(ca, None, None, 0), (ca, a, cello, 0), (ca2, a2, cello, 1), (cb, b, flute, 1), (ca2, a2, cello, 2), (cb, b, flute, 2), (ca2, a2, harp, 0)]
    s = Song(76, len(form) * 32 + 5, room=2.8, human=0.01)
    for i, (prog, tune, who, full) in enumerate(form):
        at = i * 32
        for bar, c in enumerate(prog):
            x, v = at + bar * 4, spread(c, 52, 6)
            s.add(upright(c[0], 3), x, 0.2, 0, 0.2)
            for k, n in enumerate((0, 2, 3, 4, 5, 4, 3, 2)): s.add(harp(v[n], 1), x + k * 0.5, 0.12 if k else 0.15, 0.35 - k * 0.04, 0.5)
            if full:
                for p in spread(c, 52, 4): s.add(ensemble(p, 4 * s.spb, 1300, 0.9, 1.2), x, 0.055, -0.1, 0.7)
            if full == 2:
                s.add(hit("frame"), x, 0.09, 0, 0.5)
                for k in (1, 2.5): s.add(guitar(v[1] + (12 if v[1] < 55 else 0), 1), x + k, 0.1, -0.45)
        if tune: s.tune(who, tune, at, {cello: 0.21, flute: 0.16, harp: 0.17}[who], -0.1, 0.5, {cello: -12}.get(who, 0))
    for k, p in enumerate(("E2", "B2", "E3", "G3", "B3", "E4", "B4")): s.add(harp(midi(p), 4), len(form) * 32 + k * 0.2, 0.13, 0, 0.7)
    return s


def three_mugs():
    """A jig for a full tavern: fiddle, squeeze box, guitar and a frame drum. One beat here is an eighth."""
    a = line("D5 F#5 A5 A5 G5 F#5 | G5 F#5 E5 F#5 D5 A4 | C5 E5 G5 G5 F#5 E5 | D5 B4 G4 B4:2 A4 | "
             "D5 F#5 A5 A5 B5 A5 | D6:2 A5 B5 A5 F#5 | G5 F#5 E5 C5 D5 E5 | D5:3 D5:3")
    b = line("A5 B5 A5 D6:2 A5 | B5 C6 B5 G5:3 | A5 B5 A5 F#5 G5 A5 | G5 F#5 E5 E5:3 | "
             "A5 B5 A5 D6:2 E6 | D6 C6 B5 G5 A5 B5 | C6 B5 A5 G5 F#5 E5 | D5:3 D5:3")
    c = line("B4 D5 F#5 B5:3 | A5 G5 F#5 G5:3 | F#5 E5 D5 A5:2 F#5 | E5:3 C#5 D5 E5 | "
             "B4 D5 F#5 B5:2 C#6 | D6 B5 G5 B5:2 A5 | A5 G5 E5 C#5 D5 E5 | D5:6")
    check("three_mugs", 48, a, b, c)
    pa, pb, pc = chords("D D C G D D C D"), chords("D G D C D G C D"), chords("Bm G D A Bm G A D")
    form = [(pa, None, 0), (pa, a, 1), (pa, a, 2), (pb, b, 2), (pb, b, 3), (pc, c, 1), (pc, c, 2), (pa, a, 3), (pa, a, 3),
            (pb, b, 3), (pc, c, 2), (pa, a, 3), (pb, b, 3), (pb, b, 3)]
    s = Song(336, len(form) * 48 + 6, room=0.9, human=0.005)
    for i, (prog, tune, full) in enumerate(form):
        at = i * 48
        for bar, ch in enumerate(prog):
            x, v = at + bar * 6, spread(ch, 50, 4)
            s.add(upright(ch[0], 0.4), x, 0.24, 0, 0.1); s.add(upright(ch[0] + 7 if ch[0] < 43 else ch[0] - 5, 0.4), x + 3, 0.2, 0, 0.1)
            for k, g in ((0, 0.10), (2, 0.06), (3, 0.09), (5, 0.06)):
                for j, p in enumerate(v): s.add(guitar(p, 0.2), x + k + j * 0.04, g, -0.4, 0.15)
            for k, g in ((0, 0.2), (2, 0.07), (3, 0.15), (4, 0.05), (5, 0.08)): s.add(hit("frame" if k in (0, 3) else "tap"), x + k, g, 0.1, 0.2)
            if full > 1:
                for k in (0, 3): s.add(hit("tamb"), x + k, 0.035, 0.45, 0.2)
                for p in spread(ch, 57, 3): s.add(reed(p, 2.6 * s.spb), x, 0.045, 0.4); s.add(reed(p, 1.6 * s.spb), x + 3, 0.04, 0.4)
        if tune:
            s.tune(fiddle if full != 1 else reed, tune, at, 0.25 if full != 1 else 0.2, -0.1, 0.25, 0, 0.9)
            if full == 3: s.tune(whistle, tune, at, 0.06, 0.3, 0.3, 0, 0.9)
    end = len(form) * 48
    for p in ("D3", "A3", "D4", "F#4", "D5"): s.add(fiddle(midi(p), 0.7), end, 0.1, 0, 0.3); s.add(guitar(midi(p), 1), end, 0.12, -0.3)
    s.add(hit("frame"), end, 0.25, 0, 0.3)
    return s


def market_day():
    """Busy streets in the sun: whistle and lute over hand drums."""
    a = line("G5:.5 B5:.5 D6:.5 B5:.5 G5 D5 | E5:.5 G5:.5 C6:.5 G5:.5 E5 G5 | B5:.5 A5:.5 G5:.5 A5:.5 B5 G5 | A5:1.5 B5:.5 A5:2 | "
             "G5:.5 B5:.5 D6:.5 B5:.5 G5 D5 | E5:.5 F#5:.5 G5:.5 A5:.5 B5:.5 C6:.5 E6 | D6:.5 C6:.5 A5:.5 F#5:.5 D5:.5 E5:.5 F#5 | G5:2 G5:2")
    b = line("E5 B5 B5:.5 A5:.5 G5 | C6 B5:.5 A5:.5 G5:2 | D5 B5 B5:.5 A5:.5 G5 | A5:3 D5 | "
             "E5 B5 D6:.5 B5:.5 G5 | C6:.5 D6:.5 E6 D6:.5 C6:.5 A5 | F#5:.5 G5:.5 A5:.5 B5:.5 C6 A5 | G5:4")
    check("market_day", 32, a, b)
    pa, pb = chords("G C G D G C D G"), chords("Em C G D Em C D G")
    form = [(pa, None, None, 0), (pa, a, lute, 1), (pa, a, whistle, 2), (pb, b, fiddle, 2), (pb, b, whistle, 3), (pa, a, whistle, 3),
            (pb, b, lute, 1), (pa, a, fiddle, 2), (pb, b, whistle, 3), (pa, a, whistle, 3)]
    s = Song(126, len(form) * 32 + 4, room=1.1)
    for i, (prog, tune, who, full) in enumerate(form):
        at = i * 32
        for bar, c in enumerate(prog):
            x, v = at + bar * 4, spread(c, 55, 4)
            for k in (0, 1.5, 2, 3): s.add(upright(c[0] + (7 if k == 2 and c[0] < 43 else 0), 0.3), x + k, 0.22 if k == 0 else 0.15, 0, 0.1)
            for k, n in enumerate((0, 2, 1, 3, 2, 1, 3, 2)): s.add(lute(v[n], 0.2), x + k * 0.5, 0.09, -0.4, 0.2)
            for k, g, h in ((0, 0.2, "frame"), (0.75, 0.07, "tap"), (1.5, 0.12, "tap"), (2, 0.14, "frame"), (2.75, 0.06, "tap"), (3, 0.11, "tap"), (3.5, 0.07, "tap")):
                s.add(hit(h), x + k, g, 0.15, 0.25)
            if full > 1:
                for k in (1, 3): s.add(hit("tamb"), x + k, 0.05, 0.4, 0.2)
                for p in (43, 50): s.add(reed(p, 4 * s.spb) * 0.8, x, 0.03, 0.3)
            if full > 2:
                for k in (0.5, 1.5, 2.5, 3.5):
                    for p in v[:3]: s.add(guitar(p, 0.15), x + k, 0.06, 0.45, 0.2)
        if tune:
            s.tune(who, tune, at, {lute: 0.3, whistle: 0.18, fiddle: 0.22}[who], 0.05, 0.3, 0, 0.9)
            if full == 3: s.tune(lute, tune, at, 0.08, -0.3, 0.3, -12)
    for p in ("G2", "D3", "G3", "B3", "D4", "G4", "G5"): s.add(lute(midi(p), 2), len(form) * 32, 0.14, 0, 0.4)
    s.add(hit("frame"), len(form) * 32, 0.25, 0, 0.3)
    return s


def oathbreaker():
    """For hard fights: low strings that never stop, brass and big drums."""
    a = line("D5:1.5 E5:.5 F5:2 | E5 D5 A4:2 | Bb4:1.5 D5:.5 F5:2 | G5 E5 C5:2 | A5:3 G5 | F5 G5 D5:2 | E5 C#5 A4 C#5 | E5:4")
    b = line("A5:2 C6 A5 | G5:3 E5 | Bb5:2 A5 G5 | F5:3 D5 | D5 F5 Bb5:2 | A5:2 F5:2 | G5 A5 Bb5 G5 | A5:4")
    check("oathbreaker", 32, a, b)
    pa, pb = chords("Dm Dm Bb C Dm Gm A A"), chords("F C Gm Dm Bb F Gm A")
    form = [(pa, None, None, 0), (pa, a, cello, 1), (pa, a, brass, 2), (pb, b, brass, 3), (pa, a, choir, 1), (pb, b, choir, 2), (pa, a, brass, 3), (pb, b, brass, 3), (pa, a, brass, 3)]
    s = Song(138, len(form) * 32 + 4, room=2.0, human=0.004)
    for i, (prog, tune, who, full) in enumerate(form):
        at = i * 32
        if full >= 2: s.add(hit("crash"), at, 0.09, 0.2, 0.4)
        for bar, c in enumerate(prog):
            x, v = at + bar * 4, spread(c, 50, 4)
            low = c[0] if c[0] >= 38 else c[0] + 12
            for k, g in enumerate((1, .6, .6, .9, .6, .6, .9, .6)):  # 3 + 3 + 2
                s.add(bowed(low + (12 if k in (3, 6) else 0), 0.5 * s.spb * 0.6, 1300, 0.012, 0), x + k * 0.5, 0.2 * g, -0.25, 0.2)
                if full: s.add(bowed(v[(k * 2) % 3] + 12, 0.5 * s.spb * 0.5, 2400, 0.012, 0), x + k * 0.5, 0.07 * g, 0.4, 0.3)
            if full >= 1:
                for k, g in ((0, 0.3), (1.5, 0.2), (3, 0.22)): s.add(hit("taiko"), x + k, g, 0, 0.35)
            if full >= 2:
                for k in (1, 2, 2.5, 3.5, 3.75): s.add(hit("taiko2"), x + k, 0.1, 0.3, 0.35)
                for p in v[:3]: s.add(ensemble(p, 4 * s.spb, 2200, 0.15, 0.4), x, 0.065, 0.1, 0.4)
            if full == 3:
                for k in range(8): s.add(hit("hat"), x + k * 0.5, 0.03, -0.3, 0.2)
                for p in spread(c, 60, 3): s.add(choir(p, 4 * s.spb * 0.9), x, 0.07, 0, 0.6)
        if tune:
            s.tune(who, tune, at, {cello: 0.22, brass: 0.2, choir: 0.22}[who], 0, 0.4, -12 if who is cello else 0)
            if full == 3: s.tune(brass, tune, at, 0.11, -0.3, 0.4, -12)
    end = len(form) * 32
    for p in ("D2", "D3", "A3", "D4", "F4", "A4", "D5"): s.add(ensemble(midi(p), 1.6, 2200, 0.02, 0.8), end, 0.13, 0, 0.5)
    s.add(hit("taiko"), end, 0.4, 0, 0.5); s.add(hit("crash"), end, 0.12, 0, 0.5)
    return s


def the_last_gate():
    """Slow and huge: a choir in front of a closed door."""
    a = line("G4:2 C5:2 | Eb5:3 C5 | Bb4:2 G5:2 | F5:3 D5 | Eb5:2 G5:2 | Ab5:3 F5 | D5:2 G5 F5 | D5:2 B4:2")
    a2 = line("G4:2 C5:2 | Eb5:3 C5 | Bb4:2 G5:2 | F5:3 D5 | Eb5:2 G5:2 | Ab5 G5 F5 Ab5 | G5:2 F5 D5 | C5:4")
    b = line("C6:2 Ab5 C6 | Bb5:3 G5 | Ab5:2 F5 Ab5 | G5:4 | Eb5 Ab5 C6:2 | D6:2 Bb5:2 | B5:3 G5 | D5:4")
    check("the_last_gate", 32, a, a2, b)
    pa, pa2, pb = chords("Cm Ab Eb Bb Cm Fm G G"), chords("Cm Ab Eb Bb Cm Fm G Cm"), chords("Ab Eb Fm Cm Ab Bb G G")
    form = [(pa, None, None, 0), (pa, a, choir, 1), (pa2, a2, choir, 2), (pb, b, brass, 2), (pa2, a2, cello, 1), (pb, b, choir, 3), (pa2, a2, brass, 3)]
    s = Song(92, len(form) * 32 + 5, room=3.2)
    for i, (prog, tune, who, full) in enumerate(form):
        at = i * 32
        for bar, c in enumerate(prog):
            x, v = at + bar * 4, spread(c, 48, 5)
            low = c[0] if c[0] >= 36 else c[0] + 12
            s.add(ensemble(low, 4 * s.spb, 700, 0.1, 0.6), x, 0.2, 0, 0.3); s.add(ensemble(low - 12, 4 * s.spb, 300, 0.1, 0.6), x, 0.12, 0, 0.1)
            for k in range(8): s.add(bowed(v[(0, 2, 3, 2, 4, 3, 2, 3)[k]], 0.5 * s.spb * 0.7, 1500, 0.02, 0), x + k * 0.5, 0.09, 0.35 if k % 2 else -0.35, 0.4)
            s.add(hit("taiko"), x, 0.3 if full else 0.18, 0, 0.5)
            if full: s.add(hit("taiko"), x + 2.5, 0.16, 0, 0.5); s.add(hit("taiko2"), x + 3, 0.12, 0.25, 0.5)
            if full >= 2:
                for p in v[1:4]: s.add(ensemble(p, 4 * s.spb, 2000, 0.25, 0.6), x, 0.075, 0.1, 0.5)
                for k in (1, 1.5, 3.5): s.add(hit("taiko2"), x + k, 0.08, -0.25, 0.5)
            if full == 3:
                for p in spread(c, 60, 3): s.add(choir(p, 4 * s.spb * 0.95), x, 0.085, 0, 0.6)
                if bar % 4 == 0: s.add(hit("crash"), x, 0.08, 0, 0.5)
                s.add(chime(spread(c, 72, 1)[0], 1), x, 0.06, 0.4, 0.7)
        if tune:
            s.tune(who, tune, at, {cello: 0.23, brass: 0.2, choir: 0.24}[who], 0, 0.55, -12 if who is cello else 0)
            if full == 3: s.tune(brass, tune, at, 0.12, -0.2, 0.5, -12)
    end = len(form) * 32
    for p in ("C2", "C3", "G3", "C4", "Eb4", "G4"): s.add(choir(midi(p), 3), end, 0.12, 0, 0.7)
    s.add(hit("taiko"), end, 0.35, 0, 0.7)
    return s


def rain_on_canvas():
    """Under a tent in the rain: electric piano, soft drums, a lot of room. The rain itself is left to the listener."""
    a = line("-:1 A5:.5 G5:.5 E5 C5 | D5:2.5 -:1.5 | -:1 F5:.5 E5:.5 D5 A4 | B4:.5 C5:2 -:1.5 | "
             "-:1 D5:.5 F5:.5 A5 F5 | G5:1.5 E5:.5 C5:2 | -:1 Bb4:.5 D5:.5 F5 A5 | G5:2 -:2")
    b = line("C6:1.5 A5:.5 F5:2 | -:1 G5 B5 G5 | A5:1.5 F5:.5 D5:2 | -:1 E5:.5 G5:.5 C5:2 | "
             "D5 F5 A5:1.5 G5:.5 | E5:3 -:1 | F5 D5 Bb4 D5 | E5:2 -:2")
    check("rain_on_canvas", 32, a, b)
    prog = chords("Fmaj9 Em7 Dm9 Cmaj7 Bbmaj7 Am7 Gm9 C9")
    form = [(None, 0), (a, 1), (b, 1), (a, 2), (None, 1), (b, 2), (a, 2), (None, 0)]
    s = Song(78, len(form) * 32 + 4, swing=0.1, room=1.4, human=0.012)
    for i, (tune, full) in enumerate(form):
        at = i * 32
        for bar, c in enumerate(prog):
            x, v = at + bar * 4, spread(c, 52, 5)
            for k, d, g in ((0, 1.7, 0.1), (1.5, 0.4, 0.05), (2.5, 1.3, 0.08)):
                for p in v: s.add(keys(p, d * s.spb), x + k, g, rng.uniform(-0.25, 0.1), 0.35)
            s.add(upright(c[0], 1.2), x, 0.3, 0, 0.05); s.add(upright(c[0] + 7 if c[0] < 43 else c[0] - 5, 0.8), x + 2.5, 0.22, 0, 0.05)
            if full:
                for k, g in ((0, 0.3), (2.5, 0.22)): s.add(band(hit("kick"), 0, 1500), x + k, g, 0, 0.05)
                for k in (1, 3): s.add(band(hit("snare"), 0, 3800), x + k, 0.12, 0.05, 0.25)
                for k in range(8): s.add(band(hit("hat"), 0, 7000), x + k * 0.5, 0.05 if k % 2 else 0.035, 0.3, 0.1)
            if full == 2:
                for k in (1.5, 3.5): s.add(guitar(v[3], 0.5), x + k, 0.07, 0.5, 0.4)
        if tune: s.tune(keys if full == 1 else guitar, tune, at, 0.27 if full == 1 else 0.32, 0.15, 0.45, 0, 0.85)
        if tune and full == 2: s.tune(flute, tune, at, 0.05, -0.3, 0.6)
    # No rain sound under it: a steady hiss made in code reads as noise, not as rain.
    return s


SONGS = {"hearthlight": hearthlight, "mossy_path": mossy_path, "river_at_dusk": river_at_dusk, "three_mugs": three_mugs,
         "market_day": market_day, "oathbreaker": oathbreaker, "the_last_gate": the_last_gate, "rain_on_canvas": rain_on_canvas}

if __name__ == "__main__":
    args = sys.argv[1:]
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "PachariGame", "Assets", "Pachari", "Resources", "Music")
    if "--out" in args:
        out = args[args.index("--out") + 1]
        args = [x for x in args if x not in ("--out", out)]
    for name in args or SONGS:
        rng = np.random.default_rng(11)
        _plucks.clear(); _drums.clear()
        _notes, upright = 0, soft_bass if name in SOFT else plucked_bass
        SONGS[name]().finish(os.path.join(out, name + ".ogg"), -16)
        print(name, "done", flush=True)
