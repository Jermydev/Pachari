"""
Pachari's small sounds: the loom, the level up and the cues for moments and clicks (Scripts/Audio/PlaceholderCues.cs
names them), and the fanfare of reaching level 99. They take the place of the plain tones the game made before.

The action sounds that were chosen by ear stay in build_sfx.py; this script borrows its physics (wood, metal, leather,
bubbles) and the instruments of the songs (Art/Music/build_songs.py), so everything sounds like one world: knocks on
wood, coins in a pouch, paper, a harp. Nothing here is bright: every sound is cut softly above 5 kHz.

Levels are set by each sound's loudest 100 ms: LOUD below, in dB under the action sounds.

Needs numpy and ffmpeg (with libvorbis) on the path. Blender's own Python will do:
    python build_cues.py [name ...] [--out folder]
Writes Resources/Sfx/<name>_<take>.ogg and Resources/Moments/level99.ogg.
"""
import importlib.util
import os
import subprocess
import sys
import types
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
RESOURCES = os.path.join(os.path.dirname(os.path.dirname(HERE)), "PachariGame", "Assets", "Pachari", "Resources")


def borrow(name, *path):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, *path))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


sys.modules.setdefault("aud", types.ModuleType("aud"))      # build_sfx writes with Blender's library, which is not needed here
fx = borrow("build_sfx", "build_sfx.py")
songs = borrow("build_songs", "..", "Music", "build_songs.py")
from_fx = fx.mix, fx.strike, fx.material, fx.env, fx.band, fx.n_of, fx.peak1
mix, strike, material, env, band, n_of, peak1 = from_fx
SR = fx.SR


def write(path, x, sr, quality):
    """One sound as an Ogg Vorbis file, the same bytes on every run."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    channels = 1 if x.ndim == 1 else x.shape[1]
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(sr), "-ac", str(channels), "-i", "-", "-map_metadata", "-1",
                    "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", str(quality), path],
                   input=x.astype("<f4").tobytes(), check=True)


# --- the things that make the sounds --------------------------------------------------------

def wood(r, f, ms=1.0, seconds=0.25, q=(14, 26)):
    """A knock on a piece of wood this big (f is its lowest tone)."""
    return peak1(strike(material("wood", f * r.uniform(0.97, 1.03), 26, r, q=q, spread=9, tilt=0.8), ms, seconds, r, grit=0.1))


def coin(r, f=2300, ms=0.5, seconds=0.35):
    """A coin touching another: a few clear tones, dulled by the hand around them."""
    return peak1(strike(fx.ratios_modes(f * r.uniform(0.94, 1.06), [1, 1.52, 2.21], (130, 330), r, tilt=1.3), ms, seconds, r))


def cloth(r, seconds, lo=300, hi=2200, swell=1.3):
    """Cloth, leather or a sack moving: soft air and no grain."""
    return peak1(fx.grass(r, seconds, lo, hi, 9.0, swell, 1.0))


def thud(r, f=110, seconds=0.22):
    return peak1(strike(material("flesh", f * r.uniform(0.95, 1.05), 12, r, q=(3, 6)), 3.0, seconds, r))


def paper(r, seconds, up=True):
    sweep = (lambda u: 900 + 1500 * u) if up else (lambda u: 2200 - 1400 * u)
    return peak1(fx.swept(seconds, sweep, 0.7, r) * np.sin(np.pi * np.linspace(0, 1, n_of(seconds)) ** (0.7 if up else 0.5)) ** 1.5)


def harp(note, length=0.5):
    """A plucked string, softer and shorter than in the songs."""
    songs.rng = np.random.default_rng(int(note) + 5)        # the same string sounds the same in every take
    songs._plucks.clear()
    x = songs.pluck(note, length + 0.8, 3600, 0.997, False)
    return peak1(x * np.exp(-np.arange(len(x)) / SR / (0.2 + 0.35 * length)))


def mallet(note, seconds=0.5, decay=0.14):
    """A wooden bar struck softly (a marimba): round, warm, quickly gone."""
    t, f = fx.time(seconds), songs.hz(note)
    x = np.sin(fx.TAU * f * t) * np.exp(-t / decay) + 0.22 * np.sin(fx.TAU * f * 3.93 * t) * np.exp(-t / (decay * 0.22))
    return peak1(x * np.clip(t / 0.003, 0, 1))


def glow(note, seconds=0.9, decay=0.3):
    """A soft bell without its sharp start."""
    t, f = fx.time(seconds), songs.hz(note)
    x = (np.sin(fx.TAU * f * t) + 0.35 * np.sin(fx.TAU * f * 2.003 * t) * np.exp(-t / 0.12)) * np.exp(-t / decay)
    return peak1(x * np.clip(t / 0.012, 0, 1) ** 1.5)


def key(take):
    """Tunes move a little from take to take."""
    return (0, 2, -2, 4)[(take - 1) % 4]


# --- work -----------------------------------------------------------------------------------

def weaving(r, take):
    """A loom: the shuttle slides across, then the beam taps the thread home."""
    slide = 0.17 + 0.02 * (take % 3)
    run = fx.swept(slide, lambda u: 700 + 500 * u, 0.6, r) * np.sin(np.pi * np.linspace(0, 1, n_of(slide)) ** 0.9) ** 1.2
    stop = wood(r, 420, 0.9, 0.12)
    beat = wood(r, 170, 1.8, 0.28)
    frame = wood(r, 250, 1.4, 0.2)
    at = slide + 0.10
    again = [(at + 0.13, beat, 0.45), (at + 0.135, frame, 0.2)] if take % 2 == 0 else []
    return mix(0.75, (0, peak1(run), 0.4), (slide, stop, 0.4), (at, beat, 1.0), (at + 0.006, frame, 0.5), *again)


def levelup(r, take):
    """Three harp steps up and a warm note under them."""
    k = key(take)
    steps = {1: (60, 64, 67, 72), 2: (60, 65, 69, 72), 3: (55, 60, 64, 72)}[(take - 1) % 3 + 1]
    events = [(i * 0.085, harp(n + k, 0.4), g) for i, (n, g) in enumerate(zip(steps, (0.7, 0.75, 0.8, 1.0)))]
    events += [(0.0, mallet(steps[0] + k - 12, 0.6, 0.22), 0.5), (0.255, glow(steps[-1] + k, 1.0, 0.3), 0.35)]
    return mix(1.35, *events)


# --- moments --------------------------------------------------------------------------------

def raredrop(r, take):
    """Something glints: two bars and a soft bell, rising."""
    k = key(take)
    return mix(1.1, (0, mallet(74 + k), 0.7), (0.09, mallet(78 + k), 0.75), (0.18, mallet(81 + k), 0.8), (0.18, glow(81 + k, 0.9, 0.28), 0.6),
               (0.30, glow(86 + k, 0.8, 0.22), 0.22))


def questdone(r, take):
    """The stamp comes down on the contract, then a small tune on the harp."""
    k = key(take)
    tune = [(0.20, 67), (0.33, 72), (0.46, 76)] if take % 2 else [(0.20, 64), (0.33, 67), (0.46, 72)]
    return mix(1.45, (0, wood(r, 180, 1.6), 0.55), (0, thud(r, 120), 0.35), (0.06, paper(r, 0.1), 0.06),
               *[(t, harp(n + k, 0.5), 0.85) for t, n in tune], (0.46, harp(tune[-1][1] + k - 12, 0.6), 0.5))


def coins(r, take):
    """Selling: a few coins drop into a pouch."""
    events = [(0, cloth(r, 0.16), 0.22)]
    t = 0.02
    for i in range(r.integers(4, 6)):
        events.append((t, coin(r, r.uniform(1900, 2900), 0.5, 0.22), (1.0, 0.75, 0.85, 0.6, 0.5)[i]))
        t += r.uniform(0.045, 0.085)
    events.append((t, thud(r, 170, 0.12), 0.3))
    return mix(0.6, *events)


def buy(r, take):
    """Buying: one coin laid on the counter, and the goods pushed over."""
    return mix(0.5, (0, wood(r, 330, 1.2, 0.15), 0.6), (0.004, coin(r, 2100, 0.6, 0.25), 0.6), (0.10, coin(r, 2500, 0.6, 0.2), 0.35), (0.17, cloth(r, 0.2, 250, 1500), 0.3))


def hit(r, take):
    """A blow lands: short and dull, because it is heard all the time."""
    return mix(0.28, (0, thud(r, 125 + 12 * (take % 3)), 1.0), (0, cloth(r, 0.07, 400, 1800), 0.22))


def block(r, take):
    """A shield takes it: boards, with a little of the iron rim."""
    rim = peak1(strike(fx.ratios_modes(760 * r.uniform(0.95, 1.05), fx.PLATE[:4], (40, 90), r, tilt=1.0), 0.8, 0.25, r))
    return mix(0.35, (0, wood(r, 190, 1.4, 0.25), 1.0), (0.002, rim, 0.32))


def fall(r, take):
    """Defeated: the body falls, two low strings go down. No drama."""
    k = key(take) // 2
    return mix(1.5, (0, thud(r, 85, 0.35), 0.8), (0.11, thud(r, 100, 0.2), 0.4), (0.22, harp(55 + k, 0.6), 0.75), (0.48, harp(51 + k, 0.8), 0.8), (0.48, harp(43 + k, 0.8), 0.5))


def harvest(r, take):
    """The crop is pulled, shaken and dropped into the basket."""
    pull = peak1(fx.grass(r, 0.22, 900, 3300, 7.0, 0.9, 1.0))
    shake = peak1(fx.grass(r, 0.16, 800, 2800, 12.0, 1.0, 1.0))
    return mix(0.7, (0, pull, 0.6), (0.24, shake, 0.35), (0.38, thud(r, 160, 0.15), 0.7), (0.385, wood(r, 380, 2.0, 0.12), 0.16), (0.40, mallet(67 + key(take), 0.3, 0.09), 0.3))


def error(r, take):
    """No: two dull knocks, the second lower. Never sharp, it is not a scolding."""
    return mix(0.36, (0, wood(r, 260, 2.2, 0.13, q=(7, 12)), 0.8), (0.11, wood(r, 205, 2.4, 0.16, q=(7, 12)), 1.0))


def legendary(r, take):
    """A golden moment: a deep bell, a run over the harp and a glow that stays."""
    k = key(take)
    run = [60, 64, 67, 72, 76, 79, 84]
    events = [(0, glow(48 + k, 1.8, 0.7), 0.8), (0, thud(r, 70, 0.4), 0.3)]
    events += [(0.05 + i * 0.065, harp(n + k, 0.6), 0.5 + 0.05 * i) for i, n in enumerate(run)]
    events += [(0.50, glow(n + k, 1.35, 0.5), g) for n, g in ((72, 0.6), (76, 0.45), (79, 0.4), (84, 0.25))]
    return mix(1.92, *events)


def tradedone(r, take):
    """Hands are shaken on it."""
    k = key(take)
    return mix(1.2, (0, thud(r, 150, 0.14), 0.5), (0.0, cloth(r, 0.12), 0.2), (0.12, harp(60 + k, 0.5), 0.7), (0.14, harp(67 + k, 0.5), 0.7), (0.27, harp(72 + k, 0.6), 0.9))


def claim(r, take):
    """A reward in the hand: a coin and two steps up."""
    k = key(take)
    return mix(0.95, (0, coin(r, 2200, 0.6, 0.2), 0.35), (0.03, mallet(72 + k), 0.8), (0.12, mallet(79 + k), 0.9), (0.12, glow(79 + k, 0.7, 0.2), 0.35))


def donate(r, take):
    """A sack set down on boards for the town."""
    return mix(0.75, (0, thud(r, 120, 0.2), 0.8), (0.004, wood(r, 170, 2.0, 0.2), 0.5), (0.05, cloth(r, 0.22, 250, 1600), 0.3), (0.22, mallet(64 + key(take), 0.4, 0.12), 0.45))


def special(r, take):
    """A special attack goes off: a swing that rises and one bright step at its end."""
    k = key(take)
    swing = fx.swept(0.2, lambda u: 500 + 1300 * u ** 1.5, 0.8, r) * np.sin(np.pi * np.linspace(0, 1, n_of(0.2)) ** 1.6) ** 1.3
    return mix(0.75, (0, peak1(swing), 0.75), (0.15, mallet(67 + k, 0.35, 0.1), 0.6), (0.19, harp(74 + k, 0.3), 0.75), (0.15, thud(r, 130, 0.14), 0.5))


def bossmove(r, take):
    """A boss strikes the ground: deep, with stones rolling after it."""
    events = [(0, thud(r, 62, 0.45), 1.0), (0, thud(r, 95, 0.3), 0.6), (0.004, cloth(r, 0.3, 200, 1000, 0.6), 0.35)]
    events += [(0.12 + 0.07 * i + r.uniform(0, 0.03), wood(r, r.uniform(260, 420), 1.4, 0.07, q=(5, 9)), 0.22 * 0.75 ** i) for i in range(4)]
    return mix(0.8, *events)


def golden(r, take):
    """A golden enemy steps out: coins glint, and small bells go up after them."""
    k = key(take)
    events = [(0, coin(r, 2300, 0.6, 0.25), 0.35), (0.05, coin(r, 2750, 0.5, 0.2), 0.25)]
    events += [(0.08 + 0.085 * i, glow(n + k, 0.9, 0.24), 0.75 - 0.08 * i) for i, n in enumerate((72, 76, 79, 84))]
    events += [(0.08 + 0.085 * i, harp(n + k, 0.3), 0.35) for i, n in enumerate((72, 76, 79, 84))]
    return mix(1.4, *events)


def friend(r, take):
    """News of a friend: a call of two notes, answered by the whole chord."""
    k = key(take)
    return mix(1.6, (0, harp(60 + k, 0.5), 0.6), (0.16, harp(67 + k, 0.5), 0.8), (0.42, harp(64 + k, 0.6), 0.6), (0.45, harp(67 + k, 0.6), 0.6), (0.48, harp(72 + k, 0.7), 0.85), (0.42, glow(60 + k, 1.1, 0.4), 0.45))


def gift(r, take):
    """Paper opens, and something nice is in it."""
    k = key(take)
    return mix(1.15, (0, paper(r, 0.14), 0.3), (0.10, cloth(r, 0.12, 500, 2400), 0.2), (0.20, mallet(72 + k), 0.75), (0.29, mallet(76 + k), 0.8), (0.40, mallet(81 + k), 0.9), (0.40, glow(81 + k, 0.7, 0.22), 0.35))


def tradeasked(r, take):
    """Somebody knocks on the door, twice, politely."""
    k = key(take) // 2
    f = 235 + 12 * (take % 3)
    return mix(1.0, (0, wood(r, f, 1.6, 0.2), 0.85), (0.17, wood(r, f * 1.03, 1.6, 0.2), 1.0), (0.36, harp(67 + k, 0.5), 0.6), (0.36, harp(60 + k, 0.5), 0.45))


def goal(r, take):
    """As much as was asked for: the last one is put down, and two notes close the list."""
    k = key(take)
    return mix(1.3, (0, wood(r, 210, 1.8), 0.5), (0.12, harp(67 + k, 0.4), 0.75), (0.25, harp(72 + k, 0.6), 0.9), (0.25, harp(60 + k, 0.6), 0.5), (0.25, mallet(79 + k, 0.5, 0.15), 0.4))


def page(r, take):
    """An old piece of paper is picked up and unfolded, and something about it glows a little."""
    k = key(take)
    return mix(1.15, (0, paper(r, 0.16), 0.5), (0.15, paper(r, 0.2, False), 0.45), (0.24, harp(67 + k, 0.5), 0.6), (0.36, harp(74 + k, 0.6), 0.7), (0.36, glow(74 + k, 0.7, 0.24), 0.3))


def dig(r, take):
    """A spade goes into the soil twice; the earth falls beside the hole."""
    def spade(size):
        soil = peak1(fx.swept(0.16, lambda u: 1300 - 700 * u, 0.9, r) * env(0.16, 0.01, 0.05))
        return mix(0.34, (0, thud(r, 140, 0.16), 0.7 * size), (0, soil, 0.5 * size), (0.15, cloth(r, 0.17, 250, 1500), 0.3 * size))
    return mix(0.85, (0, spade(1.0), 1.0), (0.36 + r.uniform(0, 0.03), spade(0.85), 0.9))


# --- clicks: shorter and softer, because they are heard all day ------------------------------

def hover(r, take):
    return mix(0.06, (0, wood(r, 620 + 30 * take, 1.5, 0.05, q=(5, 8)), 1.0))


def tab(r, take):
    """A page turns."""
    return mix(0.2, (0, paper(r, 0.12), 0.55), (0.085, wood(r, 520, 1.4, 0.08, q=(8, 14)), 0.6))


def opened(r, take):
    """A lid lifts."""
    return mix(0.28, (0, wood(r, 340, 1.4, 0.09, q=(8, 14)), 0.75), (0.02, cloth(r, 0.18, 500, 2400), 0.3), (0.09, wood(r, 430, 1.6, 0.1, q=(8, 14)), 0.5))


def closed(r, take):
    """And comes down."""
    return mix(0.26, (0, cloth(r, 0.11, 400, 1800), 0.25), (0.07, wood(r, 250, 1.9, 0.14, q=(8, 14)), 0.9))


def switchon(r, take):
    return mix(0.18, (0, wood(r, 480, 1.0, 0.06, q=(8, 14)), 0.55), (0.055, wood(r, 640, 1.0, 0.09, q=(10, 16)), 0.9))


def switchoff(r, take):
    return mix(0.18, (0, wood(r, 600, 1.0, 0.06, q=(8, 14)), 0.55), (0.055, wood(r, 400, 1.2, 0.09, q=(10, 16)), 0.9))


def buckle(r, f):
    return peak1(strike(fx.ratios_modes(f * r.uniform(0.95, 1.05), [1, 1.7], (40, 80), r, tilt=1.0), 0.6, 0.12, r))


def equip(r, take):
    """Leather pulled tight and a buckle closing."""
    return mix(0.36, (0, cloth(r, 0.15, 350, 2000), 0.5), (0.13, buckle(r, 1500), 0.4), (0.132, wood(r, 300, 1.6, 0.1, q=(6, 10)), 0.8))


def unequip(r, take):
    return mix(0.34, (0, buckle(r, 1250), 0.3), (0, wood(r, 270, 1.8, 0.09, q=(6, 10)), 0.6), (0.05, cloth(r, 0.22, 300, 1500), 0.6))


def eat(r, take):
    """Three small bites."""
    def bite(size):
        crumbs = fx.crackle(0.07, 260, 500, 2000, r, size=2.2, q=(1.5, 3)) * env(0.07, 0.008, 0.025)
        return 0.6 * peak1(crumbs) * size + np.pad(peak1(thud(r, 190, 0.07)), (0, max(0, n_of(0.07) - n_of(0.07))))[: n_of(0.07)] * 0.45 * size
    gap = r.uniform(0.11, 0.135)
    return mix(0.46, (0, bite(1.0), 1.0), (gap, bite(0.85), 1.0), (gap * 2.1, bite(0.65), 1.0))


def pin(r, take):
    """A small lock snaps shut."""
    return mix(0.16, (0, buckle(r, 1350), 0.35), (0.003, wood(r, 520, 0.9, 0.08, q=(6, 10)), 0.8), (0.04, wood(r, 700, 0.8, 0.06, q=(6, 10)), 0.35))


def chat(r, take):
    """Two drops, like a word between friends."""
    f = 560 * 2 ** (key(take) / 24)
    return mix(0.3, (0, peak1(fx.bubble(f, 0.14, 0.12)), 0.8), (0.075, peak1(fx.bubble(f * 1.33, 0.14, 0.12)), 0.7))


# name: how it is made, takes, dB against the action sounds (-17 in build_sfx), room
CUES = {
    "weaving": (weaving, 5, -3, 0.06), "levelup": (levelup, 3, 0, 0.14),
    "cue_raredrop": (raredrop, 3, -3, 0.16), "cue_questdone": (questdone, 3, -2, 0.14), "cue_legendary": (legendary, 2, 1, 0.2),
    "cue_tradedone": (tradedone, 3, -3, 0.12), "cue_claim": (claim, 3, -4, 0.12), "cue_fall": (fall, 3, -2, 0.14),
    "cue_special": (special, 4, -5, 0.08), "cue_bossmove": (bossmove, 3, -3, 0.12), "cue_golden": (golden, 3, -3, 0.16),
    "cue_friend": (friend, 3, -3, 0.16), "cue_gift": (gift, 3, -4, 0.12), "cue_tradeasked": (tradeasked, 3, -4, 0.12), "cue_goal": (goal, 3, -3, 0.14),
    "cue_page": (page, 3, -4, 0.12), "cue_dig": (dig, 3, -4, 0.04),
    "cue_coins": (coins, 4, -6, 0.05), "cue_buy": (buy, 4, -6, 0.05), "cue_donate": (donate, 3, -4, 0.06), "cue_harvest": (harvest, 4, -5, 0.04),
    "cue_hit": (hit, 4, -5, 0.03), "cue_block": (block, 4, -5, 0.05), "cue_error": (error, 3, -7, 0.03),
    "cue_equip": (equip, 3, -8, 0.03), "cue_unequip": (unequip, 3, -9, 0.03), "cue_eat": (eat, 4, -8, 0.02),
    "cue_tab": (tab, 4, -10, 0.02), "cue_open": (opened, 4, -10, 0.03), "cue_close": (closed, 4, -10, 0.03),
    "cue_switchon": (switchon, 3, -10, 0.02), "cue_switchoff": (switchoff, 3, -10, 0.02), "cue_pin": (pin, 3, -10, 0.02),
    "cue_chat": (chat, 3, -9, 0.06), "cue_hover": (hover, 4, -23, 0.0),
}
SOFT_ABOVE = 5000


def render(name, take):
    make, _, trim, wet = CUES[name]
    seed = sum(map(ord, name)) * 10 + take
    x = make(np.random.default_rng(seed), take)
    if wet: x = np.r_[x, np.zeros(n_of(0.12 if len(x) < n_of(0.5) else 0.0))]      # room for the echo
    x = band(x, 60, SOFT_ABOVE, 1)
    x = fx.finish(x, np.random.default_rng(seed + 7), trim, wet)
    start, end = n_of(0.0015), n_of(min(0.12, len(x) / SR * 0.4) if len(x) < n_of(0.6) else len(x) / SR * 0.35)
    x[:start] *= np.linspace(0, 1, start)                   # no click at either end
    x[-end:] *= np.linspace(1, 0, end) ** 1.5
    return x


def level99(path):
    """The fanfare for level 99: horns call, the whole band answers, about six seconds and a long breath after it."""
    songs.rng = np.random.default_rng(99)
    songs._plucks.clear(); songs._drums.clear()
    s = songs.Song(116, 11, room=2.4)
    tune = songs.line("G4:.5 G4:.25 G4:.25 | C5:1.5 D5:.5 | E5:1 F5:.5 G5:.5 | A5:1 B5:1 | C6:3")
    under = songs.line("G4:.5 G4:.25 G4:.25 | G4:1.5 B4:.5 | C5:1 C5:.5 E5:.5 | F5:1 G5:1 | G5:3")
    s.tune(songs.brass, tune, 0, 0.20, 0.12, 0.5)
    s.tune(songs.brass, under, 0, 0.12, -0.25, 0.5)
    s.tune(songs.brass, tune, 0, 0.09, -0.1, 0.5, -12)
    for beat, length, chord in ((1, 2, "C"), (3, 2, "Am"), (5, 1, "F"), (6, 1, "G"), (7, 3, "C")):
        c = songs.chords(chord)[0]
        low = c[0] if c[0] >= 36 else c[0] + 12
        s.add(songs.ensemble(low, length * s.spb, 700, 0.05, 0.4), beat, 0.2, 0, 0.3)
        for p in songs.spread(c, 55, 4): s.add(songs.ensemble(p, length * s.spb, 2200, 0.06, 0.4), beat, 0.07, 0.1, 0.5)
        if beat >= 5:
            for p in songs.spread(c, 60, 3): s.add(songs.choir(p, length * s.spb), beat, 0.08, 0, 0.6)
        s.add(songs.hit("taiko"), beat, 0.26, 0, 0.4)
    for k in (4.5, 6.5): s.add(songs.hit("taiko2"), k, 0.14, 0.2, 0.4)
    for k in range(6): s.add(songs.hit("taiko2"), 6 + k / 6, 0.05 + 0.02 * k, -0.2, 0.4)
    for k, p in enumerate((60, 64, 67, 72, 76, 79, 84, 88)): s.add(songs.harp(p, 1.0), 6.35 + k * 0.09, 0.13, -0.4 + 0.1 * k, 0.5)
    for k, p in enumerate((84, 79, 76, 79, 84, 88)): s.add(songs.chime(p, 1), 7.5 + k * 0.5, 0.055, 0.4 if k % 2 else -0.4, 0.7)
    s.add(songs.band(songs.hit("crash"), 0, 7000), 7, 0.05, 0, 0.5)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    s.finish(path, -17)


def build(names=None, folder=None):
    for name in names or [*CUES, "level99"]:
        if name == "level99":
            level99(os.path.join(folder or os.path.join(RESOURCES, "Moments"), "level99.ogg"))
            continue
        for take in range(1, CUES[name][1] + 1):
            write(os.path.join(folder or os.path.join(RESOURCES, "Sfx"), f"{name}_{take}.ogg"), render(name, take), SR, 4)
        print(name, "done", flush=True)


if __name__ == "__main__":
    args = sys.argv[1:]
    out = None
    if "--out" in args:
        i = args.index("--out")
        out = args[i + 1]
        del args[i:i + 2]
    build(args or None, out)
