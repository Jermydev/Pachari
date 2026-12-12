"""
Pachari title music: "Embers Rising", an original upbeat retro theme for the title screen.

Mood brief (the title screen: dark and gritty, but the moment before the adventure):
  - Fast (140 BPM), D minor with a harmonic-minor A major for drive: Dm - Bb - C - A.
  - 32-bit console flavour: pulse-wave lead with delayed vibrato, a 12.5% pulse arpeggio in
    16ths with ping-pong echo, a filtered saw bass in octaves, detuned saw "brass" stabs and
    pads that pump against the kick, and punchy synthesised drums.
  - Form: 4-bar build (arpeggio and filter opening, snare roll, riser) -> A (main tune) ->
    B (soaring, galloping bass, four-on-the-floor) -> A' (tune with a harmony line, crashes).
    The build doubles as the breather when the loop wraps round.

Everything is synthesised from oscillators and noise (no samples), like build_music.py. The
loop is seamless: note tails, echoes and the reverb wrap from the end back to the start.

Run inside Blender (it has numpy, and its audio library writes OGG Vorbis):
    __file__ = r"...\\Art\\Music\\build_title_theme.py"; exec(compile(open(__file__).read(), __file__, "exec"))
Writes PachariGame/Assets/Pachari/Resources/Music/title_theme.ogg.
Set MUSIC_PREVIEW_PATH before running to write somewhere else instead.
"""
import math, os
import numpy as np
import aud

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = globals().get("MUSIC_PREVIEW_PATH") or os.path.join(
    REPO, "PachariGame", "Assets", "Pachari", "Resources", "Music", "title_theme.ogg")

SR = 44100
BPM = 140
BEAT = 60 / BPM
BAR = 4 * BEAT
rng = np.random.default_rng(11)


def hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def note(name):
    """'A3', 'C#4', 'Bb2' -> MIDI number."""
    names = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
    n = names[name[0]]
    rest = name[1:]
    if rest[0] == "#": n += 1; rest = rest[1:]
    elif rest[0] == "b": n -= 1; rest = rest[1:]
    return 12 * (int(rest) + 1) + n


# --- the score ----------------------------------------------------------------------------
# One chord per bar: (name, root for the bass, chord tones for pads and arpeggio).
CHORDS = {
    "Dm": ("D2", ["D4", "F4", "A4"]),
    "Bb": ("Bb1", ["D4", "F4", "Bb4"]),
    "C": ("C2", ["E4", "G4", "C5"]),
    "A": ("A1", ["C#4", "E4", "A4"]),
    "Gm": ("G1", ["D4", "G4", "Bb4"]),
}
INTRO = ["Dm", "Bb", "C", "A"]
A_PROG = ["Dm", "Bb", "C", "A", "Dm", "Bb", "Gm", "A"]
B_PROG = ["Bb", "C", "Dm", "Dm", "Gm", "A", "Dm", "A"]
SECTIONS = [("intro", INTRO), ("A", A_PROG), ("B", B_PROG), ("A2", A_PROG)]
BARS = sum(len(p) for _, p in SECTIONS)
N = int(round(BARS * BAR * SR))

MELODY_A = [  # (note, beats); None is a rest
    ("D5", 1), ("F5", 1), ("A5", 1.5), ("G5", 0.5),
    ("F5", 1), ("D5", 1), ("Bb4", 2),
    ("C5", 1), ("E5", 1), ("G5", 1.5), ("F5", 0.5),
    ("E5", 1), ("C#5", 1), ("A4", 2),
    ("D5", 0.5), ("E5", 0.5), ("F5", 1), ("A5", 1), ("D6", 1),
    ("C6", 1), ("Bb5", 1), ("F5", 2),
    ("G5", 1), ("Bb5", 1), ("D6", 1), ("C6", 0.5), ("Bb5", 0.5),
    ("A5", 2), ("G5", 0.5), ("F5", 0.5), ("E5", 1),
]
MELODY_B = [
    ("F5", 2), ("Bb5", 2),
    ("A5", 1.5), ("G5", 0.5), ("E5", 2),
    ("F5", 1), ("A5", 1), ("D6", 2),
    ("C6", 1), ("A5", 1), ("F5", 1), ("A5", 1),
    ("Bb5", 2), ("D6", 2),
    ("C#6", 1.5), ("E6", 0.5), ("A5", 2),
    ("D6", 1), ("A5", 1), ("F5", 1), ("D5", 1),
    ("E5", 1), ("C#5", 1), ("E5", 1), ("A5", 1),
]
SCALE = ["D", "E", "F", "G", "A", "Bb", "C"]  # D natural minor, for the harmony line


def third_below(name, chord):
    """The diatonic third under a melody note (C becomes C# over the A chord)."""
    letter = name[:-1].replace("#", "")
    if letter == "Db": letter = "C"
    octave = int(name[-1])
    idx = SCALE.index(letter if letter in SCALE else letter[0])
    j = idx - 2
    low = SCALE[j % 7]
    # Octave numbers change at C.
    oct_low = octave - (1 if "CDEFGAB".index(low[0]) > "CDEFGAB".index(letter[0]) else 0)
    if chord == "A":  # keep the harmony inside A major: C -> C#, F -> E, Bb -> A
        low = {"C": "C#", "F": "E", "Bb": "A"}.get(low, low)
    return f"{low}{oct_low}"


# --- mixing buses -------------------------------------------------------------------------
dry = np.zeros((N, 2))
send = np.zeros((N, 2))
pumped = np.zeros((N, 2))      # pads and arpeggio: ducked by the kick
pumped_send = np.zeros((N, 2))


def place(sig, start_s, pan=0.0, gain=1.0, reverb=0.3, pump=False):
    """Adds a mono signal at a time in seconds, panned -1..1, wrapping around the loop end."""
    start = int(round(start_s * SR)) % N
    sig = sig[:N]
    left = math.cos((pan + 1) * math.pi / 4) * gain
    right = math.sin((pan + 1) * math.pi / 4) * gain
    stereo = np.stack([sig * left, sig * right], 1)
    first = min(len(sig), N - start)
    buses = ((pumped, 1.0), (pumped_send, reverb)) if pump else ((dry, 1.0), (send, reverb))
    for bus, amount in buses:
        if amount <= 0:
            continue
        bus[start:start + first] += stereo[:first] * amount
        if first < len(sig):
            bus[:len(sig) - first] += stereo[first:] * amount


def one_pole(sig, cutoff):
    """Simple low-pass; cutoff in Hz, a number or an array as long as the signal."""
    cutoff = np.broadcast_to(np.asarray(cutoff, dtype=float), sig.shape)
    a = 1 - np.exp(-2 * np.pi * cutoff / SR)
    out = np.empty_like(sig)
    y = 0.0
    for i in range(len(sig)):  # short signals only (single notes)
        y += a[i] * (sig[i] - y)
        out[i] = y
    return out


def lowpass_fft(sig, cutoff):
    spec = np.fft.rfft(sig)
    f = np.fft.rfftfreq(len(sig), 1 / SR)
    spec *= 1 / (1 + (f / cutoff) ** 4)
    return np.fft.irfft(spec, len(sig))


def highpass_fft(sig, cutoff):
    spec = np.fft.rfft(sig)
    f = np.fft.rfftfreq(len(sig), 1 / SR)
    spec *= (f / cutoff) ** 4 / (1 + (f / cutoff) ** 4)
    return np.fft.irfft(spec, len(sig))


def pulse(phase, duty):
    """Pulse wave from a phase in cycles (callers low-pass it to tame the edges)."""
    return np.where(phase % 1.0 < duty, 1.0, -1.0)


def saw(phase):
    return 2 * (phase % 1.0) - 1


def env(n, attack, decay, sustain, release_at, release):
    t = np.arange(n) / SR
    e = np.where(t < attack, t / max(attack, 1e-4),
                 sustain + (1 - sustain) * np.exp(-(t - attack) / max(decay, 1e-4)))
    rel = np.clip((t - release_at) / max(release, 1e-4), 0, 1)
    return e * (1 - rel)


# --- voices -------------------------------------------------------------------------------
def lead(midi, dur, duty=0.25):
    """Pulse lead: quick attack, vibrato that fades in on held notes."""
    n = int((dur + 0.25) * SR)
    t = np.arange(n) / SR
    vib = np.clip((t - 0.18) / 0.25, 0, 1) * 0.22 * np.sin(2 * np.pi * 5.6 * t)
    f = hz(midi) * 2 ** (vib / 12)
    phase = np.cumsum(f) / SR
    sig = 0.6 * pulse(phase, duty) + 0.4 * pulse(phase * 1.003, 0.5)
    sig = lowpass_fft(sig, 4200)
    return sig * env(n, 0.006, 0.25, 0.75, dur * 0.95, 0.12)


def arp_pluck(midi):
    n = int(0.22 * SR)
    t = np.arange(n) / SR
    sig = pulse(hz(midi) * t, 0.125)
    sig = lowpass_fft(sig, 3200)
    return sig * np.exp(-t / 0.06) * np.minimum(1, t / 0.002)


def bass_note(midi, dur):
    n = int((dur + 0.05) * SR)
    t = np.arange(n) / SR
    phase = hz(midi) * t
    sig = 0.7 * saw(phase) + 0.5 * pulse(phase, 0.5) + 0.4 * np.sin(2 * np.pi * phase / 2 * 2)
    cutoff = 300 + 1600 * np.exp(-t / 0.07)
    sig = one_pole(one_pole(sig, cutoff), cutoff)
    return sig * env(n, 0.003, 0.15, 0.8, dur * 0.9, 0.04)


def brass(midis, dur, attack=0.03, bright=2600):
    """Detuned saws for stabs and pads."""
    n = int((dur + 0.3) * SR)
    t = np.arange(n) / SR
    sig = np.zeros(n)
    for m in midis:
        for d in (-9, 0, 8):
            sig += saw(hz(m) * 2 ** (d / 1200) * t + rng.uniform(0, 1))
    sig /= max(1, len(midis) * 3) ** 0.5
    cutoff = 500 + bright * np.clip(t / max(attack * 4, 1e-3), 0, 1) * np.exp(-t / 0.6) + 500
    sig = lowpass_fft(sig, 2000) * 0.5 + one_pole(sig, cutoff) * 0.5
    return sig * env(n, attack, 0.3, 0.7, dur, 0.25)


def kick():
    n = int(0.45 * SR)
    t = np.arange(n) / SR
    f = 48 + 120 * np.exp(-t / 0.03)
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.18)
    click = rng.standard_normal(n) * np.exp(-t / 0.003) * 0.4
    return np.tanh(1.6 * (body + click))


def snare():
    n = int(0.35 * SR)
    t = np.arange(n) / SR
    tone = np.sin(2 * np.pi * 190 * t) * np.exp(-t / 0.05)
    noise = highpass_fft(rng.standard_normal(n), 1200) * np.exp(-t / 0.11)
    return np.tanh(1.4 * (0.6 * tone + 0.8 * noise))


def hat(open_=False):
    n = int((0.35 if open_ else 0.06) * SR)
    t = np.arange(n) / SR
    noise = highpass_fft(rng.standard_normal(n), 7000)
    return noise * np.exp(-t / (0.12 if open_ else 0.018))


def crash():
    n = int(2.6 * SR)
    t = np.arange(n) / SR
    noise = highpass_fft(rng.standard_normal(n), 4000)
    return noise * np.exp(-t / 0.9) * np.minimum(1, t / 0.004)


def tom(midi):
    n = int(0.5 * SR)
    t = np.arange(n) / SR
    f = hz(midi) * (1 + 0.6 * np.exp(-t / 0.04))
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.2)


def riser(dur):
    n = int(dur * SR)
    t = np.arange(n) / SR
    noise = rng.standard_normal(n)
    spec = np.fft.rfft(noise)
    sig = np.zeros(n)
    # Sweep the noise brighter by blending low-passed copies.
    lo = lowpass_fft(noise, 600)
    hi = highpass_fft(noise, 2500)
    k = (t / dur) ** 2
    sig = lo * (1 - k) + hi * k
    tone = np.sin(2 * np.pi * np.cumsum(200 * 2 ** (3 * t / dur)) / SR) * 0.3
    return (sig + tone) * k


# --- arrangement --------------------------------------------------------------------------
kick_times = []
bar = 0
section_start = {}
for name, prog in SECTIONS:
    section_start[name] = bar
    for i, chord in enumerate(prog):
        root, tones = CHORDS[chord]
        t0 = bar * BAR
        r = note(root)
        tone_m = [note(x) for x in tones]
        last_bar = i == len(prog) - 1

        # Arpeggio: 16ths up and down the chord over two octaves, with ping-pong echo.
        pattern = tone_m + [m + 12 for m in tone_m] + [tone_m[1] + 12, tone_m[2]]
        order = [0, 1, 2, 3, 4, 5, 4, 3, 2, 1, 2, 3, 4, 5, 6, 7]
        arp_gain = {"intro": 0.06 + 0.03 * i, "A": 0.06, "B": 0.075, "A2": 0.065}[name]
        for s in range(16):
            m = pattern[order[s] % len(pattern)]
            st = t0 + s * BEAT / 4
            pan = 0.45 if s % 2 else -0.45
            sig = arp_pluck(m)
            place(sig, st, pan=pan, gain=arp_gain, reverb=0.25, pump=True)
            place(sig, st + BEAT * 0.75, pan=-pan, gain=arp_gain * 0.35, reverb=0.3, pump=True)

        # Bass.
        if name == "intro":
            place(bass_note(r, BAR * 0.95), t0, gain=0.09 + 0.03 * i, reverb=0.05)
        elif name == "B":
            for b in range(4):       # gallop: 8th + two 16ths
                for off, dur, up in ((0, 0.5, 0), (0.5, 0.25, 12), (0.75, 0.25, 0)):
                    place(bass_note(r + up, BEAT * dur * 0.9), t0 + (b + off) * BEAT, gain=0.17, reverb=0.05)
        else:
            for e in range(8):       # driving octave 8ths
                place(bass_note(r + (12 if e % 2 else 0), BEAT * 0.45), t0 + e * BEAT / 2, gain=0.17, reverb=0.05)

        # Brass: stabs in A, long pads in B, a swell in the intro.
        if name == "intro":
            place(brass(tone_m, BAR * 0.9, attack=0.5), t0, gain=0.05 + 0.02 * i, reverb=0.5, pump=True)
        elif name == "B":
            place(brass(tone_m + [tone_m[0] - 12], BAR * 0.95, attack=0.08), t0, gain=0.09, reverb=0.45, pump=True)
        else:
            for st, dur in ((0, 0.4), (1.5, 0.4), (3, 0.6)):
                place(brass(tone_m, BEAT * dur, attack=0.01, bright=4000), t0 + st * BEAT,
                      gain=0.08, reverb=0.35, pump=True)

        # Drums.
        if name == "intro":
            if i >= 2:
                for b in range(4):
                    kick_times.append(t0 + b * BEAT)
            if i == 3:  # snare roll: 8ths then 16ths, getting louder
                for s in range(16):
                    if s < 8 and s % 2:
                        continue
                    place(snare(), t0 + s * BEAT / 4, gain=0.06 + 0.12 * s / 15, reverb=0.3)
                place(riser(BAR), t0, gain=0.10, reverb=0.4)
        else:
            if name == "B":
                for b in range(4):
                    kick_times.append(t0 + b * BEAT)
            else:
                for b in (0, 1.75, 2):
                    kick_times.append(t0 + b * BEAT)
                if i % 2 == 1:
                    kick_times.append(t0 + 3.5 * BEAT)
            for b in (1, 3):
                place(snare(), t0 + b * BEAT, gain=0.2, reverb=0.3)
            steps = 16 if name == "B" else 8
            for s in range(steps):
                st = t0 + s * BAR / steps
                opn = (name != "B") and s == 7
                place(hat(opn), st + (0.012 if s % 2 else 0), pan=0.3,
                      gain=(0.05 if s % 2 else 0.07) * (1.4 if opn else 1), reverb=0.15)
            if i in (0, 4):
                place(crash(), t0, pan=-0.2, gain=0.09 if name != "A2" else 0.11, reverb=0.4)
            if last_bar and name == "B":  # tom fill into A'
                for k, (m, st) in enumerate([("A3", 2), ("F3", 2.5), ("D3", 3), ("A2", 3.5), ("A2", 3.75)]):
                    place(tom(note(m)), t0 + st * BEAT, pan=0.4 - 0.2 * k, gain=0.16, reverb=0.3)
        bar += 1


def play_melody(melody, start_bar, gain, pan=0.0, harmony=False, prog=None):
    t = start_bar * BAR
    beat_pos = 0.0
    for nm, beats in melody:
        if nm is not None:
            m = note(nm)
            if harmony:
                chord = prog[int(beat_pos // 4) % len(prog)]
                m = note(third_below(nm, chord))
            sig = lead(m, beats * BEAT, duty=0.125 if harmony else 0.25)
            place(sig, t + beat_pos * BEAT, pan=pan, gain=gain, reverb=0.35)
            place(sig, t + (beat_pos + 0.75) * BEAT, pan=-pan - 0.3, gain=gain * 0.22, reverb=0.4)  # echo
        beat_pos += beats


play_melody(MELODY_A, section_start["A"], 0.11, pan=0.05)
play_melody(MELODY_B, section_start["B"], 0.115, pan=0.05)
play_melody(MELODY_A, section_start["A2"], 0.115, pan=0.1)
play_melody(MELODY_A, section_start["A2"], 0.06, pan=-0.35, harmony=True, prog=A_PROG)

for kt in kick_times:
    place(kick(), kt, gain=0.3, reverb=0.05)

# Sidechain pump: pads and arpeggio duck under each kick and swell back.
pump = np.ones(N)
duck_len = int(BEAT * 0.9 * SR)
shape = 1 - 0.55 * np.exp(-np.arange(duck_len) / SR / 0.09)
for kt in kick_times:
    s = int(round(kt * SR)) % N
    end = min(N, s + duck_len)
    pump[s:end] = np.minimum(pump[s:end], shape[: end - s])
    if s + duck_len > N:
        rest = s + duck_len - N
        pump[:rest] = np.minimum(pump[:rest], shape[duck_len - rest:])
dry += pumped * pump[:, None]
send += pumped_send * pump[:, None]

# --- room reverb (circular convolution, so the tail wraps into the loop start) -------------
ir_len = int(1.8 * SR)
ti = np.arange(ir_len) / SR
ir = np.zeros((N, 2))
for ch in range(2):
    noise = rng.standard_normal(ir_len)
    pre = int(0.02 * SR)
    ir[pre:pre + ir_len, ch] = (noise * np.exp(-ti / 0.45))[: N - pre]
ir /= np.sqrt((ir ** 2).sum(0))
wet = np.zeros((N, 2))
for ch in range(2):
    wet[:, ch] = np.fft.irfft(np.fft.rfft(send[:, ch]) * np.fft.rfft(ir[:, ch]), N)

mix = dry + wet * 0.45
mix = np.tanh(mix * 1.6) / 1.6                                   # glue and punch
mix *= 0.85 / np.abs(mix).max()

os.makedirs(os.path.dirname(OUT), exist_ok=True)
sound = aud.Sound.buffer(mix.astype(np.float32), SR)
sound.write(OUT, rate=SR, channels=aud.CHANNELS_STEREO, format=aud.FORMAT_FLOAT32,
            container=aud.CONTAINER_OGG, codec=aud.CODEC_VORBIS, bitrate=160000)
rms = float(np.sqrt((mix ** 2).mean()))
print(f"wrote {OUT}: {N / SR:.1f} s loop ({BARS} bars at {BPM} BPM), rms {20 * math.log10(rms):.1f} dBFS")
