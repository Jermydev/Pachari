"""
Pachari action sounds: a short sound for each skill, played when one of its actions completes.

Built by physical modelling rather than plain sines and noise:
  - A struck object rings with dozens of resonant modes. Each material spaces and damps them
    in its own way (stone: dense and dead, wood: dense and short, metal and glass: sparse and
    long), so the material is heard rather than imitated.
  - A hit's hardness comes from its contact time, as in life: a hard, short contact excites
    every mode (bright), a soft, long one only the low ones (dull).
  - Water is bubbles (a bubble rings at its size's frequency and glides up as it surfaces);
    fire, fat and gravel are random crackles; creaks and saws are stick-slip pulse trains
    driving the wood's modes; whooshes are noise swept through a moving band.

Each skill has several designs (DESIGNS); SKILL_CHOICE says which one the game uses. Each
design is built VARIANTS times with different random detail, so repeats don't sound identical.

Run inside Blender (numpy, and its audio library writes OGG Vorbis):
    __file__ = r"...\\Art\\Sfx\\build_sfx.py"; exec(compile(open(__file__).read(), __file__, "exec"))
Writes PachariGame/Assets/Pachari/Resources/Sfx/<skill>_<n>.ogg.
Set SFX_OPTIONS_DIR instead to write <skill>_options.ogg: every design of a skill in turn,
a little over a second apart, to choose from.
"""
import os
import numpy as np
import aud

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(REPO, "PachariGame", "Assets", "Pachari", "Resources", "Sfx")

SR = 44100
VARIANTS = 3
TARGET_DB = -17.0       # loudness of each sound's loudest 100 ms, weighted like hearing
TAU = 2 * np.pi


# --- signal helpers -------------------------------------------------------------------------

def n_of(seconds):
    return max(1, int(seconds * SR))


def time(seconds):
    return np.arange(n_of(seconds)) / SR


def conv(a, b, n=None):
    """Convolution by FFT, cut to n samples."""
    n = n or len(a) + len(b) - 1
    size = 1 << int(np.ceil(np.log2(len(a) + len(b))))
    return np.fft.irfft(np.fft.rfft(a, size) * np.fft.rfft(b, size), size)[:n]


def spectral(x, gain_of_f):
    """Filters x by a gain curve over frequency."""
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(np.fft.rfft(x) * gain_of_f(np.maximum(f, 1.0)), len(x))


def band(x, lo, hi, order=2):
    return spectral(x, lambda f: 1 / np.sqrt(1 + (lo / f) ** (2 * order)) / np.sqrt(1 + (f / hi) ** (2 * order)))


def env(seconds, attack, decay, hold=0.0):
    """Attack, optional hold, exponential decay (decay = time constant in seconds)."""
    t = time(seconds)
    a = np.clip(t / max(attack, 1e-5), 0, 1)
    return a * np.exp(-np.maximum(t - attack - hold, 0) / decay)


def mix(seconds, *events):
    """Places (start time, sound, gain) events in a buffer."""
    out = np.zeros(n_of(seconds))
    for start, x, gain in events:
        i = int(start * SR)
        if i >= len(out): continue
        m = min(len(x), len(out) - i)
        out[i:i + m] += gain * x[:m]
    return out


# --- physical building blocks ---------------------------------------------------------------

def modal(freqs, taus, amps, seconds, rng):
    """Impulse response of a resonating object: damped sinusoids, one per mode."""
    t = time(seconds)
    freqs, taus, amps = map(np.asarray, (freqs, taus, amps))
    keep = freqs < SR * 0.45
    freqs, taus, amps = freqs[keep], taus[keep], amps[keep]
    phases = rng.uniform(0, TAU, len(freqs))
    out = np.zeros_like(t)
    for i in range(0, len(freqs), 8):
        f, d, a, p = (v[i:i + 8, None] for v in (freqs, taus, amps, phases))
        out += (a * np.exp(-t / d) * np.sin(TAU * f * t + p)).sum(0)
    return out


def material(kind, f0, count, rng, q=None, spread=None, tilt=None):
    """
    Mode frequencies, decay times and amplitudes for a material. Decay time = Q / (pi f):
    high Q rings, low Q thuds. 'tilt' sets how fast upper modes get quieter.
    """
    presets = {   # spread (top mode / f0), Q range, tilt
        "stone": (30, (10, 28), 0.35),
        "wood": (24, (22, 60), 0.5),
        "metal": (14, (500, 2200), 0.3),
        "glass": (10, (1200, 4000), 0.25),
        "flesh": (8, (2.5, 6), 0.9),
        "leaf": (12, (6, 15), 0.2),
    }
    s, qr, tl = presets[kind]
    spread, q, tilt = spread or s, q or qr, tilt if tilt is not None else tl
    f = f0 * np.exp(np.sort(rng.uniform(0, np.log(spread), count)))
    f[0] = f0
    qs = rng.uniform(*q, count)
    taus = qs / (np.pi * f)
    amps = rng.uniform(0.35, 1.0, count) * (f0 / f) ** tilt
    return f, taus, amps


def ratios_modes(f0, ratios, q, rng, tilt=0.4, twin=0.0015):
    """Modes at given frequency ratios (bells, bars, plates), each with a slightly detuned twin
    so it beats a little, as real metal does."""
    f, taus, amps = [], [], []
    for i, r in enumerate(ratios):
        for detune in (1.0, 1.0 + twin * rng.uniform(0.5, 1.5)):
            fr = f0 * r * detune
            qq = rng.uniform(*q) / (1 + 0.15 * i)
            f.append(fr); taus.append(qq / (np.pi * fr)); amps.append(rng.uniform(0.6, 1.0) / r ** tilt)
    return np.array(f), np.array(taus), np.array(amps)


def contact(ms, rng, grit=0.15):
    """The force of a hit over time: a smooth pulse ms long (shorter = harder = brighter),
    roughened a little with noise. Unit area, so hardness changes tone, not level."""
    n = max(2, int(ms / 1000 * SR))
    p = np.sin(np.linspace(0, np.pi, n)) ** 2
    p = p * (1 + grit * rng.standard_normal(n))
    return p / p.sum()


def strike(modes, ms, seconds, rng, grit=0.15):
    """An object hit once: its modes driven by a contact pulse."""
    return conv(contact(ms, rng, grit), modal(*modes, seconds, rng), n_of(seconds))


def pulses(times, amps, seconds):
    out = np.zeros(n_of(seconds))
    for t, a in zip(times, amps):
        i = int(t * SR)
        if 0 <= i < len(out): out[i] += a
    return out


def bubble(f0, seconds, rise=0.1, rng=None):
    """A bubble (van den Doel's model): rings at f0, decays faster the smaller it is, and
    glides up in pitch as it rises to the surface."""
    t = time(seconds)
    d = 0.043 * f0 + 0.0014 * f0 ** 1.5
    f = f0 * (1 + rise * d * t)
    return np.sin(TAU * np.cumsum(f) / SR) * np.exp(-d * t) * np.clip(t / 0.0008, 0, 1)


def crackle(seconds, rate, lo, hi, rng, size=1.3, q=(4, 12)):
    """Random tiny ticks (fat, embers, gravel): Poisson-timed, heavy-tailed sizes, each a short
    resonant ping in the band."""
    count = rng.poisson(rate * seconds)
    out = np.zeros(n_of(seconds))
    for _ in range(count):
        f = np.exp(rng.uniform(np.log(lo), np.log(hi)))
        tau = rng.uniform(*q) / (np.pi * f)
        L = n_of(min(6 * tau, 0.05))
        tt = np.arange(L) / SR
        ping = np.sin(TAU * f * tt) * np.exp(-tt / tau)
        a = min(rng.pareto(size) + 0.2, 6)
        i = rng.integers(0, max(1, len(out) - L))
        out[i:i + L] += a * ping
    return out


def swept(seconds, center, width, rng, hop=256, win=1024):
    """Noise through a band whose centre moves over time (whooshes, swings, bellows):
    center(t) gives Hz for t in 0-1; width is in octaves."""
    total = n_of(seconds)
    noise = rng.standard_normal(total + win)
    out = np.zeros(total + win)
    norm = np.zeros(total + win)
    window = np.hanning(win)
    f = np.fft.rfftfreq(win, 1 / SR)
    for start in range(0, total, hop):
        c = center(start / total)
        g = np.exp(-0.5 * (np.log2(np.maximum(f, 1) / c) / width) ** 2)
        frame = np.fft.irfft(np.fft.rfft(noise[start:start + win] * window) * g, win)
        out[start:start + win] += frame * window
        norm[start:start + win] += window ** 2
    return (out / np.maximum(norm, 1e-3))[:total]


def string(f0, seconds, rng, decay=0.5, pos=0.18, bright=1.2, drop=0.0, count=14):
    """A plucked string: harmonics shaped by where it was plucked, the high ones dying first,
    optionally sagging in pitch as the tension settles."""
    t = time(seconds)
    bend = 1 - drop * (1 - np.exp(-t / 0.04))
    out = np.zeros_like(t)
    for h in range(1, count + 1):
        fh = f0 * h * np.sqrt(1 + 0.0004 * h * h)
        if fh > SR * 0.45: break
        a = abs(np.sin(np.pi * h * pos)) / h ** bright
        out += a * np.sin(TAU * np.cumsum(fh * bend) / SR + rng.uniform(0, TAU)) * np.exp(-t * (1 + 0.6 * h) / decay)
    return out * np.clip(t / 0.001, 0, 1)


def stick_slip(seconds, rate, jitter, rng, swell=True):
    """A pulse train with wandering timing: the catch-and-release of friction (creaks, saws)."""
    times, t = [], 0.0
    while t < seconds:
        r = rate(t / seconds) if callable(rate) else rate
        t += (1 / r) * (1 + jitter * rng.standard_normal())
        times.append(t)
    amps = rng.uniform(0.5, 1.0, len(times))
    if swell:
        amps *= np.sin(np.pi * np.clip(np.array(times) / seconds, 0, 1)) ** 0.8
    return pulses(times, amps, seconds)


def fm_bell(f, seconds, ratio=1.4, index=2.5, decay=0.5):
    """A bell-like tone by frequency modulation; the brightness fades as it rings."""
    t = time(seconds)
    idx = index * np.exp(-t / 0.15)
    return np.sin(TAU * f * t + idx * np.sin(TAU * f * ratio * t)) * np.exp(-t / decay) * np.clip(t / 0.002, 0, 1)


def room(x, rng, wet=0.12, seconds=0.4, dark=3500):
    """A small stone room: a few early echoes and a decaying, darkening tail."""
    m = n_of(seconds)
    t = np.arange(m) / SR
    ir = rng.standard_normal(m) * np.exp(-t / (seconds / 6.9))
    ir[: n_of(0.008)] = 0
    for delay, g in [(0.011, 0.5), (0.017, 0.35), (0.026, 0.25)]:
        ir[n_of(delay)] += g * 8
    ir = spectral(ir, lambda f: 1 / (1 + (f / dark) ** 2))
    ir /= np.sqrt(np.sum(ir ** 2))
    return x + wet * conv(x, ir, len(x))


# --- the designs ----------------------------------------------------------------------------
# Each returns a mono signal; levels are evened out afterwards.

# Mining: a pickaxe on rock, chips flying.
def mining_pick(r, f0=420, ms=0.25, ring=0.25, ring_f=2900, chips=(4, 8), chip_gain=0.25, dust=0.04, seconds=0.55):
    hit = strike(material("stone", f0 * r.uniform(0.9, 1.1), 60, r), ms, 0.4, r, grit=0.4)
    clink = strike(ratios_modes(ring_f, [1, 1.47, 2.09, 2.8], (200, 500), r), 0.2, 0.3, r)
    events = [(0, hit, 1.0), (0, clink, ring)]
    for _ in range(r.integers(*chips)):
        chip = strike(material("stone", r.uniform(1500, 3200), 12, r), 0.15, 0.06, r)
        events.append((r.uniform(0.04, 0.32), chip, r.uniform(0.32, 1.0) * chip_gain))
    grit = band(r.standard_normal(n_of(0.3)), 1000, 5000) * env(0.3, 0.005, 0.06)
    events.append((0.005, grit, dust))
    return mix(seconds, *events)


# Woodcutting: an axe biting into a trunk.
def axe_chop(r, f0=160, seconds=0.45, ms=0.5, bite=0.06, fibre=0.04, chip=0.0):
    wood = strike(material("wood", f0 * r.uniform(0.9, 1.1), 70, r), ms, seconds, r, grit=0.4)
    blade = strike(ratios_modes(2200, [1, 1.6], (100, 250), r), 0.3, 0.1, r)
    fibres = band(r.standard_normal(n_of(0.1)), 800, 4000) * env(0.1, 0.002, 0.02)
    events = [(0, wood, 1.0), (0, blade, bite), (0.002, fibres, fibre)]
    if chip:
        flying = strike(material("wood", r.uniform(500, 800), 20, r), 0.4, 0.12, r)
        events.append((r.uniform(0.14, 0.22), flying, chip))
    return mix(seconds, *events)


def creak(r, f0=300, seconds=0.35, rate=70):
    drive = stick_slip(seconds, lambda u: rate * (1 + 0.4 * u), 0.15, r)
    return conv(drive, modal(*material("wood", f0, 40, r, q=(30, 60)), seconds, r), n_of(seconds))


# Fishing: a fish breaking the surface - a bloop and bubbles.
def bubbles(r, count, lo, hi, start, end, rise=0.1, gain=(0.2, 0.5)):
    return [(r.uniform(start, end), bubble(np.exp(r.uniform(np.log(lo), np.log(hi))), 0.15, rise), r.uniform(*gain))
            for _ in range(count)]


def fish_bloop(r, f0=280, count=5, lo=500, hi=1100, second=0.0, drips=0, seconds=0.45):
    events = [(0, bubble(f0 * r.uniform(0.9, 1.1), 0.3, 0.15), 1.0)] + bubbles(r, count, lo, hi, 0.03, 0.25)
    if second:
        events.append((0.09, bubble(second * r.uniform(0.9, 1.1), 0.3, 0.15), 0.8))
    for i in range(drips):
        events.append((0.3 + i * r.uniform(0.05, 0.09), bubble(r.uniform(900, 1600), 0.08, 0.35), 0.35 * 0.8 ** i))
    return mix(seconds, *events)


# Cooking: food sizzling in fat.
def sizzle(r, seconds=0.6, rate=300, lo=2000, hi=8000, hiss=0.08, pops=0):
    fat = crackle(seconds, rate, lo, hi, r)
    air = band(r.standard_normal(n_of(seconds)), lo * 1.5, hi * 1.1)
    shape = np.minimum(np.linspace(0, 1, n_of(seconds)) * 15, 1) * np.linspace(1, 0, n_of(seconds)) ** 1.5
    out = (fat * 0.4 + air * hiss) * shape
    if pops:
        spits = crackle(seconds, pops / seconds, 800, 3000, r, size=1.0, q=(3, 6))
        out = out + spits * 0.5 * shape
    return out


# Alchemy: liquid poured into a bottle, the pitch rising as it fills.
def alch_pour(r, seconds=0.6, f_start=400, f_end=1100, count=36, clink=0.0):
    events = []
    for i in range(count):
        u = i / count
        f = f_start + (f_end - f_start) * u + r.uniform(-60, 60)
        events.append((seconds * u + r.uniform(0, 0.015), bubble(f, 0.08, 0.2), r.uniform(0.2, 0.5)))
    flow = band(r.standard_normal(n_of(seconds + 0.05)), 400, 2500) * np.sin(np.pi * np.linspace(0, 1, n_of(seconds + 0.05)))
    events.append((0, flow, 0.04))
    if clink:
        glass = strike(ratios_modes(2300 * r.uniform(0.97, 1.03), GLASS, (1500, 3000), r), 0.2, 0.4, r)
        events.append((seconds + 0.06, glass, clink))
    return mix(seconds + (0.5 if clink else 0.15), *events)


GLASS = [1, 2.32, 4.25, 6.63]


# Smithing: hammer on anvil, with the ring kept short (Q sets how long the metal sings).
ANVIL = [1, 2.31, 2.92, 3.87, 4.65, 5.84, 6.9]


def anvil(r, f0=820, ms=0.25, seconds=0.7, q=(400, 900), hammer=0.3, tilt=0.4):
    ring = strike(ratios_modes(f0 * r.uniform(0.98, 1.02), ANVIL, q, r, tilt=tilt), ms, seconds, r)
    head = strike(material("metal", 600, 10, r, q=(150, 250)), ms, 0.2, r)
    return mix(seconds, (0, ring, 1.0), (0, head, hammer))


# Woodworking: carpentry.
def work_nail(r):
    """Hammering a nail home: the nail rings higher as it goes in, the last blow lands on wood."""
    events = []
    for i, (t, g) in enumerate([(0, 0.5), (0.15, 0.7), (0.3, 1.0)]):
        nail = strike(ratios_modes((1800 + 350 * i) * r.uniform(0.97, 1.03), [1, 2.76], (150, 300), r), 0.2, 0.15, r)
        board = strike(material("wood", 240 * r.uniform(0.95, 1.05), 50, r), 0.5, 0.3, r)
        events += [(t, nail, g * (0.5 if i < 2 else 0.2)), (t, board, g * (0.6 if i < 2 else 1.0))]
    return mix(0.65, *events)


def saw_stroke(r, seconds, rate):
    teeth = stick_slip(seconds, rate, 0.25, r)
    wood = conv(teeth, modal(*material("wood", 400, 40, r, q=(15, 30)), seconds, r), n_of(seconds))
    dust = band(r.standard_normal(n_of(seconds)), 2000, 6000) * np.sin(np.pi * np.linspace(0, 1, n_of(seconds)))
    return wood + 0.25 * dust * np.abs(wood).max()


def work_saw(r):
    """A hand saw: push, pull, push."""
    return mix(0.62, (0, saw_stroke(r, 0.17, 420), 1.0), (0.2, saw_stroke(r, 0.17, 360), 0.7),
               (0.4, saw_stroke(r, 0.17, 440), 0.9))


def work_chisel(r):
    """A mallet driving a chisel: a wooden tock, the blade biting, a chip falling."""
    mallet = strike(material("wood", 300 * r.uniform(0.95, 1.05), 40, r, q=(30, 50)), 0.8, 0.3, r)
    bite = crackle(0.05, 600, 1000, 5000, r, q=(2, 5)) * env(0.05, 0.001, 0.012)
    chip = strike(material("wood", r.uniform(700, 1000), 15, r), 0.3, 0.1, r)
    return mix(0.45, (0, mallet, 1.0), (0.003, bite, 0.4), (r.uniform(0.18, 0.26), chip, 0.25))


def work_plane(r):
    """A plane drawn along a board: a shaving curling off, then the plane lifting off."""
    s = 0.32
    shave = conv(band(r.standard_normal(n_of(s)), 800, 7000), modal(*material("wood", 500, 30, r, q=(8, 15)), 0.03, r), n_of(s))
    shape = np.sin(np.pi * np.linspace(0, 1, n_of(s))) ** 0.5 * (0.7 + 0.3 * np.sin(TAU * r.uniform(9, 13) * time(s)))
    lift = strike(material("wood", 600, 20, r), 0.4, 0.1, r)
    return mix(0.48, (0, shave * shape, 1.0), (s, lift, 0.5 * np.abs(shave).max() / max(np.abs(lift).max(), 1e-9)))


def work_planks(r):
    """A plank laid on the bench (it bounces once), then a second on top."""
    first = strike(material("wood", 140 * r.uniform(0.95, 1.05), 60, r, q=(30, 50)), 1.0, 0.35, r)
    second = strike(material("wood", 175 * r.uniform(0.95, 1.05), 60, r, q=(30, 50)), 0.9, 0.35, r)
    return mix(0.6, (0, first, 1.0), (0.07, first, 0.35), (0.24, second, 0.8))


# Herbalism: rustling through a bush.
def leaves(r, seconds, density=900, lo=900, hi=7000, shake=7.0, swell=0.5):
    """Leaves brushing each other: many tiny soft ticks over a faint airy bed, pulsing with the
    shaking hand."""
    t = time(seconds)
    bump = np.sin(np.pi * np.clip(t / seconds, 0, 1)) ** swell
    motion = 0.55 + 0.45 * np.sin(TAU * shake * t - np.pi / 2) if shake else 1.0
    ticks = crackle(seconds, density, lo, hi, r, size=1.6, q=(1.5, 4))
    bed = band(r.standard_normal(len(t)), lo, hi) * 0.25
    return (ticks + bed) * bump * motion


def herb_shake(r):
    return leaves(r, 0.45)


def herb_twig(r):
    snap = strike(material("leaf", 1500, 30, r), 0.1, 0.12, r, grit=1.0)
    rustle = leaves(r, 0.42)
    return mix(0.5, (0, rustle, 1.0), (0.17, snap, 0.4 * np.abs(rustle).max() / max(np.abs(snap).max(), 1e-9)))


def herb_brush(r):
    return leaves(r, 0.6, density=500, lo=600, hi=4500, shake=0, swell=1.2)


def herb_two_shakes(r):
    return mix(0.48, (0, leaves(r, 0.2, shake=0), 0.8), (0.24, leaves(r, 0.22, shake=0), 1.0))


def herb_falling(r):
    rustle = leaves(r, 0.35)
    peak = np.abs(rustle).max()
    events = [(0, rustle, 1.0)]
    for _ in range(r.integers(6, 10)):
        leaf = crackle(0.04, 120, 1000, 3000, r, size=2.0, q=(1.5, 3)) * env(0.04, 0.003, 0.01)
        events.append((r.uniform(0.3, 0.7), leaf, r.uniform(0.2, 0.45) * peak / max(np.abs(leaf).max(), 1e-9)))
    return mix(0.8, *events)


def peak1(x):
    """Scaled to a peak of 1, so layer gains in a mix mean what they say."""
    return x / max(np.abs(x).max(), 1e-9)


def tree_chop(r, swing=0.18, lo=300, hi=1100, f0=110, ms=0.6, whoosh_gain=0.35, canopy=0.0, chip=0.0,
              seconds=0.8, q=(25, 55), fibre=0.08, blade_gain=0.08):
    """An axe swung into a standing tree: the swing, then the blade biting into a big trunk
    that booms and shivers (optionally shaking the leaves above)."""
    body = seconds - swing
    trunk = strike(material("wood", f0 * r.uniform(0.92, 1.08), 80, r, q=q, tilt=0.6), ms, body, r, grit=0.4)
    blade = strike(ratios_modes(2000, [1, 1.6], (100, 250), r), 0.3, 0.1, r)
    fibres = band(r.standard_normal(n_of(0.08)), 800, 4000) * env(0.08, 0.002, 0.018)
    events = [(0, peak1(whoosh(r, swing, lo, hi)), whoosh_gain), (swing, peak1(trunk), 1.0),
              (swing, peak1(blade), blade_gain), (swing + 0.002, peak1(fibres), fibre)]
    if canopy:
        events.append((swing + 0.04, peak1(grass(r, 0.5, lo=1200, hi=6000, sway=6.0)), canopy))
    if chip:
        flying = strike(material("wood", r.uniform(500, 800), 20, r), 0.4, 0.12, r)
        events.append((swing + r.uniform(0.14, 0.22), peak1(flying), chip))
    return mix(seconds, *events)


def smith_hot(r, f0=820, ms=0.9, q=(300, 600), hammer=0.5, seconds=0.5, again=0.0):
    """Hammer on hot iron over the anvil: a soft blow (hot metal gives), a short ring."""
    blow = anvil(r, f0=f0, ms=ms, q=q, hammer=hammer, seconds=seconds)
    if not again:
        return blow
    return mix(seconds + 0.16, (0, peak1(anvil(r, f0=f0, ms=ms, q=q, hammer=hammer, seconds=seconds)), again),
               (0.16, peak1(blow), 1.0))


def anvil_strike(r, f0=700, count=40, spread=10, q=(400, 1000), tilt=0.25, ms=0.15, hammer=0.35, body=0.25,
                 seconds=0.6, tap=0.0, twins=True):
    """
    A hammer on an anvil: a dense cluster of inharmonic metal modes (each with a slightly
    detuned twin, so it shimmers) rather than one pitch, the high ones dying first; plus the
    hammer face's own ring and the dull weight of the anvil's mass. tap adds the light
    second tap a smith gives the anvil face between blows.
    """
    def blow(contact_ms):
        f, taus, a = material("metal", f0 * r.uniform(0.97, 1.03), count, r, q=q, spread=spread, tilt=tilt)
        twin = f * (1 + 0.002 * r.uniform(0.5, 1.5, len(f)))
        modes = (np.r_[f, twin], np.r_[taus, taus], np.r_[a, a * 0.7]) if twins else (f, taus, a)
        ring = strike(modes, contact_ms, seconds, r)
        face = strike(material("metal", 2400, 12, r, q=(150, 300)), contact_ms, 0.15, r)
        mass = strike(material("metal", 180, 8, r, q=(40, 80)), 1.0, 0.2, r)
        return mix(seconds, (0, peak1(ring), 1.0), (0, peak1(face), hammer), (0, peak1(mass), body))
    if not tap:
        return blow(ms)
    return mix(seconds + 0.14, (0, blow(ms), 1.0), (0.14, blow(ms * 0.8), tap))


def grass(r, seconds=0.45, lo=1500, hi=7000, sway=8.0, swell=1.0, soft=0.0):
    """
    Grass brushed lightly: smooth airy noise only (no ticks, so nothing crunchy), its
    loudness drifting as the blades sway and part. soft tilts the noise darker (0 = white,
    1 = pink), which takes the grain out of it.
    """
    t = time(seconds)
    blades = spectral(r.standard_normal(len(t)),
                      lambda f: 1 / np.sqrt(1 + (lo / f) ** 2) / (1 + (f / hi) ** 4) * (lo / np.maximum(f, lo)) ** (0.5 * soft))
    drift = band(r.standard_normal(len(t) + SR // 4), 1.0, sway)[: len(t)]
    drift = 0.55 + 0.45 * drift / max(np.abs(drift).max(), 1e-9)
    bump = np.sin(np.pi * np.clip(t / seconds, 0, 1)) ** swell
    return blades * drift * bump


def v(fn, **kw):
    """A design: fn with some settings changed."""
    return lambda r: fn(r, **kw)


# Melee
BAR = [1, 2.76, 5.40, 8.93]


def melee_clash(r):
    blade = strike(ratios_modes(1300 * r.uniform(0.97, 1.03), BAR, (600, 1500), r), 0.2, 0.7, r)
    scrape = band(r.standard_normal(n_of(0.08)), 2000, 6000) * env(0.08, 0.002, 0.02)
    return mix(0.75, (0, blade, 1.0), (0.005, scrape, 0.1))


def body_hit(r, f0=140):
    thud = strike(material("flesh", f0 * r.uniform(0.9, 1.1), 15, r), 3.0, 0.3, r)
    cloth = band(r.standard_normal(n_of(0.08)), 300, 2000) * env(0.08, 0.002, 0.015)
    return mix(0.3, (0, thud, 1.0), (0, cloth, 0.12))


def whoosh(r, seconds=0.18, lo=400, hi=1500):
    shape = np.sin(np.pi * np.linspace(0, 1, n_of(seconds)) ** 0.8) ** 2
    return swept(seconds, lambda u: lo + (hi - lo) * u, 0.5, r) * shape


def melee_blunt(r):
    return body_hit(r)


def melee_swing_hit(r):
    return mix(0.5, (0, whoosh(r), 0.5), (0.17, body_hit(r), 1.0))


def melee_slash(r):
    shing = strike(ratios_modes(2500, BAR[:3], (200, 400), r), 0.4, 0.4, r)
    return mix(0.5, (0, whoosh(r, 0.15, 800, 2500), 0.6), (0.08, shing, 0.35))


def melee_combo(r):
    clank = strike(ratios_modes(1600, BAR[:3], (300, 600), r), 0.3, 0.3, r)
    return mix(0.5, (0, body_hit(r, 160), 0.6), (0.12, body_hit(r, 135), 1.0), (0.12, clank, 0.15))


# Ranged
def arrow_thunk(r, f0=300):
    target = strike(material("wood", f0 * r.uniform(0.92, 1.08), 40, r, q=(20, 40)), 0.3, 0.25, r)
    t = time(0.2)
    quiver = np.sin(TAU * 38 * t) * np.sin(TAU * 520 * t) * np.exp(-t / 0.05)
    return mix(0.3, (0, target, 1.0), (0.005, quiver, 0.06))


def bow_twang(r):
    return string(110 * r.uniform(0.95, 1.05), 0.35, r, decay=0.25, pos=0.5, bright=1.6, drop=0.03)


def ranged_bow(r):
    return mix(0.6, (0, bow_twang(r), 0.6), (0.22, arrow_thunk(r), 1.0))


def ranged_whoosh(r):
    fly = swept(0.25, lambda u: 2000 - 1200 * u, 0.5, r) * np.sin(np.pi * np.linspace(0, 1, n_of(0.25))) ** 2
    return mix(0.35, (0, bow_twang(r), 0.25), (0.03, fly, 0.9))


def ranged_crossbow(r):
    latch = strike(material("metal", 2500, 8, r, q=(60, 120)), 0.1, 0.06, r)
    twang = string(180, 0.2, r, decay=0.12, pos=0.5, bright=1.3)
    return mix(0.45, (0, latch, 0.4), (0.01, twang, 0.6), (0.15, arrow_thunk(r, 260), 1.0))


def ranged_target(r):
    straw = strike(material("flesh", 180, 30, r, q=(5, 10), spread=15), 1.0, 0.2, r)
    rust = band(r.standard_normal(n_of(0.1)), 1000, 5000) * env(0.1, 0.002, 0.02)
    t = time(0.25)
    quiver = np.sin(TAU * 34 * t) * np.sin(TAU * 480 * t) * np.exp(-t / 0.07)
    return mix(0.35, (0, straw, 1.0), (0, rust, 0.08), (0.005, quiver, 0.05))


def ranged_sling(r):
    s = 0.3
    spin = swept(s, lambda u: 700 + 300 * np.sin(TAU * 2 * u), 0.5, r) * (0.5 + 0.5 * np.sin(TAU * 7 * time(s))) * np.linspace(0.3, 1, n_of(s))
    clack = strike(material("stone", 600, 30, r), 0.3, 0.2, r)
    return mix(0.55, (0, spin, 0.4), (s, clack, 1.0))


# Magic
def magic_arcane(r):
    events = [(i * 0.06, fm_bell(440 * 2 ** (m / 12), 0.6, 1.4, 2.0, 0.35), 1.0 - 0.1 * i)
              for i, m in enumerate([0, 3, 7, 12])]
    events.append((0.02, crackle(0.6, 40, 3000, 7000, r, q=(40, 80)) * env(0.6, 0.02, 0.25), 0.15))
    return mix(0.8, *events)


def magic_fire(r):
    whoosh_ = swept(0.5, lambda u: 200 + 700 * u, 0.9, r) * env(0.5, 0.06, 0.15)
    embers = crackle(0.5, 60, 800, 4000, r) * env(0.5, 0.05, 0.2)
    rumble = band(r.standard_normal(n_of(0.5)), 50, 200) * env(0.5, 0.05, 0.2)
    return mix(0.6, (0, whoosh_, 1.0), (0.05, embers, 0.3), (0, rumble, 0.6))


def magic_ice(r):
    events = []
    for _ in range(20):
        f = np.exp(r.uniform(np.log(2000), np.log(6000)))
        events.append((r.uniform(0, 0.4), strike(ratios_modes(f, GLASS[:3], (1500, 3000), r), 0.1, 0.25, r), r.uniform(0.1, 0.4)))
    chill = band(r.standard_normal(n_of(0.5)), 4000, 10000) * np.sin(np.pi * np.linspace(0, 1, n_of(0.5)))
    return mix(0.65, (0, chill, 0.02), *events)


def magic_zap(r):
    s = 0.25
    t = time(s)
    f = 90 * (1 + 0.05 * r.standard_normal(len(t)).cumsum() / np.sqrt(len(t)))
    saw = 2 * ((np.cumsum(f) / SR) % 1) - 1
    gate = (band(r.standard_normal(len(t)), 10, 60) > 0).astype(float)
    buzz = band(saw * (0.4 + 0.6 * gate), 200, 4000) * env(s, 0.005, 0.08)
    sparks = crackle(s, 120, 2000, 8000, r, q=(2, 4)) * env(s, 0.002, 0.06)
    return mix(0.35, (0, buzz, 0.6), (0, sparks, 0.4))


def magic_dark(r):
    s = 0.7
    t = time(s)
    tone = sum(np.sin(TAU * f * t) for f in (146.8, 148.3, 220.6)) * np.sin(np.pi * np.clip(t / s, 0, 1)) ** 1.5
    swell = band(r.standard_normal(len(t)), 200, 1200) * (t / s) ** 3
    thump = strike(material("flesh", 130, 10, r), 3.0, 0.3, r)
    return mix(0.95, (0, tone, 0.4), (0, swell, 0.15), (s - 0.02, thump, 0.8))


# Defence
def defence_wood(r):
    boards = strike(material("wood", 150 * r.uniform(0.92, 1.08), 70, r, q=(20, 40)), 1.0, 0.35, r)
    leather = band(r.standard_normal(n_of(0.06)), 400, 2500) * env(0.06, 0.002, 0.012)
    return mix(0.4, (0, boards, 1.0), (0, leather, 0.05))


PLATE = [1, 1.59, 2.14, 2.3, 2.65, 2.92, 3.16, 3.5]


def defence_clang(r):
    return strike(ratios_modes(380 * r.uniform(0.97, 1.03), PLATE, (300, 800), r), 0.4, 0.8, r)


def defence_parry(r):
    s = 0.22
    drive = stick_slip(s, lambda u: 600 - 300 * u, 0.3, r)
    scrape = conv(drive, modal(*ratios_modes(1500, BAR, (300, 600), r), s, r), n_of(s))
    ring = strike(ratios_modes(1500, BAR, (600, 1200), r), 0.2, 0.5, r)
    return mix(0.7, (0, scrape, 0.5), (s, ring, 0.5))


def defence_rattle(r):
    events = [(0, strike(material("flesh", 120, 12, r), 2.5, 0.25, r), 0.8)]
    for _ in range(25):
        f = r.uniform(3000, 7000)
        events.append((abs(r.normal(0.04, 0.06)), strike(material("metal", f, 4, r, q=(20, 40)), 0.08, 0.03, r), r.uniform(0.05, 0.2)))
    return mix(0.4, *events)


def defence_heavy(r):
    thud = strike(material("flesh", 120, 15, r, q=(3, 8)), 3.0, 0.4, r)
    boards = strike(material("wood", 130, 40, r), 1.5, 0.3, r)
    return room(mix(0.5, (0, thud, 1.0), (0, boards, 0.5)), r, wet=0.35, seconds=0.6)


# Hunting: a bow loosed, the arrow landing with a soft, fleshy thud, and the brush stirring.
def hunt_shot(r, thud_f=140, rustle=0.25):
    hit = strike(material("flesh", thud_f * r.uniform(0.9, 1.1), 15, r, q=(3, 8)), 2.0, 0.3, r)
    brush = leaves(r, 0.3, density=700, lo=900, hi=5000, shake=6.0, swell=0.8)
    return mix(0.75, (0, bow_twang(r), 0.45), (0.2, hit, 1.0), (0.24, brush, rustle))


def hunt_snare(r):
    snap = strike(material("wood", 900, 20, r, q=(15, 30)), 0.2, 0.08, r)
    brush = leaves(r, 0.4, density=900, lo=900, hi=6000, shake=9.0, swell=0.5)
    return mix(0.6, (0, snap, 0.6), (0.02, brush, 0.5))


# Leatherworking: an awl punched through hide, then the waxed thread drawn tight.
def thread_pull(r, seconds=0.22, lo=1500, hi=5000):
    drive = stick_slip(seconds, lambda u: 260 + 200 * u, 0.4, r)
    rasp = band(drive, lo, hi) * env(seconds, 0.04, seconds * 0.5)
    hiss = band(r.standard_normal(n_of(seconds)), 2000, 7000) * env(seconds, 0.05, seconds * 0.4)
    return rasp + 0.3 * hiss


def leather_stitch(r, punch_f=220, pull=0.5):
    punch = strike(material("flesh", punch_f * r.uniform(0.92, 1.08), 18, r, q=(4, 10)), 1.2, 0.18, r)
    return mix(0.55, (0, punch, 1.0), (0.16, thread_pull(r), pull))


def leather_two_pulls(r):
    return mix(0.6, (0, thread_pull(r, 0.2), 0.8), (0.28, thread_pull(r, 0.24, 1300, 4500), 1.0))


# Each skill's designs, in the order of its options file.
DESIGNS = {
    # pickaxe on rock: as picked, deeper rock, brighter rock, more pick clink, crumblier
    "mining": [v(mining_pick), v(mining_pick, f0=300, ms=0.3, ring=0.2, chips=(6, 10)),
               v(mining_pick, f0=560, ms=0.18, ring=0.15, chips=(3, 6)),
               v(mining_pick, ring=0.5, ring_f=3300, chips=(2, 4), chip_gain=0.18),
               v(mining_pick, ms=0.45, chips=(8, 13), chip_gain=0.2, dust=0.1, seconds=0.65)],
    # an axe swung into a standing tree (picked: little echo), with the axe - its swing and its
    # blade - turned down by steps so the tree carries the sound
    "woodcutting": [v(tree_chop, q=(12, 28), seconds=0.6, whoosh_gain=0.22, blade_gain=0.05),
                    v(tree_chop, q=(12, 28), seconds=0.6, whoosh_gain=0.15, blade_gain=0.035),
                    v(tree_chop, q=(12, 28), seconds=0.6, whoosh_gain=0.1, blade_gain=0.025)],
    # bloop: as picked, deeper, higher with more bubbles, a double bloop, with drips after
    "fishing": [v(fish_bloop), v(fish_bloop, f0=200, count=3, lo=400, hi=900),
                v(fish_bloop, f0=360, count=8, lo=600, hi=1400), v(fish_bloop, second=340, seconds=0.55),
                v(fish_bloop, drips=4, seconds=0.75)],
    # sizzle: as picked, short and punchy, softer, long and gentle, with spits of fat
    "cooking": [v(sizzle), v(sizzle, seconds=0.4, rate=400), v(sizzle, lo=1500, hi=6000, hiss=0.05),
                v(sizzle, seconds=0.85, rate=200), v(sizzle, pops=5)],
    # hammer on anvil with a clear ring: fewer, cleaner tones (no shimmering twins, which
    # smeared into an echo) that ring on, and no cave echo. Clear ring, shorter ring, bright
    # ting, ting-ting (blow and a light tap), heavier anvil
    "smithing": [v(anvil_strike, count=10, twins=False, q=(900, 2200), seconds=1.0),
                 v(anvil_strike, count=10, twins=False, q=(600, 1300), seconds=0.7),
                 v(anvil_strike, f0=1000, count=8, twins=False, q=(1000, 2500), tilt=0.15, ms=0.12, seconds=1.1),
                 v(anvil_strike, count=10, twins=False, q=(900, 2200), seconds=0.9, tap=0.35),
                 v(anvil_strike, f0=600, count=12, twins=False, q=(700, 1600), body=0.4, seconds=0.9)],
    # carpentry: nail hammered home, hand saw, mallet and chisel, plane, planks on the bench
    "woodworking": [work_nail, work_saw, work_chisel, work_plane, work_planks],
    # pouring: as picked, quick, big bottle, small vial, pour then a clink of the stopper
    "alchemy": [v(alch_pour), v(alch_pour, seconds=0.4, count=26), v(alch_pour, seconds=0.7, f_start=300, f_end=800, count=40),
                v(alch_pour, seconds=0.45, f_start=600, f_end=1500, count=28), v(alch_pour, clink=0.15)],
    # grass brushed lightly, all softer takes on the picked option 2: soft brush, softer still,
    # gentle swish, two soft swishes, long soft sway
    "herbalism": [v(grass, seconds=0.5, lo=900, hi=3500, sway=4.0, soft=1.0),
                  v(grass, seconds=0.5, lo=700, hi=2800, sway=3.0, soft=1.0),
                  v(grass, seconds=0.4, lo=1000, hi=4000, sway=4.0, swell=1.5, soft=0.8),
                  lambda r: mix(0.5, (0, grass(r, 0.22, 900, 3500, 3.0, 1.2, 1.0), 0.8),
                                (0.24, grass(r, 0.25, 900, 3500, 3.0, 1.2, 1.0), 1.0)),
                  v(grass, seconds=0.7, lo=800, hi=3000, sway=2.5, swell=2.0, soft=1.0)],
    "melee": [melee_clash, melee_blunt, melee_swing_hit, melee_slash, melee_combo],
    "ranged": [ranged_bow, ranged_whoosh, ranged_crossbow, ranged_target, ranged_sling],
    "magic": [magic_arcane, magic_fire, magic_ice, magic_zap, magic_dark],
    "defence": [defence_wood, defence_clang, defence_parry, defence_rattle, defence_heavy],
    # bow, thud and rustle: as made, a deeper thud, more brush, a snare snapping shut
    "hunting": [hunt_shot, v(hunt_shot, thud_f=110), v(hunt_shot, rustle=0.5), hunt_snare],
    # awl through hide then the thread drawn: as made, a lighter punch, two pulls
    "leatherworking": [leather_stitch, v(leather_stitch, punch_f=300, pull=0.7), leather_two_pulls],
}

SKILL_CHOICE = {"mining": 5, "woodcutting": 3, "fishing": 3, "cooking": 4, "smithing": 2,
                "woodworking": 2, "alchemy": 3, "herbalism": 3}
# skill id -> 1-based design number the game uses; unlisted skills use 1

TRIM_DB = {"herbalism": -5}     # skills meant to sit quieter than the rest
ROOM_WET = {"woodcutting": 0.03, "herbalism": 0.04, "smithing": 0.02}   # less cave echo where it muddies the sound


# --- finishing and output -------------------------------------------------------------------

def finish(x, rng, trim_db=0.0, wet=0.12):
    x = room(x, rng, wet=wet)
    x = spectral(x, lambda f: 1 / np.sqrt(1 + (35 / f) ** 4) / np.sqrt(1 + (f / 14000) ** 4))
    x -= np.mean(x)
    # Level by the loudest 100 ms, weighted like hearing (little below 200 Hz, a touch more at
    # 2-5 kHz), so a low thud and a bright clink come out equally loud.
    heard = spectral(x, lambda f: (f / np.sqrt(f * f + 200 ** 2)) ** 2 * (1 + 0.4 * np.exp(-0.5 * np.log2(f / 3500) ** 2)))
    w = n_of(0.1)
    rms = np.sqrt(np.convolve(heard ** 2, np.ones(w) / w, mode="valid").max()) if len(x) > w else np.sqrt(np.mean(heard ** 2))
    gain = 10 ** ((TARGET_DB + trim_db) / 20) / max(rms, 1e-9)
    x *= min(gain, 0.89 / max(np.abs(x).max(), 1e-9))     # never pushed past -1 dB peak
    x = 0.95 * np.tanh(x / 0.95)
    f = n_of(0.03)
    x[-f:] *= np.linspace(1, 0, f)
    return x.astype(np.float32)


def render(skill, design, take):
    seed = sum(map(ord, skill)) * 100 + design * 10 + take
    rng = np.random.default_rng(seed)
    return finish(DESIGNS[skill][design - 1](rng), np.random.default_rng(seed + 7), TRIM_DB.get(skill, 0.0),
                  ROOM_WET.get(skill, 0.12))


def write(path, x):
    aud.Sound.buffer(x.reshape(-1, 1).astype(np.float32), SR).write(
        path, rate=SR, channels=aud.CHANNELS_MONO, format=aud.FORMAT_FLOAT32,
        container=aud.CONTAINER_OGG, codec=aud.CODEC_VORBIS, bitrate=96000)


def options(folder, skills=None):
    """One file per skill (all, or the ones named): every design in order, 1.2 s apart."""
    os.makedirs(folder, exist_ok=True)
    gap = np.zeros(n_of(1.2), np.float32)
    report = {}
    for skill, designs in DESIGNS.items():
        if skills and skill not in skills: continue
        parts = []
        for d in range(1, len(designs) + 1):
            x = render(skill, d, 1)
            parts += [x, gap]
            report[f"{skill}{d}"] = round(len(x) / SR, 2)
        write(os.path.join(folder, f"{skill}_options.ogg"), np.concatenate(parts))
    return report


def build(only=None):
    """Writes every skill's takes, or only the skills named (SFX_ONLY = [...] before exec)."""
    os.makedirs(OUT_DIR, exist_ok=True)
    for skill in DESIGNS:
        if only and skill not in only: continue
        for v in range(1, VARIANTS + 1):
            write(os.path.join(OUT_DIR, f"{skill}_{v}.ogg"), render(skill, SKILL_CHOICE.get(skill, 1), v))
    return {"skills": len(DESIGNS), "files": len(DESIGNS) * VARIANTS}


if __name__ == "__main__":
    result = options(SFX_OPTIONS_DIR) if globals().get("SFX_OPTIONS_DIR") else build(globals().get("SFX_ONLY"))
