#!/usr/bin/env python3
"""Timeline + soundtrack of the vertical reel: owner's voiceover, takbeer, Mixkit effects (Mixkit Free SFX License:
fine inside a video, never to be redistributed on their own, so v1.6/ is git-ignored).
Scene lengths follow the voice. Writes v1.6/timeline.json (read by PromoFull) and v1.6/mix.wav."""
import json
import subprocess
import sys
import tempfile
import wave
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parent
KIT = ROOT / "v1.6" / "mixkit"
SR = 48000


def load(path):
    # read the chunks by hand: afconvert writes "extensible" WAV headers the wave module refuses
    raw = Path(path).read_bytes()
    pos, ch, rate, data = 12, 2, SR, b""
    while pos + 8 <= len(raw):
        tag, size = raw[pos:pos + 4], int.from_bytes(raw[pos + 4:pos + 8], "little")
        body = raw[pos + 8:pos + 8 + size]
        if tag == b"fmt ":
            ch, rate = int.from_bytes(body[2:4], "little"), int.from_bytes(body[4:8], "little")
            assert int.from_bytes(body[14:16], "little") == 16, f"{path}: not 16-bit"
        elif tag == b"data":
            data = body
        pos += 8 + size + (size & 1)
    x = np.frombuffer(data[:len(data) // (2 * ch) * 2 * ch], "<i2").reshape(-1, ch) / 32768
    if ch == 1:
        x = np.repeat(x, 2, axis=1)
    if rate != SR:
        n = int(len(x) * SR / rate)
        x = np.stack([np.interp(np.arange(n) * rate / SR, np.arange(len(x)), x[:, c]) for c in range(2)], 1)
    x = x / max(1e-9, np.abs(x).max())
    # start on the sound itself, not on the file's leading silence
    first = np.argmax(np.abs(x).max(1) > 0.04)
    return x[max(0, first - 240):]


names = dict(swoosh=1492, swipe=1490, pop=3005, sparkle=2350, click=2568, bubble=2357, confirm=2867, chime=951, impact=2900)
fx = {k: load(KIT / f"{v}.wav") for k, v in names.items()}


def add(at, name, gain, length=None, fade=0.25):
    x = fx[name] if isinstance(name, str) else name
    if length:
        x = x[:int(length * SR)].copy()
        n = min(len(x), int(fade * SR))
        x[-n:] *= np.linspace(1, 0, n)[:, None]
    i = int(at * SR)
    n = min(len(x), len(mix) - i)
    if n > 0:
        mix[i:i + n] += x[:n] * gain



def load_takbeer():
    x = read_audio(ROOT.parent / "Resources/adhan/v2-open.m4a")
    x = x / np.abs(x).max()
    return x[max(0, np.argmax(np.abs(x).max(1) > 0.04) - 240):]


# Voice: where each sentence is cut out of the recording (quiet points found around the aligned boundaries).
CUTS = [0.10, 4.69, 7.35, 12.36, 14.96, 17.60, 20.33, 23.51, 26.46, 29.78, 32.14, 36.80]

# Per scene: length, when its sentence starts, and (new time → time inside the drawn animation) keys,
# so every movement lands on its word without stretching or rushing.
SCENES = [
    (7.4, 2.40, [(0, 0), (0.3, 1.1), (1.2, 2.6), (2.4, 4.4), (4.8, 8.7), (5.3, 9.7), (7.4, 11.0)]),   # hook
    (3.2, 0.20, [(0, 0), (1.4, 1.7), (2.1, 2.9), (3.2, 3.6)]),                                                                 # logo
    (5.9, 0.30, [(0, 0.2), (0.5, 1.0), (0.94, 2.0), (1.5, 3.1), (1.94, 3.6), (2.6, 5.05), (3.74, 6.5), (4.42, 7.95), (5.9, 9.6)]),
    (4.3, 0.35, [(0, 0), (1.17, 1.2), (2.21, 2.8), (2.5, 3.3), (3.5, 4.9), (4.3, 6.1)]),              # prayer screen
    (3.3, 0.25, [(0, 0), (3.3, 3.99)]),                                                                # drops
    (4.2, 0.25, [(0, 0), (1.27, 1.9), (1.7, 2.4), (2.3, 3.5), (2.9, 4.6), (4.2, 6.3)]),               # family
    (4.8, 0.25, [(0, 0.2), (0.4, 1.25), (0.8, 1.9), (1.35, 2.9), (2.61, 4.8), (3.5, 6.4), (3.9, 7.0), (4.8, 8.3)]),  # journal
    (3.9, 0.25, [(0, 0), (0.5, 1.0), (0.9, 1.9), (1.25, 3.2), (2.9, 4.6), (3.9, 5.5)]),               # quran
    (4.1, 0.25, [(0, 0), (0.4, 0.9), (2.15, 3.4), (2.8, 4.1), (4.1, 5.9)]),                            # umrah
    (2.9, 0.20, [(0, 0), (2.9, 2.9)]),                                                                 # verses
    (6.4, 0.30, [(0, 0), (6.4, 6.4)]),                                                                 # outro
]
AD = "--ad" in sys.argv          # paid-ad cut: sentence 3 without the Palestine phrase
SUFFIX = "-ad" if AD else ""
SKIP = (9.78, 10.92)             # that phrase inside the recording
if AD:
    SCENES[2] = (4.8, 0.30, [(0, 0.2), (0.5, 1.0), (0.94, 2.0), (1.5, 3.1), (1.94, 3.6), (2.6, 5.05), (3.28, 6.5), (4.8, 9.0)])
S = [0.0]
for d, _, _ in SCENES:
    S.append(round(S[-1] + d, 3))
(ROOT / "v1.6" / f"timeline{SUFFIX}.json").write_text(json.dumps({"s": S, "keys": [[list(k) for k in keys] for _, _, keys in SCENES]}))

mix = np.zeros((int(SR * S[-1]), 2))     # effects
speech = np.zeros_like(mix)              # voice + takbeer


def at(i, old):
    """Real time of a moment given in scene i's animation time."""
    keys = SCENES[i][2]
    return S[i] + float(np.interp(old, [k[1] for k in keys], [k[0] for k in keys]))


def add(t, name, gain, length=None, fade=0.25, to=None):
    to = mix if to is None else to
    x = fx[name] if isinstance(name, str) else name
    if length:
        x = x[:int(length * SR)].copy()
        n = min(len(x), int(fade * SR))
        x[-n:] *= np.linspace(1, 0, n)[:, None]
    i = int(t * SR)
    n = min(len(x), len(to) - i)
    if n > 0:
        to[i:i + n] += x[:n] * gain


def read_audio(path):
    with tempfile.TemporaryDirectory() as d:
        out = Path(d) / "a.wav"
        subprocess.run(["afconvert", "-f", "WAVE", "-d", "LEI16@48000", "-c", "2", str(path), str(out)], check=True)
        raw = out.read_bytes()
    pos = 12
    while pos + 8 <= len(raw):
        tag, size = raw[pos:pos + 4], int.from_bytes(raw[pos + 4:pos + 8], "little")
        if tag == b"data":
            return np.frombuffer(raw[pos + 8:pos + 8 + size // 4 * 4], "<i2").reshape(-1, 2) / 32768
        pos += 8 + size + (size & 1)


# takbeer before the voice
add(0.15, load_takbeer(), 0.55, length=2.25, fade=0.5, to=speech)

voice = read_audio(ROOT / "v1.6" / "voice" / "full.mp3")
voice = voice / np.abs(voice).max()
for i in range(11):
    part = voice[int(CUTS[i] * SR):int(CUTS[i + 1] * SR)].copy()
    if AD and i == 2:
        def quiet(t):          # the quietest instant near t, so the splice is inaudible
            lo = int((t - 0.15) * SR)
            k = min(range(lo, lo + int(0.3 * SR), 240), key=lambda j: np.abs(voice[j:j + 480]).mean())
            return k + 240
        part = np.concatenate([voice[int(CUTS[2] * SR):quiet(SKIP[0])], voice[quiet(SKIP[1]):int(CUTS[3] * SR)]])
    ramp = int(0.012 * SR)
    part[:ramp] *= np.linspace(0, 1, ramp)[:, None]
    part[-ramp:] *= np.linspace(1, 0, ramp)[:, None]
    loud = np.nonzero(np.abs(part).max(1) > 0.03)[0]
    part = part[max(0, loud[0] - ramp):]
    assert SCENES[i][1] + len(part) / SR <= SCENES[i][0] + 0.25, f"sentence {i + 1} is longer than its scene"
    add(S[i] + SCENES[i][1], part, 0.88, to=speech)

# effects, given in each scene's animation time
def e(i, old, name, gain, **kw):
    add(at(i, old), name, gain, **kw)

e(0, 0.0, "swipe", 0.3)
e(0, 2.6, "pop", 0.45)
for t in np.arange(4.5, 8.5, 0.55):
    e(0, t, "click", 0.12)
for t in (4.9, 6.3, 7.5):
    e(0, t, "bubble", 0.22)
for t in (4.7, 6.1, 7.3, 8.4):
    e(0, t, "pop", 0.28)
e(0, 8.7, "swoosh", 0.35)
e(0, 9.7, "impact", 0.45, length=1.4, fade=1.0)
e(1, 0.0, "swipe", 0.25)
e(1, 1.05, "impact", 0.4, length=2.0, fade=1.2)
e(2, 0.35, "swoosh", 0.4)
for j in range(5):
    e(2, 1.35 + j * 0.12, "click", 0.18)
for j in range(3 if AD else 4):
    e(2, 2.2 + j * 0.18, "pop", 0.2)
    e(2, 3.6 + j * 1.45, "bubble", 0.25)
e(3, 0.0, "swoosh", 0.45)
e(3, 1.2, "sparkle", 0.2, length=1.8, fade=1.0)
e(3, 3.3, "click", 0.4)
e(3, 4.9, "chime", 0.35)
for k in range(2):
    e(4, 0.15 + k * 2.0, "bubble", 0.3)
e(5, 0.0, "swipe", 0.35)
for t in (2.4, 3.5, 4.6):
    e(5, t, "click", 0.35)
    e(5, t + 0.4, "confirm", 0.18)
e(6, 0.2, "swipe", 0.35)
for t in (0.4, 2.2, 4.2):
    e(6, t, "pop", 0.25)
for t in (1.25, 1.53, 1.81):
    e(6, t, "click", 0.35)
e(6, 7.0, "chime", 0.3)
e(7, 0.0, "swipe", 0.35)
for t in (1.9, 3.2):
    e(7, t, "click", 0.4)
    e(7, t + 0.1, "pop", 0.25)
e(7, 4.4, "confirm", 0.25)
e(8, 0.0, "swipe", 0.35)
for t in (0.9, 1.45, 2.0, 2.55, 3.1):
    e(8, t + 0.55, "bubble", 0.3)
e(8, 4.05, "sparkle", 0.3, length=1.5, fade=0.9)
e(8, 4.1, "swoosh", 0.3)
e(9, 0.0, "swipe", 0.3)
for k in range(3):
    e(9, 0.15 + k * 0.3, "pop", 0.3)
e(10, 0.0, "swoosh", 0.35)
e(10, 0.1, "impact", 0.35, length=4.0, fade=2.5)

# duck the effects under speech
level = np.abs(speech).max(1)
win = int(0.12 * SR)
env = np.convolve((level > 0.05).astype(float), np.ones(win) / win, mode="same")
total = speech + mix * (1 - 0.55 * np.clip(env * 1.6, 0, 1))[:, None]
total *= min(1.0, 0.93 / np.abs(total).max())
total[-int(0.8 * SR):] *= np.linspace(1, 0, int(0.8 * SR))[:, None]
with wave.open(str(ROOT / "v1.6" / f"mix{SUFFIX}.wav"), "wb") as w:
    w.setnchannels(2)
    w.setsampwidth(2)
    w.setframerate(SR)
    w.writeframes((total * 32767).astype("<i2").tobytes())
print("mix.wav", round(len(total) / SR, 2), "s, peak", round(float(np.abs(total).max()), 2), "scenes", S)
