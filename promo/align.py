#!/usr/bin/env python3
"""Finds where each script sentence sits in the recorded voiceover: DTW against the Mac's Arabic voice."""
import subprocess, tempfile, json
from pathlib import Path
import numpy as np
SR, HOP, WIN = 16000, 320, 640
# each sentence as the phrases whose start times the video needs
P = [["هقوم كمان شوية،", "لَمّا أسلّم.", "واليوم خلص،", "وما صلّيتش."], ["عشان كده عملنا", "إيه زِد إتقان."],
     ["فوق شاشتك:", "مواعيد صلاتك،", "ورمضان،", "وفلسطين في الدعا،", "ووِرْدَك،", "وأذكارك."], ["ووقت الأدان", "الشاشة بتقفل،", "قوم صلّي."],
     ["وبعد الصلاة،", "أذكارك بتنزلك واحد واحد."], ["وكمان صِلة الرحم،", "بتفكرك تسأل على أهلك."], ["اكتب قريت بإيه،", "والآية اللي لمستك،", "ودعوتك."],
     ["قول عايز تختم إمتى،", "وهي تحسب لك وردك كل يوم."], ["وحوّش للعمرة شهر بشهر،", "لحد ما المبلغ يتجمع."], ["وآيات من كتاب الله،", "شاركها ستوري."],
     ["متوفرة ببلاش", "للماك والويندوز.", "خلي شغلك متقن،", "وصلاتك أتقن."]]
L = [x for line in P for x in line]

def read(p):
    with tempfile.TemporaryDirectory() as d:
        o = Path(d) / "a.wav"
        subprocess.run(["afconvert", "-f", "WAVE", "-d", f"LEI16@{SR}", "-c", "1", str(p), str(o)], check=True)
        raw = o.read_bytes()
    pos = 12
    while pos + 8 <= len(raw):
        tag, n = raw[pos:pos+4], int.from_bytes(raw[pos+4:pos+8], "little")
        if tag == b"data": return np.frombuffer(raw[pos+8:pos+8+n//2*2], "<i2") / 32768
        pos += 8 + n + (n & 1)

def feats(x):
    f = np.stack([x[i:i+WIN] * np.hanning(WIN) for i in range(0, len(x)-WIN, HOP)])
    P = np.abs(np.fft.rfft(f, 1024)) ** 2
    mel = lambda hz: 2595*np.log10(1+hz/700); inv = lambda m: 700*(10**(m/2595)-1)
    pts = inv(np.linspace(mel(80), mel(7600), 28)); bins = (pts/SR*1024).astype(int)
    B = np.zeros((26, 513))
    for k in range(26):
        a, b, c = bins[k], bins[k+1], bins[k+2]
        B[k, a:b+1] = np.linspace(0, 1, b-a+1); B[k, b:c+1] = np.linspace(1, 0, c-b+1)
    E = np.log(P @ B.T + 1e-8)
    D = np.cos(np.pi/26 * (np.arange(26)+.5)[None, :] * np.arange(1, 13)[:, None])
    C = E @ D.T
    energy = np.sqrt((f**2).mean(1))
    keep = energy > max(0.008, np.percentile(energy, 95)*0.07)
    C = C[keep]; C = (C - C.mean(0)) / (C.std(0)+1e-6)
    return C, np.nonzero(keep)[0]

with tempfile.TemporaryDirectory() as d:
    synth, bounds, n = [], [], 0
    for i, line in enumerate(L):
        p = Path(d) / f"{i}.aiff"
        subprocess.run(["say", "-v", "Majed", "-o", str(p), line], check=True)
        C, _ = feats(read(p)); synth.append(C); n += len(C); bounds.append(n)
S = np.concatenate(synth)
R, idx = feats(read("promo/v1.6/voice/full.mp3"))
n, m = len(S), len(R)
cost = 1 - (S / np.linalg.norm(S, axis=1, keepdims=True)) @ (R / np.linalg.norm(R, axis=1, keepdims=True)).T
acc = np.full((n+1, m+1), np.inf); acc[0, 0] = 0
for i in range(1, n+1):
    row, prev, c = acc[i], acc[i-1], cost[i-1]
    for j in range(1, m+1):
        row[j] = c[j-1] + min(prev[j-1], prev[j] + 0.08, row[j-1] + 0.08)
i, j, path = n, m, []
while i > 0 and j > 0:
    path.append((i-1, j-1))
    k = np.argmin([acc[i-1, j-1], acc[i-1, j], acc[i, j-1]])
    i, j = (i-1, j-1) if k == 0 else (i-1, j) if k == 1 else (i, j-1)
path.reverse()
t = lambda frame: round(idx[frame]*HOP/SR, 2)
start, spans = 0, []
for b in bounds:
    js = [q for p, q in path if start <= p < b]
    spans.append((t(min(js)), round(t(max(js))+WIN/SR, 2))); start = b
out, k = [], 0
for i, line in enumerate(P):
    ph = spans[k:k + len(line)]; k += len(line)
    out.append({"start": float(ph[0][0]), "end": float(ph[-1][1]), "phrases": [float(a) for a, _ in ph]})
    print(i + 1, round(out[-1]["start"], 2), round(out[-1]["end"], 2), [round(x - out[-1]["start"], 2) for x in out[-1]["phrases"]])
Path("promo/v1.6/voice/spans.json").write_text(json.dumps(out))
