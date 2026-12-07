"""
Pachari background music: "Deep Hollow", an original slow cave theme.

Mood brief (matches Art/ART_STYLE.md: dark, low-key, warmth used sparingly):
  - A cavern at night, and something unknown further in. Slow (75 BPM), A minor bent toward
    Phrygian: A minor to B-flat, a D-flat that comes from nowhere, and an E7(b9) that never
    quite resolves.
  - Nothing sits still: pads drift in pitch so they beat and waver against each other, the
    bells are a slightly out-of-tune music box, and the lead is a gliding, theremin-like
    voice with a wide vibrato.
  - Faint high whistles a semitone apart beat like wind in a tunnel; a low drone with a
    tritone under it; water drips; one reversed swell pulls you into the middle section.
  - Short intro (4 bars) with quiet bells from the first beat; drums only in the middle.
  - Low in the mix: it sits under an idle game for hours.

Everything is synthesised here from sines and noise (no samples), so the track can be rebuilt
and changed like the icons. It loops seamlessly: every note tail, echo and the reverb wrap
around the end of the loop back to its start.

Run inside Blender (it has numpy, and its audio library writes OGG Vorbis):
    __file__ = r"...\\Art\\Music\\build_music.py"; exec(compile(open(__file__).read(), __file__, "exec"))
Writes PachariGame/Assets/Pachari/Resources/Music/cave_theme.ogg.
Set MUSIC_PREVIEW_PATH before running to write somewhere else instead.
"""
import math, os
import numpy as np
import aud

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = globals().get("MUSIC_PREVIEW_PATH") or os.path.join(
    REPO, "PachariGame", "Assets", "Pachari", "Resources", "Music", "cave_theme.ogg")

SR = 44100
BPM = 75
BEAT = 60 / BPM
BAR = 4 * BEAT
rng = np.random.default_rng(7)


def hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def note(name):
    """'A3', 'G#4', 'Bb2' -> MIDI number."""
    names = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
    n = names[name[0]]
    rest = name[1:]
    if rest[0] == "#": n += 1; rest = rest[1:]
    elif rest[0] == "b": n -= 1; rest = rest[1:]
    return 12 * (int(rest) + 1) + n


# --- the score ----------------------------------------------------------------------------
# Each chord lasts 2 bars: (bass note, pad notes, arpeggio notes).
A_PROG = [
    ("A1", ["A3", "C4", "E4", "B4"], ["A4", "C5", "E5", "B5"]),          # Am(add9)
    ("Bb1", ["Bb3", "D4", "F4", "A4"], ["Bb4", "D5", "F5", "A5"]),       # Bbmaj7: the Phrygian step
    ("D2", ["D3", "F3", "A3", "E4"], ["D4", "F4", "A4", "E5"]),          # Dm(add9)
    ("E1", ["E3", "G#3", "D4", "F4"], ["E4", "G#4", "D5", "F5"]),        # E7(b9): unresolved
]
B_PROG = [
    ("F1", ["F3", "A3", "E4", "B4"], ["F4", "A4", "E5", "B5"]),          # Fmaj7(#11)
    ("Db2", ["Db3", "F3", "Ab3", "C4"], ["Db4", "F4", "Ab4", "C5"]),     # Dbmaj7: out of nowhere
    ("Bb1", ["Bb3", "D4", "F4", "A4"], ["Bb4", "D5", "F5", "A5"]),       # Bbmaj7
    ("E1", ["E3", "G#3", "D4", "F4"], ["E4", "G#4", "D5", "F5"]),        # E7(b9)
]
# (name, chords). A is the short intro: only the first two chords.
SECTIONS = [("A", A_PROG[:2]), ("A2", A_PROG), ("B", B_PROG), ("A3", A_PROG)]
BARS = sum(2 * len(prog) for _, prog in SECTIONS)
N = int(round(BARS * BAR * SR))
ARP = [0, 2, 1, 3, 2, 1, 3, 2]                     # chord-tone order for the 8th-note bells
MELODY = [                                         # section B, theremin: (note, beats)
    ("E5", 3), ("F5", 1), ("E5", 2), ("B4", 2),
    ("C5", 3), ("Ab4", 1), ("F4", 4),
    ("D5", 2), ("F5", 2), ("A5", 4),
    ("G#5", 2), ("F5", 2), ("E5", 4),
]
ECHO_MELODY = [                                    # section A3: a quiet answer
    (None, 4), ("E5", 4), ("F5", 2), ("E5", 2), (None, 4),
    ("B4", 4), ("C5", 4), ("B4", 2), (None, 6),
]

dry = np.zeros((N, 2))         # direct sound
send = np.zeros((N, 2))        # what goes into the cave reverb


def place(sig, start_s, pan=0.0, gain=1.0, reverb=0.4):
    """Adds a mono signal at a time in seconds, panned -1..1, wrapping around the loop end."""
    start = int(round(start_s * SR)) % N
    sig = sig[:N]
    left = math.cos((pan + 1) * math.pi / 4) * gain
    right = math.sin((pan + 1) * math.pi / 4) * gain
    stereo = np.stack([sig * left, sig * right], 1)
    # A note runs past the loop end at most once: the rest wraps to the start.
    first = min(len(sig), N - start)
    for bus, amount in ((dry, 1.0), (send, reverb)):
        if amount <= 0:
            continue
        bus[start:start + first] += stereo[:first] * amount
        if first < len(sig):
            bus[:len(sig) - first] += stereo[first:] * amount


def env_adsr(n, attack, release, sustain_len):
    t = np.arange(n) / SR
    e = np.minimum(1.0, t / max(attack, 1e-4))
    rel = np.clip((t - sustain_len) / max(release, 1e-4), 0, 1)
    return e * (1 - rel) ** 2


def wavering_phase(f, n, cents, rate):
    """Phase of a tone whose pitch drifts slowly by +-cents: the source of the unease."""
    t = np.arange(n) / SR
    drift = cents * (0.7 * np.sin(2 * np.pi * rate * t + rng.uniform(0, 6.28))
                     + 0.3 * np.sin(2 * np.pi * rate * 2.3 * t + rng.uniform(0, 6.28)))
    return 2 * np.pi * np.cumsum(f * 2 ** (drift / 1200)) / SR


# --- voices -------------------------------------------------------------------------------
def pad_voice(midi, dur, detune_cents):
    """Pad that never sits still: drifting pitch (voices beat against each other) and a slow,
    uneven tremolo."""
    n = int((dur + 2.5) * SR)
    t = np.arange(n) / SR
    phase = wavering_phase(hz(midi) * 2 ** (detune_cents / 1200), n, 11, rng.uniform(0.08, 0.22))
    sig = np.zeros(n)
    for k, a in ((1, 1.0), (2, 0.3), (3, 0.13), (4, 0.05)):
        sig += a * np.sin(k * phase + rng.uniform(0, 6.28))
    trem = 0.72 + 0.28 * np.sin(2 * np.pi * rng.uniform(0.25, 0.55) * t + rng.uniform(0, 6.28))
    return sig * trem * env_adsr(n, 1.4, 2.4, dur)


def bell(midi, vel):
    """Music-box bell, slightly out of tune and sagging in pitch as it rings."""
    n = int(2.4 * SR)
    t = np.arange(n) / SR
    f = hz(midi) * 2 ** (rng.uniform(-9, 9) / 1200)
    sag = 1 - 0.005 * (1 - np.exp(-t / 0.5))
    ph = 2 * np.pi * np.cumsum(f * sag) / SR
    sig = (np.sin(ph) * np.exp(-t / 0.75)
           + 0.35 * np.sin(2.0 * ph) * np.exp(-t / 0.35)
           + 0.18 * np.sin(2.76 * ph) * np.exp(-t / 0.18)
           + 0.08 * np.sin(5.4 * ph) * np.exp(-t / 0.07))
    sig *= np.minimum(1, t / 0.004)
    return sig * vel


def bass(midi, dur):
    n = int((dur + 1.0) * SR)
    t = np.arange(n) / SR
    f = hz(midi)
    sig = np.sin(2 * np.pi * f * t) + 0.25 * np.sin(2 * np.pi * 2 * f * t) + 0.08 * np.sin(2 * np.pi * 3 * f * t)
    return sig * env_adsr(n, 0.12, 0.9, dur)


def theremin(notes, gain_env_floor=0.0):
    """One continuous gliding line: pitch slides between notes, wide slow vibrato, near-sine."""
    total = sum(b for _, b in notes) * BEAT
    n = int((total + 1.5) * SR)
    t = np.arange(n) / SR
    pitch = np.zeros(n)        # in MIDI numbers, so glides are even in pitch
    amp = np.zeros(n)
    pos, prev = 0.0, None
    for nn, beats in notes:
        a, b = int(pos * SR), int((pos + beats * BEAT) * SR)
        if nn is None:
            prev = None
        else:
            target = note(nn)
            seg = np.arange(b - a) / SR
            start = prev if prev is not None else target - 0.6     # scoop up into a new phrase
            pitch[a:b] = target + (start - target) * np.exp(-seg / 0.11)
            amp[a:b] = 1.0
            prev = target
        pos += beats * BEAT
    # Hold the last pitch through the release.
    last = np.nonzero(pitch)[0]
    if len(last):
        pitch[last[-1]:] = pitch[last[-1]]
    # Smooth the amplitude (soft attacks, releases into rests) with a short moving average.
    k = int(0.18 * SR)
    amp = np.convolve(amp, np.ones(k) / k, "same")
    vib = 0.22 * np.sin(2 * np.pi * 5.2 * t) * np.clip(amp * 1.5 - 0.3, 0, 1)   # in semitones
    wander = 0.12 * np.sin(2 * np.pi * 0.17 * t + 1.0)
    f = 440.0 * 2 ** ((pitch + vib + wander - 69) / 12)
    ph = 2 * np.pi * np.cumsum(f) / SR
    sig = np.sin(ph) + 0.12 * np.sin(2 * ph) + 0.05 * np.sin(3 * ph)
    return sig * amp


def whistle(midi_a, midi_b, dur):
    """Two thin high tones a semitone apart, beating against each other: wind in a tunnel."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    swell = np.sin(np.pi * t / dur) ** 2
    sig = (np.sin(wavering_phase(hz(midi_a), n, 18, 0.3))
           + 0.8 * np.sin(wavering_phase(hz(midi_b), n, 18, 0.27)))
    return sig * swell


def reverse_swell(midi, dur):
    """A bell and a hiss played backwards, rising into the next section."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    rev_bell = bell(midi, 1.0)[:n][::-1]
    hiss = np.convolve(rng.standard_normal(n), np.ones(30) / 30, "same") * np.exp(-t / (dur / 4))
    return np.concatenate([np.zeros(max(0, n - len(rev_bell))), rev_bell])[:n] * 0.7 + hiss[::-1] * 0.6


def kick():
    n = int(0.9 * SR)
    t = np.arange(n) / SR
    f = 38 + 40 * np.exp(-t / 0.06)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.28)


def tom(midi):
    n = int(1.2 * SR)
    t = np.arange(n) / SR
    f = hz(midi) * (1 + 0.4 * np.exp(-t / 0.05))
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.35)
    skin = np.convolve(rng.standard_normal(n), np.ones(6) / 6, "same") * np.exp(-t / 0.05) * 0.3
    return body + skin


def shaker():
    n = int(0.12 * SR)
    t = np.arange(n) / SR
    noise = np.diff(rng.standard_normal(n), prepend=0)      # high-passed: a dry rattle
    return noise * np.exp(-t / 0.025) * 0.25


def drip():
    """A drop of water: a short sine blip that rises in pitch."""
    n = int(0.25 * SR)
    t = np.arange(n) / SR
    f0 = rng.uniform(900, 1700)
    f = f0 * (1 + 1.4 * (1 - np.exp(-t / 0.02)))
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.035) * np.minimum(1, t / 0.002)


def lowpassed_noise(n, cutoff_hz):
    spec = np.fft.rfft(rng.standard_normal(n))
    freqs = np.fft.rfftfreq(n, 1 / SR)
    spec *= 1 / (1 + (freqs / cutoff_hz) ** 4)
    return np.fft.irfft(spec, n)


# --- arrangement --------------------------------------------------------------------------
bar = 0
section_start = {}
for name, prog in SECTIONS:
    section_start[name] = bar
    for ci, (bass_note, pad_notes, arp_notes) in enumerate(prog):
        t0 = bar * BAR
        chord_len = 2 * BAR
        # Pads: two drifting voices per note, spread left and right.
        for i, nn in enumerate(pad_notes):
            for side in (-1, 1):
                place(pad_voice(note(nn), chord_len, side * 6), t0, pan=side * 0.45 + (i - 1.5) * 0.1,
                      gain=0.045, reverb=0.7)
        for b in range(2):
            place(bass(note(bass_note), BAR * 0.9), t0 + b * BAR, gain=0.12, reverb=0.15)
        # Bells: sparse and quiet in the intro, every 8th after, thinning again in A3.
        for step in range(16):
            if name in ("A", "A3") and step % 2 == 1:
                continue
            vel = (0.75 if step % 4 == 0 else 0.5) * rng.uniform(0.85, 1.0)
            if name == "A":
                vel *= 0.55
            nn = note(arp_notes[ARP[step % 8]])
            if name == "B" and step in (6, 14):
                nn += 12
            # Now and then a note slips a semitone down: the music box isn't quite right.
            if name in ("A2", "A3") and step == 15 and rng.random() < 0.6:
                nn -= 1
            st = t0 + step * BEAT / 2 + rng.uniform(-0.008, 0.008)
            pan = 0.35 * math.sin(step * 0.9 + bar)
            sig = bell(nn, vel)
            place(sig, st, pan=pan, gain=0.12, reverb=0.55)
            place(sig, st + BEAT * 0.75, pan=-pan * 1.5, gain=0.12 * 0.4, reverb=0.6)    # ping-pong echo
            place(sig, st + BEAT * 1.5, pan=pan * 1.5, gain=0.12 * 0.17, reverb=0.6)
        # Drums: distant, in B only; a soft heartbeat kick in A2.
        for b in range(2):
            tb = t0 + b * BAR
            if name == "B":
                place(kick(), tb, gain=0.24, reverb=0.25)
                place(kick(), tb + 2 * BEAT, gain=0.15, reverb=0.25)
                place(tom(note("A2")), tb + 3.5 * BEAT, pan=-0.3, gain=0.10, reverb=0.6)
                if b == 1:
                    place(tom(note("Eb2")), tb + 3.75 * BEAT, pan=0.3, gain=0.08, reverb=0.6)
                for s in range(8):
                    place(shaker(), tb + s * BEAT / 2 + (0.03 if s % 2 else 0),
                          pan=0.4, gain=0.05 if s % 2 else 0.03, reverb=0.3)
            elif name == "A2":
                place(kick(), tb, gain=0.11, reverb=0.4)
                place(kick(), tb + 0.32, gain=0.06, reverb=0.4)                          # lub-dub
        bar += 2

# The theremin: the main line in B, a quiet answer in A3.
place(theremin(MELODY), section_start["B"] * BAR, pan=0.05, gain=0.11, reverb=0.7)
place(theremin(ECHO_MELODY), section_start["A3"] * BAR, pan=-0.1, gain=0.065, reverb=0.8)

# Whistles: high beating pairs drifting in and out, from the very start.
for start_bar, (a, b), dur_bars, pan in [
        (0, ("E6", "F6"), 3, -0.5), (6, ("B5", "C6"), 3, 0.5), (12, ("F6", "Gb6"), 2.5, -0.3),
        (21, ("Ab5", "A5"), 3, 0.4), (25, ("E6", "F6"), 2.5, -0.4)]:
    place(whistle(note(a), note(b), dur_bars * BAR), start_bar * BAR, pan=pan, gain=0.012, reverb=1.2)

# A reversed swell pulls into the middle section.
swell_len = 1.5 * BAR
place(reverse_swell(note("F4"), swell_len), section_start["B"] * BAR - swell_len, gain=0.07, reverb=0.5)

# Low drone on A with a faint tritone (E-flat) under it, swelling slowly, plus cave air.
t = np.arange(N) / SR
loops = BARS * BAR
def looping_phase(f, cents, drift_cycles):
    """Phase of a whole-loop tone that wavers yet joins up exactly at the loop point: the drift
    makes whole cycles over the loop, and the pitch is nudged so the phase ends on a whole turn."""
    drift = cents * np.sin(2 * np.pi * drift_cycles * t / loops)
    inc = 2 * np.pi * f * 2 ** (drift / 1200) / SR
    total = inc.sum()
    inc *= 2 * np.pi * round(total / (2 * np.pi)) / total
    return np.cumsum(inc) - inc[0]


drone = (np.sin(looping_phase(hz(note("A1")), 6, 5))
         + 0.25 * np.sin(looping_phase(hz(note("Eb2")), 9, 7))) \
    * (0.6 + 0.4 * np.sin(2 * np.pi * t / loops * 2))           # whole cycles: seamless
place(drone * 0.025, 0, gain=1.0, reverb=0.3)
air = lowpassed_noise(N, 400) * (0.6 + 0.4 * np.sin(2 * np.pi * t / loops * 3 + 1))
air /= np.abs(air).max()
dry[:, 0] += air * 0.014
dry[:, 1] += np.roll(air, SR // 3) * 0.014                      # decorrelated: wide

# Water drips: a couple per bar at random, across the stereo field.
for b in range(BARS):
    for _ in range(rng.integers(1, 4)):
        st = (b + rng.uniform(0, 1)) * BAR
        place(drip(), st, pan=rng.uniform(-0.8, 0.8), gain=rng.uniform(0.02, 0.05), reverb=1.4)

# --- cave reverb (circular convolution, so the tail wraps into the loop start) -------------
ir_len = int(4.2 * SR)
ti = np.arange(ir_len) / SR
ir = np.zeros((N, 2))
for ch in range(2):
    noise = rng.standard_normal(ir_len)
    # Darker as it decays: a fast-dying bright part plus a long dull tail.
    bright = noise * np.exp(-ti / 0.35)
    dull = np.convolve(noise, np.ones(18) / 18, "same") * np.exp(-ti / 1.25) * 2.2
    pre = int(0.035 * SR)                                        # pre-delay: a big space
    ir[pre:pre + ir_len, ch] = (bright + dull)[: N - pre]
ir /= np.sqrt((ir ** 2).sum(0))
wet = np.zeros((N, 2))
for ch in range(2):
    wet[:, ch] = np.fft.irfft(np.fft.rfft(send[:, ch]) * np.fft.rfft(ir[:, ch]), N)

mix = dry + wet * 0.6
mix = np.tanh(mix * 1.3) / 1.3                                   # gentle glue, no hard clipping
mix *= 0.8 / np.abs(mix).max()

os.makedirs(os.path.dirname(OUT), exist_ok=True)
sound = aud.Sound.buffer(mix.astype(np.float32), SR)
sound.write(OUT, rate=SR, channels=aud.CHANNELS_STEREO, format=aud.FORMAT_FLOAT32,
            container=aud.CONTAINER_OGG, codec=aud.CODEC_VORBIS, bitrate=160000)
rms = float(np.sqrt((mix ** 2).mean()))
print(f"wrote {OUT}: {N / SR:.1f} s loop, peak 0.80, rms {20 * math.log10(rms):.1f} dBFS")
