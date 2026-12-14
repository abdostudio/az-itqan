#!/usr/bin/env python3
"""Original sound effects for the 1.6 promo (synthesised, no third-party audio). Writes v1.6/sfx.wav.
Times follow PromoV2's timeline; if the scenes are retimed, retime here too."""
import wave
from pathlib import Path
import numpy as np

SR = 48000
LENGTH = 62.0
rng = np.random.default_rng(7)
mix = np.zeros((int(SR * LENGTH), 2))


def t_(d):
    return np.arange(int(SR * d)) / SR


def lowpass(x, cutoff):
    """One-pole low-pass with a (possibly moving) cutoff."""
    c = np.broadcast_to(cutoff, x.shape)
    a = 1 - np.exp(-2 * np.pi * c / SR)
    y = np.empty_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc)
        y[i] = acc
    return y


def add(at, sound, gain=1.0, pan=(0.0, 0.0)):
    """Place a mono sound, moving from pan[0] to pan[1] (-1 left … 1 right)."""
    i = int(at * SR)
    n = min(len(sound), len(mix) - i)
    if n <= 0:
        return
    p = (np.linspace(pan[0], pan[1], n) + 1) * np.pi / 4
    mix[i:i + n, 0] += sound[:n] * np.cos(p) * gain
    mix[i:i + n, 1] += sound[:n] * np.sin(p) * gain


def reverb(sound, tail=1.2, wet=0.35):
    ir = rng.standard_normal(int(SR * tail)) * np.exp(-t_(tail) * 5.5)
    ir = lowpass(ir, 5200)
    n = len(sound) + len(ir)
    wetsig = np.fft.irfft(np.fft.rfft(sound, n) * np.fft.rfft(ir, n), n)
    wetsig /= max(1e-9, np.abs(wetsig).max())
    out = np.zeros(n)
    out[:len(sound)] = sound
    return out + wetsig * np.abs(sound).max() * wet


def norm(x):
    return x / max(1e-9, np.abs(x).max())


def whoosh(d=0.55, lo=300, hi=5000):
    t = t_(d)
    shape = np.sin(np.pi * np.clip(t / d, 0, 1)) ** 2.2
    noise = rng.standard_normal(len(t))
    cut = lo + (hi - lo) * np.sin(np.pi * t / d) ** 1.5
    x = lowpass(noise, cut)
    x -= lowpass(x, 180)
    return reverb(norm(x * shape), 0.5, 0.2)


def pop(f=620, d=0.14):
    t = t_(d)
    sweep = f * (1 + 0.9 * np.exp(-t * 60))
    x = np.sin(2 * np.pi * np.cumsum(sweep) / SR) * np.exp(-t * 38)
    return reverb(norm(x), 0.45, 0.18)


def tick():
    t = t_(0.045)
    x = (np.sin(2 * np.pi * 2300 * t) + 0.4 * rng.standard_normal(len(t))) * np.exp(-t * 190)
    return norm(x)


def bell(freqs, d=1.4, step=0.11):
    """Soft glassy notes, one after another."""
    total = d + step * len(freqs)
    out = np.zeros(int(SR * total))
    for k, f in enumerate(freqs):
        t = t_(d)
        x = sum(a * np.sin(2 * np.pi * f * m * t) * np.exp(-t * dec)
                for m, a, dec in ((1, 1.0, 3.6), (2.76, 0.28, 7.5), (5.4, 0.1, 13)))
        x *= np.clip(t / 0.006, 0, 1)
        i = int(SR * step * k)
        out[i:i + len(x)] += x
    return reverb(norm(out), 1.4, 0.4)


def impact(d=1.8):
    t = t_(d)
    f = 38 + 70 * np.exp(-t * 14)
    boom = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 2.6)
    hit = lowpass(rng.standard_normal(len(t)), 900) * np.exp(-t * 22)
    return reverb(norm(boom + 0.7 * norm(hit)), 1.6, 0.3)


def riser(d=1.4):
    t = t_(d)
    x = t / d
    air = lowpass(rng.standard_normal(len(t)), 200 + 7000 * x ** 2.5)
    tone = np.sin(2 * np.pi * np.cumsum(180 + 700 * x ** 2) / SR)
    y = (norm(air) + 0.25 * tone) * x ** 2.4 * np.clip((d - t) / 0.04, 0, 1)
    return norm(y)


def drop_sound():
    t = t_(0.35)
    f = 300 + 700 * (t / 0.35) ** 0.5
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 11) * np.clip(t / 0.01, 0, 1)
    return reverb(norm(x), 0.9, 0.35)


# ---- hook (0–11): the takbeer is already in the video from 1.1 s
add(0.0, whoosh(0.7), 0.25, (-0.6, 0.2))
for at in (0.6, 2.5, 4.4):          # the work filling up
    add(at, pop(430), 0.16)
add(2.6, pop(760), 0.22)            # "I'll get up in a bit"
at, gap = 4.5, 0.26                 # the clock racing
while at < 8.6:
    add(at, tick(), 0.16, (0.15 * np.sin(at * 9),) * 2)
    at += gap
    gap = max(0.07, gap * 0.9)
for k, at in enumerate((4.9, 6.3, 7.5)):      # the next adhans
    add(at, bell((880 - 90 * k, 1174 - 120 * k), 0.8), 0.2)
    add(at + 0.45, pop(700 - 60 * k), 0.2)
for at in (4.7, 6.1, 7.3, 8.4):               # prayers struck out
    add(at, pop(190, 0.2), 0.3)
add(8.7, whoosh(0.8, 200, 2200), 0.35)
add(9.7, impact(), 0.7)

# ---- logo
add(10.2, riser(1.65), 0.3)
add(12.05, impact(1.5), 0.5)
add(12.05, bell((659, 988, 1319), 1.6, 0.07), 0.25)

# ---- island: open, tour, pages
ISLAND = 14.5
add(ISLAND, whoosh(0.8), 0.3)
add(ISLAND + 0.6, whoosh(0.55, 500, 6500), 0.35)
for k in range(7):
    add(ISLAND + 0.8 + k * 0.08, tick(), 0.1)
for k, at in enumerate((1.9, 3.2, 4.5, 5.8, 7.1, 8.4, 9.7)):
    add(ISLAND + at, pop(560 + 55 * k), 0.28, (0.35 * (-1) ** k,) * 2)
for k, at in enumerate((11.0, 13.2, 15.4)):
    side = 0.7 * (-1) ** k
    add(ISLAND + at - 0.05, whoosh(0.5, 500, 5500), 0.35, (-side, side))

# ---- prayer screen
add(32.1, whoosh(1.1, 150, 3000), 0.45)
add(32.9, impact(1.6), 0.4)
add(32.9, bell((440, 659), 2.0, 0.14), 0.22)
add(36.0, bell((784, 988, 1175), 1.2, 0.1), 0.25)      # "I prayed"

# ---- adhkar drops
for k in range(3):
    add(37.55 + k * 4.0 / 3, drop_sound(), 0.35)

# ---- family ties, himma
add(41.4, whoosh(0.6), 0.3, (-0.5, 0.5))
add(44.1, pop(880), 0.3)
add(44.15, bell((1047, 1568), 0.9, 0.08), 0.22)
add(46.45, whoosh(0.5, 500, 5500), 0.35, (0.6, -0.6))
add(48.9, pop(940), 0.3)
add(48.95, bell((1175, 1760), 0.9, 0.08), 0.22)

# ---- verses: cards sliding in, quietly
for k, side in enumerate((0.0, -0.6, 0.6)):
    add(51.6 + k * 0.3, whoosh(0.5, 300, 3200), 0.22, (side, side))

# ---- outro
add(55.8, riser(0.85), 0.22)
add(56.65, impact(1.5), 0.35)
add(56.65, bell((523, 659, 784, 1047), 2.4, 0.12), 0.3)

peak = np.abs(mix).max()
mix *= min(1.0, 0.7 / peak)          # leave headroom for the voiceover
out = Path(__file__).parent / "v1.6" / "sfx.wav"
with wave.open(str(out), "wb") as w:
    w.setnchannels(2)
    w.setsampwidth(2)
    w.setframerate(SR)
    w.writeframes((mix * 32767).astype("<i2").tobytes())
print(out, f"peak {np.abs(mix).max():.2f}")
