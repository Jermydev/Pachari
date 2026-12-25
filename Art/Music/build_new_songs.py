"""Eleven new songs for Pachari. Every tune and chord is written out here by hand; song_synth.py plays them.
    python build_new_songs.py [name ...] [--out folder]
The older songs are in build_songs.py."""
import os, sys
import numpy as np
import song_synth as Y
from song_synth import Song, midi, nylon, steel, uke, harp, dulcimer, jazz, felt, rhodes, vibes, marimba, kalimba, musicbox, glock, handpan, bass, hit

# --- reading what is written ------------------------------------------------------------------------
FRACTION = {"t": 1 / 3, "T": 2 / 3}


def tune(text, bar=4):
    """'E5:.5 G5 -:2 | ...' to (note, beat, beats); every bar must add up. '=3' repeats bar 3 of this line."""
    out, at, bars = [], 0.0, []
    for i, part in enumerate(text.split("|")):
        part = part.strip()
        if part.startswith("="): part = bars[int(part[1:]) - 1]
        bars.append(part); start = at
        for w in part.split():
            name, _, l = w.partition(":"); l = FRACTION.get(l) or float(l or 1)
            if name != "-": out.append((midi(name), at, l))
            at += l
        assert abs(at - start - bar) < 1e-6, f"bar {i + 1} has {at - start} beats: {part}"
        at = round(at)
    return out


def swap(text, **bars):
    """The same line with some bars changed: swap(A, b7='...')."""
    p = [x.strip() for x in text.split("|")]
    p = [p[int(x[1:]) - 1] if x.startswith("=") else x for x in p]
    for k, v in bars.items(): p[int(k[1:]) - 1] = v
    return " | ".join(p)


KINDS = {"": (0, 4, 7), "m": (0, 3, 7), "maj7": (4, 7, 11, 0), "maj9": (4, 11, 14, 7), "add9": (4, 7, 14, 0), "6": (4, 7, 9, 0), "7": (4, 10, 7, 0),
         "9": (4, 10, 14, 7), "13": (4, 10, 21, 14), "7b9": (4, 10, 13, 7), "9sus": (5, 10, 14, 7), "sus": (0, 5, 7), "m7": (3, 10, 7, 0), "m9": (3, 10, 14, 7), "m6": (3, 7, 9, 0)}


def chords(text, bar=4):
    """'Fm9 | Gm7 C7' to (beat, beats, root, intervals, bass note)."""
    out = []
    for i, part in enumerate(text.split("|")):
        w = part.split()
        for j, c in enumerate(w):
            c, _, low = c.partition("/"); k = 2 if len(c) > 1 and c[1] in "#b" else 1
            root = midi(c[:k] + "4") % 12
            out.append((i * bar + j * bar / len(w), bar / len(w), root, KINDS[c[k:]], (midi(low + "4") if low else root) % 12))
    return out


def voicings(ch, low, n, start=None):
    """Hands that stay close: each chord moves as little as it can from the one before."""
    out, prev = [], start or low + 5
    for _, _, root, kind, _ in ch:
        pcs = [(root + k) % 12 for k in kind[:n]]; best = None
        for first in pcs:
            p = low + (first - low) % 12
            for lift in (0, 12):
                v = [p + lift]
                for q in sorted(pcs, key=lambda x: (x - first) % 12)[1:]: v.append(v[-1] + (q - v[-1]) % 12)
                tight = sum(1 for a, b in zip(v, v[1:]) if b - a == 1)
                cost = abs(np.mean(v) - prev) + 5 * tight + (3 if v[0] > low + 11 else 0)
                if best is None or cost < best[0]: best = (cost, v)
        out.append(best[1]); prev = 0.6 * np.mean(best[1]) + 0.4 * (low + 5)
    return out


def ladder(c, low, count):
    """The chord's notes from `low` upwards."""
    pcs = {(c[2] + k) % 12 for k in c[3]}
    return [p for p in range(low, low + 48) if p % 12 in pcs][:count]


def clear_of(p, beat, beats, mel):
    """False if the note would rub, a half step away, against the tune while it sounds."""
    return not any(abs(p - m) in (1, 13) and b < beat + min(beats, 1.5) - .05 and b + d > beat + .05 for m, b, d in mel)


def comp(s, name, inst, ch, at, pattern, low=60, n=3, v=.55, mel=(), roll=.012, late=0.0):
    """Chords in a rhythm: pattern gives (beat in the bar, beats, strength); a chord plays what falls inside it."""
    for c, vo in zip(ch, voicings(ch, low, n)):
        for off, d, g in pattern:
            if not c[0] % pattern_bar(pattern) - 1e-6 <= off < c[0] % pattern_bar(pattern) + c[1] - 1e-6: continue
            b = c[0] - c[0] % pattern_bar(pattern) + off
            for i, p in enumerate(q for q in vo if clear_of(q, b, d, mel)):
                s.note(name, inst, p, at + b, d, v * g, (i - 1) * .08, late + i * roll)


_bar = 4
def pattern_bar(_): return _bar


def arp(s, name, inst, ch, at, order, step=.5, low=60, v=.5, mel=(), hold=1.0, count=7, sway=.12):
    for c in ch:
        l = ladder(c, low, count)
        for k in range(int(round(c[1] / step))):
            o = order[k % len(order)]
            if o is None: continue
            b = c[0] + k * step; p = l[o]
            if clear_of(p, b, max(step, hold), mel): s.note(name, inst, p, at + b, hold, v * (1.08 if k == 0 else .92), sway * np.sin(k * 1.7))


def low_note(pc, low=33): return low + (pc - low) % 12


def walk(s, ch, at, pattern, v=.7, low=33, name="bass"):
    """Bass: (beat within the chord, beats, 'r' root, '5' fifth, '8' octave, 'n' step to the next)."""
    for i, c in enumerate(ch):
        r = low_note(c[4], low); nxt = low_note(ch[(i + 1) % len(ch)][4], low)
        for off, d, what, *g in pattern:
            if off >= c[1] - 1e-6: continue
            fifth = r + 7 if r + 7 <= low + 13 else r - 5
            p = {"r": r, "5": fifth if c[4] == c[2] else r, "8": r + 12, "n": nxt + (-1 if nxt > r else 1 if nxt < r else 7 - 12)}[what]
            s.note(name, bass, p, at + c[0] + off, d, v * (g[0] if g else 1))


def groove(s, at, bars, bar=4, skip=(), **parts):
    """One line a drum, sixteen steps a bar (twelve in three): 1 to 9 is how strong, a dot is a rest."""
    late = {"snare": .010, "rim": .008, "snap": .006, "kick": .002, "brush": .0, "hat": .004}
    pan = {"hat": .28, "shaker": -.32, "rim": .10, "wood": .25, "snap": -.15, "tap": .18, "brush": -.1}
    for n in range(bars):
        if n in skip: continue
        for kind, text in parts.items():
            rows = text.split("/"); row = rows[n % len(rows)]; step = bar / len(row)
            for k, x in enumerate(row):
                if x != ".": s.drum("kick" if kind == "kick" else "drums", kind, at + n * bar + k * step, int(x) / 9, pan.get(kind, 0), late.get(kind, 0))


def roll_out(s, name, inst, notes, at, gap=.2, beats=4, v=.55):
    for i, p in enumerate(notes.split()): s.note(name, inst, midi(p), at + i * gap, beats, v * (1 - .03 * i), -.2 + .07 * i)


# --- the songs --------------------------------------------------------------------------------------
def shutters_open():
    """Morning in town: an ocarina strolls over a ukulele while the shops open."""
    global _bar; _bar = 4
    A = "C5:.5 F5:.5 A5 G5:.5 F5:1.5 | A5:.5 C6:.5 D6 C6:.5 A5:1.5 | Bb5 G5:.5 D5:.5 G5 Bb5 | G5:2 E5 C5 | C5:.5 F5:.5 A5 C6:.5 A5:1.5 | G5 E5 F#5:.5 A5:.5 C6 | Bb5:.5 A5:.5 G5 E5 G5 | F5:3 -"
    A2 = swap(A, b2="A5:.5 C6:.5 F6 D6:.5 C6:1.5", b4="E5:.5 F5:.5 G5 Bb5 G5", b7="Bb5:.5 D6:.5 C6 Bb5:.5 G5:.5 E5")
    B = "D6:2 C6:.5 Bb5:.5 A5 | G5 Bb5 Db6:2 | C6:1.5 A5:.5 F5 A5 | F#5 A5 C6:2 | B5:1.5 A5:.5 G5 F5 | D5 G5 B5:2 | Bb5 G5 F5 D5 | E5 G5 C6 -"
    C = "-:.5 F5:.5 G5:.5 A5:.5 -:2 | -:.5 F5:.5 A5:.5 C6:.5 -:2 | -:.5 D6:.5 C6:.5 A5:.5 G5 F5 | E5:.5 G5:.5 C6 -:2 | -:.5 F5:.5 G5:.5 A5:.5 -:2 | -:.5 D6:.5 C6:.5 A5:.5 -:2 | G5:.5 A5:.5 Bb5 D6 Bb5 | C6:2 -:2"
    ca, cb = "F | Dm7 | Gm7 | C7 | F | Am7 D7 | Gm7 C7 | F", "Bbmaj7 | Bbm6 | F/A | D7 | G7 | G9 | C9sus | C7"
    cc = "F | F7 | Bbmaj7 | C7 | F | Dm7 | Gm7 | C7"
    form = [(ca, A, 0), (ca, A2, 1), (cb, B, 1), (ca, A2, 2), (cc, C, 0), (cb, B, 2), (ca, A2, 2), (ca, A, 3)]
    s = Song(104, 4 + len(form) * 32 + 4, .61, room=.7, wet=-14)
    s.track("lead", 0, .04, 1); s.track("uke", -8, -.38, -2, 180, None, 0.55); s.track("bass", -10, 0, -30, None, 900); s.track("glock", -14, .42, 3, 500)
    s.track("drums", -19, .1, -4, 200, None, 0.0); s.track("kick", -15, 0, -30, None, None, 0.0); s.track("answer", -7, .3, 1, 250)
    strum = [(0, .4, .8), (1, .3, 1), (1.5, .3, .6), (2.5, .3, .7), (3, .3, .95), (3.5, .25, .55)]
    comp(s, "uke", uke, chords("F | C7"), 0, strum, 64, 4, .5, roll=.016)
    groove(s, 0, 1, wood="5...3...4...3.3.")
    at = 4
    for i, (c, m, full) in enumerate(form):
        ch, mel = chords(c), tune(m, 4); at = 4 + i * 32
        quiet = c == cc
        comp(s, "uke", uke, ch, at, strum if not quiet else [(0, .3, .8), (2, .3, .8), (3, .3, .7)], 64, 4 if full else 3, .55, mel, .016)
        if quiet: s.tune("answer", marimba, mel, at, .7, -12); s.tune("lead", "ocarina", [(p, b, d) for p, b, d in tune("-:4 | -:2 C6:.5 A5:.5 F5 | -:4 | -:2 Bb5:.5 G5:.5 E5 | -:2 C6:.5 A5:.5 C6 | -:2 F6 D6 | -:4 | -:2 G5 C6", 4)], at, .7)
        else: s.tune("lead", "ocarina", mel, at, .78)
        walk(s, ch, at, [(0, .5, "r"), (2, .5, "5", .8)] if full < 2 else [(0, .5, "r"), (1.5, .3, "r", .6), (2, .5, "5", .85), (3.5, .3, "n", .6)])
        if full >= 1: groove(s, at, 8, kick="6.......5......." if full < 3 else "6.....3.5.......", snap="....5.......5...", shaker="3.2.4.2.3.2.4.2." if full > 1 else "................", wood="................/............3.4.")
        else: groove(s, at, 8, wood="5...3...4...3.3.")
        if full >= 2 and not quiet:
            for b, n in ((3, 0), (7, 0), (15, 1), (23, 0), (31, 1)):
                l = ladder([x for x in ch if x[0] <= b][-1], 77, 3); [s.note("glock", glock, l[n + j], at + b + j * .5, 1, .6 - .1 * j) for j in (0, 1) if clear_of(l[n + j], b + j * .5, 1, mel)]
        if full == 3: s.tune("answer", uke, mel, at, .5, -12)
    end = at + 32
    comp(s, "uke", uke, chords("F6"), end, [(0, 3, 1)], 65, 4, .6, roll=.05); s.note("glock", glock, midi("F6"), end + .5, 2, .5); s.note("bass", bass, 41, end, 1, .7)
    return s


def slow_kettle():
    """Lo-fi for the first cup: a vibraphone over soft electric piano chords."""
    global _bar; _bar = 4
    A = "-:.5 G5:.5 Bb5:.5 D6:1.5 C6:.5 Bb5:.5 | G5:1.5 Eb5:.5 F5:.5 G5:1.5 | -:.5 Ab5:.5 C6:.5 Eb6:1.5 D6:.5 C6:.5 | D6 Bb5:.5 G5:2.5 | -:.5 G5:.5 Bb5:.5 D6:1.5 F6:.5 D6:.5 | Bb5:1.5 G5:.5 E5 G5:.5 Bb5:.5 | Ab5 G5:.5 F5 C5:.5 Eb5 | F5 D5:.5 Eb5:2.5"
    A2 = swap(A, b2="Bb5 G5:.5 Eb5:.5 F5:.5 G5:1.5", b4="C6:.5 D6:.5 Bb5:.5 G5:1.5 F5", b7="C6 Ab5:.5 G5:.5 F5:.5 Eb5:.5 C5", b8="D5:.5 F5:.5 Eb5:3")
    B = "C6:1.5 Bb5:.5 G5:2 | Bb5:1.5 F5:.5 D5:2 | Eb5:.5 G5:.5 Bb5:.5 D6 C6:.5 G5 | Ab5 F5 G5 Db6 | C6:1.5 Eb6:.5 C6:.5 Bb5:1.5 | B5:1.5 Ab5:.5 F5:2 | G5:1.5 Bb5:.5 D6 Bb5 | C6 Ab5 G5 F5"
    C = "Eb6:3 -:1 | -:.5 D6:.5 C6:.5 Bb5:.5 G5:2 | Ab5:3 -:1 | -:.5 Bb5:.5 Ab5:.5 G5:.5 F5:2 | Eb6:3 -:1 | -:.5 D6:.5 F6:.5 D6:.5 Bb5:2 | C6:1.5 Ab5:.5 F5:2 | D5:.5 F5:.5 Ab5:.5 C6:.5 Bb5:2"
    ca = "Ebmaj9 | Cm9 | Fm9 | Bb13 | Ebmaj9 | Gm7 C7b9 | Fm9 | Bb9sus"
    cb = "Abmaj9 | Gm7 | Cm9 | Bbm9 Eb9 | Abmaj9 | Abm6 | Ebmaj9 | Fm9 Bb13"
    cc = "Cm9 | Cm9 | Fm9 | Fm9 | Cm9 | Gm7 | Abmaj9 | Bb9sus"
    form = [(ca, A, 1), (ca, A2, 2), (cb, B, 2), (ca, A2, 3), (cc, C, 0), (cb, B, 3)]
    s = Song(76, 16 + len(form) * 32 + 32 + 4, .59, pair=.5, room=1.0, wet=-13, human=.010)
    s.track("lead", 0, .10, 2, 250); s.track("keys", -6.5, -.12, -1, 150, 3600, 0.55); s.track("bass", -9, 0, -30, None, 700)
    s.track("drums", -17, .05, -6, 180, 8500, 0.0); s.track("kick", -13, 0, -30, None, None, 0.0); s.track("guitar", -11, -.45, 1, 220, None, 0.55)
    stab = [(0, 1.6, .9), (1.75, .5, .55), (2.5, 1.2, .75)]
    beat = dict(kick="7.........5...../7......4..5.....", snare="....6.......6...", hat="4.3.4.3.4.3.4.33")
    comp(s, "keys", rhodes, chords("Ebmaj9 | Cm9 | Fm9 | Bb13"), 0, [(0, 3.6, .9)], 58, 4, .5, roll=.03)
    s.tune("lead", vibes, tune("-:4 | -:2 Bb5:.5 G5:1.5 | -:4 | -:2 D6:.5 Bb5:1.5"), 0, .6)
    for i, (c, m, full) in enumerate(form):
        ch, mel = chords(c), tune(m); at = 16 + i * 32
        comp(s, "keys", rhodes, ch, at, stab if full else [(0, 3.5, .85)], 58, 4, .5, mel, .012, .006)
        s.tune("lead", vibes, mel, at, .72, legato=1.1)
        if full:
            walk(s, ch, at, [(0, .9, "r"), (1.75, .3, "r", .55), (2.5, .7, "5", .8), (3.5, .35, "n", .6)])
            groove(s, at, 8, **(beat if full > 1 else dict(kick="6.........4.....", rim="....5.......5...")), skip=(7,) if full == 2 else ())
        else: walk(s, ch, at, [(0, 1, "r", .8)]); groove(s, at + 16, 4, rim="....4.......4...", hat="3...3...3...3...")
        if full == 3:
            for c1 in ch:
                l = ladder(c1, 67, 4)
                for off, k in ((.75, 1), (1.25, 2), (3.25, 3)):
                    if off < c1[1] and clear_of(l[k], c1[0] + off, .5, mel): s.note("guitar", jazz, l[k], at + c1[0] + off, .3, .45)
    at = 16 + len(form) * 32; ch, mel = chords(ca), tune(swap(A, b7="C6 Ab5:.5 G5 F5:.5 D5", b8="Eb5:4"))
    ch = chords("Ebmaj9 | Cm9 | Fm9 | Bb13 | Ebmaj9 | Gm7 C7b9 | Fm9 Bb13 | Ebmaj9")
    mel = tune(swap(A, b7="Ab5 G5:.5 F5:.5 D5 F5", b8="Eb5:.5 G5:.5 Bb5:3"))
    comp(s, "keys", rhodes, ch, at, stab, 58, 4, .46, mel); s.tune("lead", vibes, mel, at, .62, legato=1.1)
    walk(s, ch, at, [(0, .9, "r"), (2.5, .7, "5", .75)]); groove(s, at, 6, rim="....4.......4...", kick="5.........4.....")
    comp(s, "keys", rhodes, chords("Ebmaj9"), at + 32, [(0, 4, .8)], 58, 4, .45, roll=.05); s.note("lead", vibes, midi("G6"), at + 32.5, 3, .4)
    return s


def last_log():
    """By the campfire: one steel guitar sings, the other rocks underneath."""
    global _bar; _bar = 4
    A = "D5:1.5 B4:.5 G4 B4 | D5 G5:2 F#5 | E5:1.5 D5:.5 C5 E5 | D5:3 A4 | B4:1.5 E5:.5 G5 F#5 | E5:2 G5 E5 | D5:1.5 B4:.5 G4 A4 | A4:3 -"
    A2 = swap(A, b4="D5:2 F#5 A5", b5="B5:1.5 G5:.5 E5 F#5", b7="D5:1.5 B4:.5 A4 F#4", b8="G4:3 -")
    B = "G5:1.5 F#5:.5 E5 B4 | D5:2 F#5:2 | E5:1.5 D5:.5 E5 G5 | D5:3 B4 | C5 E5 A5:1.5 G5:.5 | G5:2 E5 B4 | C5 E5 D5 C5 | A4:2 D5 F#5"
    C = "-:.5 E5:.5 G5:.5 C6:.5 B5 G5 | D5:3 - | -:.5 C5:.5 E5:.5 A5:.5 G5 E5 | D5:2 B4 - | -:.5 E5:.5 G5:.5 C6:.5 D6 B5 | G5:2 F#5:.5 G5:.5 A5 | E5:1.5 F#5:.5 G5:2 | A5:2 F#5 D5"
    ca, ca2, cb = "G | G/B | C | D | Em | C | G/D | D", "G | G/B | C | D | Em | C | D | G", "Em | Bm | C | G | Am | Em | C | D"
    cc = "Cadd9 | G/B | Am7 | G | Cadd9 | Em7 | Am7 | D"
    form = [(ca, A, 0), (ca2, A2, 1), (cb, B, 1), (ca2, A2, 2), (cc, C, 0), (cb, B, 2), (ca2, A2, 2)]
    s = Song(84, 8 + len(form) * 32 + 12, .53, room=.8, wet=-15, human=.009)
    s.track("lead", 0, .12, 1, 150); s.track("rock", -7, -.35, -1, 170, None, 0.55); s.track("bass", -11, 0, -30, None, 700); s.track("drums", -16, .15, -2, 150)
    s.track("third", -9, .45, 1, 250, None, 0.55); s.track("spark", -14, -.5, 4, 600)
    travis = [0, 2, 1, 3, 2, 4, 1, 3]
    arp(s, "rock", nylon, chords("G | Cadd9"), 0, travis, .5, 55, .55, hold=1.2)
    for i, (c, m, full) in enumerate(form):
        ch, mel = chords(c), tune(m); at = 8 + i * 32
        arp(s, "rock", nylon, ch, at, travis if c != cc else [0, 2, 3, 4, 3, 2, 3, 2], .5, 55 if c != cc else 59, .5 + .04 * full, mel, 1.2)
        s.tune("lead", steel, mel, at, .72 + .03 * full, legato=1.25)
        walk(s, ch, at, [(0, .9, "r"), (2, .8, "5", .7)] if c != cc else [(0, .9, "r", .8)])
        if full: groove(s, at, 8, frame="5.......3......." if full == 1 else "5.....2.4.......", tap="....3.......3..." if full == 1 else "....4.......4.3.")
        if full == 2:
            under = {"b": "B4:2 G4:2 | F#4:2 D5:2 | G4:2 C5:2 | B4:3 G4 | E4:2 C5:2 | B4:2 G4:2 | G4:2 E4:2 | F#4:2 A4:2", "a": "B4:2 D4:2 | B4:2 D5:2 | C5:2 G4:2 | F#4:3 - | G4:2 B4:2 | C5:2 C5:2 | A4:2 D4:2 | B4:3 -"}["b" if c == cb else "a"]
            s.tune("third", nylon, tune(under), at, .55, legato=1.2)
            for b in (12, 28): 
                l = ladder([x for x in ch if x[0] <= b][-1], 79, 3)
                for k in range(3): s.note("spark", harp, l[k], at + b + 1 + k * .5, 1, .45)
    end = 8 + len(form) * 32
    arp(s, "rock", nylon, chords("Cadd9 | G/B"), end, travis, .5, 55, .45, hold=1.2); s.tune("lead", steel, tune("-:.5 E5:.5 D5:3 | -:.5 B4:.5 A4:.5 G4:2.5"), end, .6)
    roll_out(s, "rock", nylon, "G2 D3 G3 B3 D4 G4", end + 8, .09, 4, .6); s.note("lead", steel, midi("G5"), end + 8.6, 3, .45)
    return s


def coal_and_copper():
    """Lo-fi for the late shift at the forge: electric piano, warm and a bit cheeky, on a head-nodding beat."""
    global _bar; _bar = 4
    A = "F#5:.75 A5:.25 C#6:.5 B5:.5 A5:.5 E5:1.5 | F#5:.75 A5:.25 E5:.5 C#5:2.5 | D5:.75 F#5:.25 A5:.5 C#6:.5 B5:.5 F#5:1.5 | G#5:.5 E5:.5 C#5:1.5 -:.5 C#5:.5 E5:.5 | F#5:.75 A5:.25 C#6:.5 E6:.5 C#6:.5 A5:1.5 | B5:.75 A5:.25 F#5:.5 E5 F#5:1.5 | D5:.5 C#5:.5 B4:.5 D5:.5 F#5 A5 | G#5 F#5:.5 E5:.5 C#5:2"
    A2 = swap(A, b2="F#5:.75 A5:.25 E5:.5 C#5:1.5 E5:.5 F#5:.5", b4="G#5:.5 B5:.5 G#5:.5 E5:2.5", b8="G#5:.5 E5:.5 F#5:3")
    B = "C#6:1.5 B5:.5 G#5 E5 | B5:1.5 G#5:.5 E5:2 | A5:.5 C#6:.5 E6 C#6:.5 A5:1.5 | F#5 A5 E5:2 | D6:1.5 C#6:.5 A5 F#5 | E5 G#5 B5:2 | A5:.5 F#5:.5 E5:.5 F#5:1.5 C#5 | B4 D5 F#5:2"
    C = "-:1.5 C#5:.25 E5:.25 F#5:2 | -:1.5 E5:.25 F#5:.25 A5:2 | -:1.5 F#5:.25 A5:.25 B5:1 A5 | G#5:.5 E5:.5 C#5:3 | -:1.5 C#5:.25 E5:.25 F#5:2 | -:1.5 A5:.25 C#6:.25 E6:2 | D6:.5 C#6:.5 A5:.5 F#5:2.5 | E5:.5 G#5:.5 B5:3"
    ca, cb = "F#m9 | Dmaj9 | Bm9 | C#m7 | F#m9 | Dmaj9 | Bm9 | C#m7", "Amaj9 | E/G# | F#m9 | Dmaj9 | Bm9 | C#m7 | Dmaj9 | E9sus"
    form = [(ca, A, 1), (ca, A2, 2), (cb, B, 2), (ca, C, 0), (ca, A2, 3), (cb, B, 3), (ca, A2, 3)]
    s = Song(88, 16 + len(form) * 32 + 8, .60, pair=.5, room=.6, wet=-16, human=.008)
    s.track("lead", 0, .05, 1, 200, 2300); s.track("chop", -9, -.42, 0, 150, 3800, 0.55); s.track("bass", -10, 0, -30, None, 800, 0.0); s.track("drums", -14.5, .05, -6, 180, 9000, 0.0)
    s.track("kick", -12, 0, -30, None, None, 0.0); s.track("mar", -11, .42, 1, 250, None, 0.55)
    beat = dict(kick="8..3......7...../8......3..7..4..", snare="....7.......7..2", hat="5.3.4.324.3.4.3.")
    chop = [(.5, .25, .8), (1.75, .2, .6), (2.5, .3, .9), (3.5, .2, .5)]
    riff = lambda ch, at, mel, v: [s.note("mar", marimba, ladder(c, 66, 4)[k], at + c[0] + o, .5, v) for c in ch for o, k in ((0, 0), (.75, 2), (1.5, 1), (2.25, 3), (3, 2)) if o < c[1] and clear_of(ladder(c, 66, 4)[k], c[0] + o, .5, mel)]
    riff(chords("F#m9 | Dmaj9 | Bm9 | C#m7"), 0, [], .6); groove(s, 8, 2, hat="4.3.4.3.4.3.4.3.", rim="............5...")
    for i, (c, m, full) in enumerate(form):
        ch, mel = chords(c), tune(m); at = 16 + i * 32
        s.tune("lead", rhodes, mel, at, .74, legato=.95)
        if full: comp(s, "chop", jazz, ch, at, chop, 58, 3, .5, mel, .004)
        if full != 1: riff(ch, at, mel, .5 if full else .65)
        walk(s, ch, at, [(0, .6, "r"), (.75, .25, "r", .6), (2.5, .5, "8", .55), (3.5, .3, "n", .65)] if full else [(0, .7, "r"), (2.5, .4, "5", .6)])
        if full: groove(s, at, 8, **beat, skip=(7,) if i == 2 else ())
        else: groove(s, at, 8, kick="6...............", rim="....4.......5...", hat="4...3...4...3...")
        if full == 3 and c == cb: comp(s, "lead", rhodes, ch, at, [(2.5, 1, .55)], 66, 2, .4, mel)
    end = 16 + len(form) * 32
    comp(s, "chop", jazz, chords("Dmaj9 | F#m9"), end, [(0, 3, 1)], 58, 3, .5, roll=.03); s.tune("lead", rhodes, tune("F#5:.75 A5:.25 E5:.5 C#5:2.5 | A4:.5 C#5:.5 F#5:3"), end, .6)
    s.note("bass", bass, 38, end, .9, .7); s.note("bass", bass, 42, end + 4, .9, .7)
    return s


def snow_on_the_sill():
    """Snow outside: a music box waltz with a harp."""
    global _bar; _bar = 3
    A = ("Eb6:2 C6 | Bb5:2 Eb6 | Ab5 C6 F6 | Eb6:3 | F6:2 Db6 | Eb6:2 C6 | Db6 C6:.5 Bb5:.5 Ab5 | Bb5:3 | "
         "Eb6:2 C6 | Bb5:2 Eb6 | Ab5 C6 Ab6 | G6:2 Eb6 | F6 Eb6 Db6 | Db6 Bb5 G5 | Ab5:3 | -:3")
    B = ("C6:1.5 Db6:.5 C6 | Ab5:2 F5 | C6:1.5 Bb5:.5 Ab5 | G5:3 | C6:1.5 Db6:.5 C6 | F6:2 Db6 | Eb6 C6 Ab5 | Bb5:3 | "
         "F6:2 Db6 | E6:2 Db6 | Eb6:2 C6 | A5 C6 Eb6 | Db6 F6 Ab6 | G6 F6:.5 Db6:.5 Bb5 | Ab5:3 | - Bb5 Db6")
    C = ("E6:2 B5 | G#5:2 B5 | C#6:2 A5 | E5:3 | F#6:2 E6 | D#6:2 B5 | C#6 A5 F#5 | G#5:3 | "
         "Ab5 C6 Eb6 | Ab6:2 G6 | F6:2 Db6 | Ab5:3 | Bb5 Db6 F6 | Eb6:2 Db6 | Bb5:3 | -:3")
    ca = "Ab | Eb/G | Fm | Cm | Db | Ab/C | Bbm7 | Eb7 | Ab | Eb/G | Fm | Cm | Db | Eb7 | Ab | Ab"
    cb = "Fm | Db | Ab | Eb | Fm | Db | Ab/C | Eb | Db | Dbm6 | Ab/C | F7 | Bbm7 | Eb7 | Ab | Eb7"
    cc = "E | E/G# | A | E | F#m7 | B | A | E/G# | Ab | Ab/C | Db | Db | Bbm7 | Eb7 | Eb9sus | Eb7"
    form = [(ca, A, 0), (ca, A, 1), (cb, B, 1), (ca, A, 2), (cc, C, 0), (cb, B, 2), (ca, A, 3)]
    s = Song(116, 12 + len(form) * 48 + 9, room=1.4, wet=-12, human=.011)
    s.track("lead", 0, .06, 1, 300); s.track("harp", -7.5, -.30, 1, 190, None, 0.55); s.track("piano", -9, .25, 0, 200, None, 0.55); s.track("bass", -12, 0, -30, None, 600); s.track("bells", -15, .5, 4, 600); s.track("drums", -20, -.1, 0, 300)
    up = [0, 2, 3, 4, 3, 2]
    arp(s, "harp", harp, chords("Ab | Db | Ab | Eb7", 3), 0, up, .5, 56, .5)
    for i, (c, m, full) in enumerate(form):
        ch, mel = chords(c, 3), tune(m, 3); at = 12 + i * 48
        if full or c == cc: arp(s, "harp", harp, ch, at, up if full != 1 else [0, None, 2, None, 3, None], .5, 56, .5, mel)
        s.tune("lead" if c != cc else "piano", musicbox if c != cc else felt, mel, at, .7 if c != cc else .66, 0 if c != cc else -12, legato=1.3)
        if c == cc:   # the music box only answers here
            for b in (3, 9, 15, 21, 27, 33, 39, 45):
                c1 = ch[b // 3]; l = ladder(c1, 80, 4); s.note("lead", musicbox, l[1], at + b + 1, 1, .5); s.note("lead", musicbox, l[2], at + b + 2, 1, .42)
        elif full != 1: comp(s, "piano", felt, ch, at, [(1, .8, .8), (2, .8, .65)] if full else [(0, 2.6, .8)], 60, 3, .4, mel, .02)
        if full: walk(s, ch, at, [(0, 1, "r")])
        if full >= 2: groove(s, at, 16, 3, brush="....3...3...", tap="2...........")
        if full == 3:
            for p, b, d in mel:
                if d >= 2 and p < 90: s.note("bells", glock, p + (12 if p < 82 else 0), at + b + 1, 1, .4)
    end = 12 + len(form) * 48
    s.tune("lead", musicbox, tune("Eb6:2 C6 | Ab5:3", 3), end, .5); arp(s, "harp", harp, chords("Db | Ab", 3), end, up, .5, 56, .42); roll_out(s, "harp", harp, "Ab2 Eb3 Ab3 C4 Eb4 Ab4 C5", end + 6, .28, 4, .5)
    return s


def window_seat():
    """Lo-fi for a grey afternoon: a mellow electric guitar takes its time."""
    global _bar; _bar = 4
    A = "B4:.5 D5:.5 E5 G5:.5 E5:1.5 | -:.5 E5:.5 G5:.5 F#5:1.5 C#5 | B4:1.5 G4:.5 C5:.5 E5:1.5 | D5:2 -:.5 B4:.5 A4:.5 F#4:.5 | B4:.5 D5:.5 E5 G5:.5 B5:1.5 | A5 G5:.5 E5 F#5:.5 E5 | G5:1.5 E5:.5 D5:.5 B4:1.5 | D5 B4:3"
    A2 = swap(A, b2="-:.5 E5:.5 G5:.5 A5:.5 F#5 E5:.5 C#5:.5", b4="D5:1.5 F#5:.5 A5:.5 F#5:1.5", b8="D5:.5 F#5:.5 E5:3")
    B = "C5:.5 E5:.5 G5 B5:.5 A5:1.5 | F#5:1.5 E5:.5 D5:2 | B4:.5 D5:.5 F#5 A5:.5 G5:1.5 | E5:1.5 D5:.5 E5:2 | C5:.5 E5:.5 G5 C6:.5 B5:1.5 | A5 F#5 D#5 C5 | B4 E5 G5:.5 F#5:1.5 | E5:3 -"
    C = "-:2 G5:.5 F#5:.5 D5 | E5:3 - | -:2 A5:.5 G5:.5 E5 | F#5:3 - | -:2 G5:.5 A5:.5 B5 | D6:1.5 B5:.5 G5:2 | -:1 E5:.5 G5:.5 A5:.5 B5:1.5 | A5 F#5 D#5:2"
    ca, cb = "Em9 | A9 | Cmaj7 | Bm7 | Em9 | A9 | Cmaj7 | Bm7", "Am9 | D13 | Gmaj9 | Cmaj7 | Am9 | B7b9 | Em9 | Em9"
    cc = "Gmaj9 | Cmaj9 | Am9 | Bm7 | Cmaj9 | Gmaj9 | Am9 | B7"
    form = [(ca, A, 1), (ca, A2, 2), (cb, B, 2), (ca, A2, 2), (cc, C, 0), (cb, B, 3), (ca, A2, 3)]
    s = Song(80, 16 + len(form) * 32 + 8, .57, pair=.5, room=.9, wet=-13, human=.010)
    s.track("lead", 0, .08, 1.5, 160); s.track("piano", -8, -.28, 0, 150, 4200, 0.55); s.track("bass", -10, 0, -30, None, 750, 0.0); s.track("drums", -17, .05, -5, 180, 8500, 0.0)
    s.track("kick", -13, 0, -30, None, None, 0.0); s.track("vib", -13, .48, 4, 350)
    beat = dict(kick="7.....4..5....../7.....4..5....3.", snare="....6..2....6...", hat="4.4.4.4.4.4.4.43")
    comp(s, "piano", felt, chords("Em9 | A9 | Cmaj7 | Bm7"), 0, [(0, 1.9, .9), (2.5, 1.2, .6)], 58, 3, .45, roll=.02); groove(s, 8, 2, hat="4...4...4...4.4.")
    for i, (c, m, full) in enumerate(form):
        ch, mel = chords(c), tune(m); at = 16 + i * 32
        s.tune("lead", jazz, mel, at, .72, legato=1.05, late=.008)
        if c == cc: arp(s, "piano", felt, ch, at, [0, 1, 2, 3, 4, 3, 2, 1], .5, 62, .42, mel, 1.4)
        else: comp(s, "piano", felt, ch, at, [(0, 1.4, .9), (1.5, .4, .55), (3, .8, .7)] if full > 1 else [(0, 1.9, .9), (2.5, 1.2, .6)], 58, 3, .45, mel, .014)
        walk(s, ch, at, [(0, .8, "r"), (1.5, .3, "8", .5), (2.25, .6, "5", .75), (3.5, .3, "n", .6)] if full else [(0, .9, "r", .8)])
        if full: groove(s, at, 8, **beat, skip=(7,) if i in (1, 2) else ())
        else: groove(s, at, 8, brush="....4.......4...", hat="3.......3.......")
        if full == 3:
            for c1 in ch:
                l = ladder(c1, 74, 4)
                for o, k in ((2, 2), (2.5, 1)):
                    if clear_of(l[k], c1[0] + o, 1, mel): s.note("vib", vibes, l[k], at + c1[0] + o, 1.2, .4)
    end = 16 + len(form) * 32
    comp(s, "piano", felt, chords("Cmaj7 | Em9"), end, [(0, 3.6, .9)], 62, 4, .42, roll=.05); s.tune("lead", jazz, tune("G5:1.5 E5:.5 D5:.5 B4:1.5 | F#4:.5 G4:.5 B4:.5 E5:2.5"), end, .6); s.note("bass", bass, 36, end, .9, .6); s.note("bass", bass, 40, end + 4, .9, .6)
    return s


def the_long_table():
    """The inn on a good evening: a hammered dulcimer leads, hands and feet keep time."""
    global _bar; _bar = 4
    A = "A5:.5 C#6:.5 E6 C#6:.5 A5:.5 B5:.5 C#6:.5 | D6 B5:.5 G5:.5 B5 D6 | F#5:.5 A5:.5 D6:.5 A5:.5 F#5 A5 | E5 A5:.5 B5:.5 C#6:2 | A5:.5 C#6:.5 E6 F#6:.5 E6:.5 C#6:.5 A5:.5 | B5:.5 D6:.5 G6 D6:.5 B5:.5 G5 | E5:.5 G5:.5 B5:.5 G5:.5 F#5:.5 G5:.5 B5 | A5:2 A5 -"
    A2 = swap(A, b4="E5:.5 F#5:.5 A5:.5 B5:.5 C#6:.5 B5:.5 A5", b7="E6:.5 D6:.5 B5:.5 G5:.5 F#5:.5 G5:.5 B5")
    B = "F#6 D6:.5 A5:.5 D6 E6:.5 F#6:.5 | E6 C#6:.5 A5:.5 C#6:2 | D6 B5:.5 G5:.5 B5 C#6:.5 D6:.5 | A5 F#5:.5 A5:.5 D6:2 | F#6 D6:.5 A5:.5 D6 F#6 | E6:.5 F#6:.5 E6:.5 C#6:.5 A5 C#6 | B5:.5 A5:.5 G5:.5 A5:.5 B5 D6 | C#6 B5:.5 G5:.5 A5:2"
    C = "B5:1.5 C#6:.5 D6 B5 | F#5:3 A5 | G5:1.5 A5:.5 B5 D6 | C#6:2 A5:2 | B5:1.5 C#6:.5 D6 F#6 | E6:1.5 D6:.5 C#6 A5 | G5 B5 A5 G5 | E5:.5 F#5:.5 G5:.5 B5:.5 E5:2"
    ca, cb, cc = "A | G | D | A | A | G | Em | A", "D | A | G | D | D | A | G | A", "Bm | F#m | G | A | Bm | A | G | Em"
    form = [(ca, A, 0), (ca, A2, 1), (cb, B, 2), (ca, A2, 2), (cc, C, 0), (cc, C, 1), (cb, B, 2), (ca, A, 3), (cb, B, 3), (ca, A2, 3)]
    s = Song(121, 8 + len(form) * 32 + 4, .535, room=.55, wet=-15, human=.007)
    s.track("lead", 0, .08, 1, 200); s.track("high", -9, .35, 2, 400, None, 0.55); s.track("strum", -9, -.40, -2, 200, None, 0.55); s.track("bass", -10, 0, -30, None, 800); s.track("drums", -13, .1, -3, 90); s.track("harp", -10, .4, 1, 250, None, 0.55)
    strum = [(0, .35, .9), (1, .3, .7), (1.5, .3, .5), (2, .35, .85), (3, .3, .7), (3.5, .3, .55)]
    comp(s, "strum", nylon, chords("A | G"), 0, strum, 57, 3, .6, roll=.012); groove(s, 0, 2, frame="6.......5.......", tap="....4.......4.3.")
    for i, (c, m, full) in enumerate(form):
        ch, mel = chords(c), tune(m); at = 8 + i * 32; low = [(p - 12, b, d) for p, b, d in mel]
        s.tune("lead", dulcimer, low, at, .74)
        if full: comp(s, "strum", nylon, ch, at, strum, 57, 3, .6, low, .011)
        else: arp(s, "harp", harp, ch, at, [0, 2, 4, 2, 3, 2, 4, 2], .5, 57, .5, low, .5)
        walk(s, ch, at, [(0, .4, "r"), (2, .4, "5", .8)] if full < 3 else [(0, .4, "r"), (1.5, .3, "r", .6), (2, .4, "5", .85), (3, .3, "8", .6)])
        if full == 1: groove(s, at, 8, frame="6.......5.......", tap="....4.......4.3.")
        if full >= 2: groove(s, at, 8, frame="7.....3.6.......", tap="..3.5.3...3.5.33", snap="....6.......6..." if full == 3 else "................", shaker="3.2.3.2.3.2.3.2.")
        if full == 3: s.tune("high", dulcimer, mel, at, .5)
        if c == cc and full: s.tune("high", harp, [(p, b, d) for p, b, d in tune("D6:2 F#6:2 | C#6:3 - | B5:2 D6:2 | E6:2 C#6:2 | D6:2 B5:2 | C#6:2 E6:2 | B5:2 D6:2 | G5:2 B5:2")], at, .5)
    end = 8 + len(form) * 32
    for i, p in enumerate("A2 E3 A3 C#4 E4 A4".split()): s.note("strum", nylon, midi(p), end + i * .06, 3, .7)
    s.note("lead", dulcimer, midi("A4"), end, 3, .75); s.note("lead", dulcimer, midi("A5"), end + .06, 3, .6); s.note("bass", bass, 33, end, .9, .8); s.drum("drums", "frame", end, .7)
    return s


def paper_boats():
    """Lo-fi after the rain: a felt piano lets small boats go, in rolling threes."""
    global _bar; _bar = 4
    A = "D5:T F5:t A5:2 G5:T F5:t | C5:T F5:t G5:2 F5:T C5:t | D5:T G5:t Bb5:2 A5:T G5:t | G5 F5:T D5:t Bb4:2 | Eb5:T G5:t D6:2 C6:T Bb5:t | G5:T Bb5:t C6 G5:2 | A5 F5:T D5:t C5:2 | C5 Bb4:3"
    A2 = swap(A, b4="G5 F5:T D5:t F5 Bb5", b7="D5:T F5:t A5 Bb5 F5", b8="G5:T F5:t D5:T C5:t Bb4:2")
    B = "Bb5:2 A5:T G5:t D5 | F5:2 D5:T C5:t A4 | G4:T Bb4:t D5 F5:T G5:t Bb5 | F5:3 - | D6:2 C6:T Bb5:t G5 | Bb5 A5:T F5:t D5:2 | C5:T Eb5:t G5 C6:T Bb5:t G5 | F5:2 G5:T F5:t C5"
    C = "- D6:T C6:t Bb5:2 | - C6:T Bb5:t G5:2 | - Bb5:T A5:t F5:2 | - G5:T F5:t D5:2 | - Eb5:T F5:t G5 Bb5 | - F5:T G5:t A5 C6 | D6:3 - | C6 A5 G5 F5"
    ca, cb = "Bbmaj7 | F/A | Gm9 | Ebmaj9 | Cm9 | F9sus | Bbmaj9 | F9sus", "Gm9 | Dm7 | Ebmaj9 | Bb/D | Cm9 | Gm7 | Abmaj9 | F9sus"
    cc = "Ebmaj9 | Cm9 | Dm7 | Gm7 | Cm9 | F9sus | Bbmaj9 | F9"
    form = [(ca, A, 0), (ca, A2, 1), (cb, B, 1), (ca, A2, 2), (cc, C, 0), (cb, B, 2)]
    s = Song(70, 8 + len(form) * 32 + 20, .5, room=1.2, wet=-12, human=.012)
    s.track("lead", 0, .04, .5, 180, 3600); s.track("left", -8, -.22, 0, 150, 3500, 0.55); s.track("bass", -9, 0, -30, None, 650); s.track("drums", -18, .05, -4, 180, 8000, 0.0); s.track("kick", -14, 0, -30, None, None, 0.0)
    s.track("warm", -10, .30, 1, 220, 3000, 0.55)
    third = [0, 2, 3, 1, 2, 3]
    arp(s, "left", felt, chords("Bbmaj7 | F9sus"), 0, third, 1 / 3, 60, .4, hold=.9)
    for i, (c, m, full) in enumerate(form):
        ch, mel = chords(c), tune(m); at = 8 + i * 32
        s.tune("lead", felt, mel, at, .72, legato=1.15)
        if full: comp(s, "warm", rhodes, ch, at, [(0, 2.4, .85), (2 + 2 / 3, 1.1, .6)], 57, 3, .42, mel, .02)
        if full != 1: arp(s, "left", felt, ch, at, third if c != cc else [0, None, 2, None, 3, None], 1 / 3, 60, .38, mel, .8)
        if full: walk(s, ch, at, [(0, .9, "r"), (1 + 2 / 3, .3, "r", .5), (2, .8, "5", .75), (3 + 2 / 3, .25, "n", .55)])
        else: walk(s, ch, at, [(0, 1, "r", .75)])
        if full: groove(s, at, 8, kick="7....4......", rim="...5.....5..", hat="4.34.34.34.3" if full == 2 else "4..4..4..4..", brush="................"[:12] if full == 1 else "...4.....4..")
    end = 8 + len(form) * 32
    ch, mel = chords("Bbmaj7 | F/A | Gm9 Ebmaj9 | Cm9 F9sus"), tune("D5:T F5:t A5:2 G5:T F5:t | C5:T F5:t G5:2 F5:T C5:t | D5:T G5:t Bb5 G5 F5 | Eb5:T G5:t D6 C6:T Bb5:t G5")
    s.tune("lead", felt, mel, end, .6, legato=1.2); comp(s, "warm", rhodes, ch, end, [(0, 1.8, .85), (2, 1.8, .7)], 57, 3, .38, mel, .02); walk(s, ch, end, [(0, .9, "r", .8)])
    roll_out(s, "lead", felt, "Bb3 F4 D5 A5 C6", end + 16, .33, 4, .5); s.note("bass", bass, 34, end + 16, .9, .6)
    return s


def fern_and_footpath():
    """A walk in the forest: a flute ahead, marimba and harp like light between the trees. Two steps of three."""
    global _bar; _bar = 3
    A = "D5 E5:.5 F5 A5:.5 | G5 E5:.5 C5:1.5 | D5 G5:.5 B5 A5:.5 | A5:3 | D6 C6:.5 A5 F5:.5 | A5 G5:.5 F5 C5:.5 | E5 F5:.5 G5 E5:.5 | D5:2.5 -:.5"
    A2 = swap(A, b4="A5:2 F5:.5 G5:.5", b5="D6 E6:.5 D6 A5:.5", b6="B5 A5:.5 G5 D5:.5", b7="E5 G5:.5 E5 C5:.5", b8="D5:3")
    B = "C6:1.5 A5 C6:.5 | G5:2.5 E5:.5 | D5:.5 G5:.5 B5:.5 D6:1.5 | C6:2 B5:.5 A5:.5 | F5:.5 A5:.5 C6:.5 A5:1.5 | E5:.5 G5:.5 C6:.5 G5:1.5 | B5 A5:.5 G5 B5:.5 | A5:3"
    C = "A5:3 | F5:1.5 G5:1.5 | E5:3 | -:1.5 C5:.5 D5:.5 E5:.5 | F5:3 | D5:1.5 F5:1.5 | G5:3 | E5:1.5 A5:1.5"
    ca, ca2, cb, cc = "Dm | C | G | Dm | Dm | F | C | Dm", "Dm | C | G | Dm | Dm | G | C | Dm", "F | C | G | Am | F | C | G | Am", "Bbmaj7 | Bbmaj7 | Am7 | Am7 | Dm7 | Dm7 | G | Am"
    form = [(ca, A, 0), (ca2, A2, 0), (cb, B, 1), (ca, A, 2), (ca2, A2, 2), (cc, C, 0), (cc, C, 1), (cb, B, 2), (cb, B, 3), (ca, A, 3), (ca2, A2, 3), (cb, B, 1), (ca2, A2, 0)]
    s = Song(132, 24 + len(form) * 24 + 12, room=1.1, wet=-12, human=.008)
    s.track("lead", 0, .06, 1.5); s.track("mar", -7.5, -.35, 0, 200, None, 0.55); s.track("harp", -9.5, .38, 1, 220, None, 0.55); s.track("bass", -11, 0, -30, None, 700); s.track("drums", -15, .1, -2, 100); s.track("second", -7, -.15, 1)
    step = [0, 2, 1, 3, 1, 2]
    arp(s, "mar", marimba, chords("Dm | C | G | Dm | Dm | C | G | Dm", 3), 0, step, .5, 62, .55); arp(s, "harp", harp, chords("Dm | C | G | Dm", 3), 12, [0, None, None, 3, None, None], .5, 69, .45)
    for i, (c, m, full) in enumerate(form):
        ch, mel = chords(c, 3), tune(m, 3); at = 24 + i * 24
        if c == cc and full: s.tune("lead", harp, mel, at, .7); s.tune("second", "flute", tune("-:3 | D6:1.5 C6:1.5 | C6:2 A5:.5 B5:.5 | C6:3 | -:3 | A5:1.5 D6:1.5 | B5:3 | C6:3", 3), at, .6)
        else: s.tune("lead", "flute", mel, at, .76)
        arp(s, "mar", marimba, ch, at, step if c != cc else [0, None, 2, None, 1, None], .5, 62, .5 + .03 * full, mel)
        if full or c == cc: arp(s, "harp", harp, ch, at, [0, None, 2, 3, None, 4] if full > 1 else [0, None, None, 3, None, None], .5, 67, .45, mel, 1.2)
        walk(s, ch, at, [(0, .6, "r"), (1.5, .5, "5", .75)] if full else [(0, .7, "r", .8)])
        if full: groove(s, at, 8, 3, frame="5.....3....." if full < 3 else "6.....4...3.", shaker="............" if full == 1 else "3.2.2.3.2.2.", tap="......3..2.." if full > 1 else "............")
        if full == 3: s.tune("second", "flute", [(p - (4 if (p - 4) % 12 in (0, 2, 4, 5, 7, 9, 11) else 3), b, d) for p, b, d in mel if d >= 1], at, .5)
    end = 24 + len(form) * 24
    arp(s, "mar", marimba, chords("Dm | C | Dm", 3), end, step, .5, 62, .42); s.tune("lead", "flute", tune("A5:3 | G5:1.5 E5:1.5 | D5:4", 3) if False else [(81, 0, 3), (79, 3, 1.5), (76, 4.5, 1.5), (74, 6, 4)], end, .6)
    roll_out(s, "harp", harp, "D3 A3 D4 F4 A4 D5", end + 9, .3, 4, .5)
    return s


def flour_on_the_floor():
    """A lo-fi waltz in the bakery: a soft clarinet, brushes, a slow turn around the table."""
    global _bar; _bar = 3
    A = ("F#5:1.5 E5:.5 D5 | A4:2 B4 | D5:1.5 E5:.5 F#5 | E5:3 | A5:1.5 F#5:.5 E5 | D#5:1.5 F#5:.5 A5 | G5:2 F#5:.5 E5:.5 | C#5:2 E5 | "
         "F#5:1.5 E5:.5 D5 | C5:1.5 D5:.5 F#5 | B5:2 A5:.5 G5:.5 | Bb5:1.5 G5:.5 E5 | C#5 E5 A5 | F#5:2 D5 | E5 G5:.5 F#5:.5 E5 | D5:3")
    B = ("B4:.5 D5:.5 F#5:2 | A5:2 E5 | B4:.5 D5:.5 G5:2 | F#5:2 C#5 | D5:.5 F#5:.5 B5:2 | A#5 G5 E5 | F#5:2 D5:.5 C#5:.5 | B4:1.5 D5:.5 G#4 | "
         "B4:.5 D5:.5 F#5:2 | E5 A5:2 | G5 F#5 D5 | D#5:2 C5 | B4:.5 E5:.5 G5 F#5 | E5 C#5 F#5 | D5:3 | - A4 B4")
    ca = "Dmaj9 | D6 | Em9 | A13 | F#m7 | B7b9 | Em9 | A13 | Dmaj9 | D9 | Gmaj7 | Gm6 | F#m7 | Bm7 | Em9 | A9sus"
    cb = "Gmaj7 | F#m7 | Em9 | Dmaj7 | Gmaj7 | F#7b9 | Bm9 | E9 | Gmaj7 | F#m7 | Em9 | B7b9 | Em9 | A13 | Dmaj9 | A9sus"
    cc = "Bbmaj7 | Bbmaj7 | Am7 | Dm7 | Gm7 | C9 | Fmaj7 | A7"
    C = "D6:2 C6:.5 A5:.5 | F5:3 | G5 E5 C5 | F5:2 A5 | Bb5:2 A5:.5 G5:.5 | E5:1.5 D5:.5 Bb4 | C5:2 E5 | C#5 E5 G5"
    form = [(ca, A, 0), (cb, B, 1), (ca, A, 2), (cc, C, 0), (cc, C, 0), (cb, B, 2), (ca, A, 2)]
    s = Song(98, 12 + 48 * 5 + 24 * 2 + 9, .57, room=.8, wet=-13, human=.010)
    s.track("lead", 0, .05, 1, None, 3000); s.track("keys", -7.5, -.25, 0, 150, 3800, 0.55); s.track("bass", -9, 0, -30, None, 750); s.track("drums", -16, .05, -4, 180, 8500, 0.0); s.track("kick", -14, 0, -30, None, None, 0.0); s.track("pick", -8, .35, 1, 250, None, 0.55)
    waltz = [(1, .6, .85), (2, .7, .65)]
    comp(s, "keys", rhodes, chords("Dmaj9 | A9sus | Dmaj9 | A13", 3), 0, [(0, 2.6, .8)], 57, 3, .5, roll=.03); at = 12
    for i, (c, m, full) in enumerate(form):
        ch, mel = chords(c, 3), tune(m, 3); n = len(ch)
        solo = c == cc and i == 3
        if solo: s.tune("pick", vibes, mel, at, .7, legato=1.2)
        else: s.tune("lead", "clarinet", mel, at, .74)
        comp(s, "keys", rhodes, ch, at, waltz if full else [(0, 2.4, .8)], 57, 3, .48, mel, .014)
        walk(s, ch, at, [(0, 1, "r"), (2, .5, "5", .55)] if full else [(0, 1, "r", .8)])
        if full: groove(s, at, n, 3, kick="6...........", brush="....5.......", snare="........4..." if full == 1 else "........5.2.", hat="4...3.3.3.3." if full == 2 else "4...3...3...", skip=(15,) if i == 2 else ())
        else: groove(s, at, n, 3, brush="....3...3...")
        if full == 2: arp(s, "pick", uke, ch, at, [None, 1, None, 2, None, 3], .5, 66, .35, mel, .3)
        at += n * 3
    s.tune("lead", "clarinet", [(69, 0, 1), (74, 1, 1), (76, 2, 1), (78, 3, 4)], at, .6); comp(s, "keys", rhodes, chords("A9sus | Dmaj9", 3), at, [(0, 2.8, .8)], 61, 4, .45, roll=.05); s.note("bass", bass, 38, at + 3, .9, .6)
    return s


def pocketful_of_pebbles():
    """By the stream on an idle day: a thumb piano skips stones over a steel pan."""
    global _bar; _bar = 4
    A = "Ab5:.75 F5:.75 Db5:.5 Eb5:.5 F5:1.5 | Eb5:.75 C5:.75 Eb5:.5 Ab5:2 | F5:.75 Db5:.75 Db5:.5 F5:.5 Ab5:1.5 | Bb5:.75 Ab5:.75 F5:.5 Db5:2 | Ab5:.75 F5:.75 Db6:.5 C6:.5 Ab5:1.5 | Eb5:.75 Ab5:.75 C6:.5 Bb5:.5 Ab5:1.5 | F5:.75 Bb5:.75 Ab5:.5 F5 Eb5 | Db5:3 -"
    A2 = swap(A, b3="F5:.75 Ab5:.75 Db6:.5 Bb5:.5 Ab5:1.5", b7="Bb5:.75 Ab5:.75 F5:.5 Eb5 C5")
    B = "Db6 Bb5:.5 F5 Ab5:.5 Bb5 | C6 Ab5:.5 Eb5:2.5 | Ab5 C6:.5 Eb6 C6:.5 Ab5 | F5 Ab5:.5 Db6:2.5 | Bb5 Db6:.5 F6 Db6:.5 Bb5 | Gb5 Bb5:.5 Db6:1.5 Bb5 | Db6:.75 Ab5:.75 Gb5:.5 Eb5:2 | C5:.5 Eb5:.5 Ab5 C6 -"
    C = "-:.5 Bb4:.5 Db5:.5 F5:.5 -:2 | -:.5 C5:.5 Eb5:.5 Ab5:.5 -:2 | -:.5 Db5:.5 F5:.5 Bb5:.5 Ab5 F5 | Eb5:.5 F5:.5 Eb5:3 | -:.5 Bb4:.5 Db5:.5 F5:.5 -:2 | -:.5 C5:.5 Eb5:.5 C6:.5 -:2 | Bb5:.75 Ab5:.75 Gb5:.5 F5 Db5 | Eb5:3 -"
    ca, cb, cc = "Dbadd9 | Ab/C | Bbm7 | Gbmaj9 | Dbadd9 | Ab/C | Gbmaj9 | Db", "Gbmaj7 | Ab | Fm7 | Bbm7 | Gbmaj7 | Ebm7 | Ab9sus | Ab", "Gbmaj7 | Ab | Bbm7 | Ab/C | Gbmaj7 | Ab | Gbmaj7 | Ab9sus"
    form = [(ca, A, 0), (ca, A2, 1), (cb, B, 1), (ca, A2, 2), (cc, C, 0), (cb, B, 2), (ca, A, 3), (cb, B, 3), (ca, A2, 1)]
    s = Song(100, 16 + len(form) * 32 + 8, .52, pair=.5, room=1.0, wet=-13, human=.007)
    s.track("lead", 0, .05, 1, 200); s.track("pan", -7, -.28, 0, 170, None, 0.55); s.track("bass", -12, 0, -30, None, 700); s.track("drums", -18, .1, -3, 200, None, 0.0); s.track("kick", -14, 0, -30, None, None, 0.0); s.track("pluck", -10, .40, 1, 250, None, 0.55)
    roll = [(0, 0), (.75, 2), (1.5, 1), (2, 3), (2.75, 1), (3.5, 2)]
    def pans(ch, at, mel, v, few=False):
        for c in ch:
            l = ladder(c, 58, 5)
            for o, k in (roll[::2] if few else roll):
                if o < c[1] and clear_of(l[k], c[0] + o, .75, mel): s.note("pan", handpan, l[k], at + c[0] + o, 1, v * (1.1 if o == 0 else .9), .12 * (-1) ** k)
    pans(chords("Dbadd9 | Gbmaj9 | Dbadd9 | Ab9sus"), 0, [], .55); s.tune("lead", kalimba, tune("-:4 | -:4 | -:2 Ab5:.75 F5:.75 Db5:.5 | Eb5:2 -:2"), 0, .55)
    for i, (c, m, full) in enumerate(form):
        ch, mel = chords(c), tune(m); at = 16 + i * 32
        s.tune("lead", kalimba, mel, at, .72); pans(ch, at, mel, .52, c == cc)
        if full: walk(s, ch, at, [(0, .6, "r"), (1.5, .4, "r", .6), (2.75, .5, "5", .7)])
        if full >= 1: groove(s, at, 8, kick="6.....3...4....." if full > 1 else "6...............", shaker="4.2.3.2.4.2.3.2.", wood="................" if full == 1 else "...4..4....3....", snap="........5......." if full == 3 else "................")
        if full >= 2 or c == cc: arp(s, "pluck", uke if c != cc else harp, ch, at, [None, 2, None, 3, 1, None, 4, None] if c != cc else [0, 2, 3, 4, 5, 4, 3, 2], .5, 65, .42, mel, .4 if c != cc else 1.2)
        if full == 3: s.tune("pluck", kalimba, [(p + 12, b, d) for p, b, d in mel if d >= 1 and p < 86], at, .4)
    end = 16 + len(form) * 32
    pans(chords("Gbmaj9 | Dbadd9"), end, [], .42); s.tune("lead", kalimba, tune("Bb5:.75 Ab5:.75 F5:.5 Eb5:2 | Db5:.5 F5:.5 Ab5:.5 Db6:2.5"), end, .55)
    return s


#        file name               title                      style    seed
SONGS = {"shutters_open": (shutters_open, "Shutters Open", "Cozy", 101), "slow_kettle": (slow_kettle, "Slow Kettle", "Lo-fi", 102),
         "last_log": (last_log, "Last Log on the Fire", "Cozy", 103), "coal_and_copper": (coal_and_copper, "Coal and Copper", "Lo-fi", 104),
         "snow_on_the_sill": (snow_on_the_sill, "Snow on the Sill", "Cozy", 105), "window_seat": (window_seat, "Window Seat", "Lo-fi", 106),
         "the_long_table": (the_long_table, "The Long Table", "Cozy", 107), "paper_boats": (paper_boats, "Paper Boats", "Lo-fi", 108),
         "fern_and_footpath": (fern_and_footpath, "Fern and Footpath", "Cozy", 109), "flour_on_the_floor": (flour_on_the_floor, "Flour on the Floor", "Lo-fi", 110),
         "pocketful_of_pebbles": (pocketful_of_pebbles, "Pocketful of Pebbles", "Cozy", 111)}
EQ = {}   # a song that needs another balance of low and high gets it here: name -> function of the frequency

if __name__ == "__main__":
    import time
    args = sys.argv[1:]; out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "PachariGame", "Assets", "Pachari", "Resources", "Music")
    if "--out" in args: i = args.index("--out"); out = args[i + 1]; del args[i:i + 2]
    os.makedirs(out, exist_ok=True)
    for name in args or SONGS:
        fn, title, style, seed = SONGS[name]; t = time.time(); Y.reseed(seed); s = fn(); x = s.mix()
        y = Y.save(os.path.join(out, name + ".ogg"), x, -16.0, EQ.get(name), title=title)
        big = [k for k, v in s.tracks.items() if np.abs(v[-2000:]).max() > .02]
        print(f"{name}: {len(y) / Y.SR:.0f} s, built in {time.time() - t:.0f} s", "cut off at the end: " + str(big) if big else "", flush=True)
