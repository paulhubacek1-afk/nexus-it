"""Composes the original NEXUS IT soundtrack from code (numpy only) and writes OGG files.

Usage: python3 Tools/audio/compose.py <out_dir>
All music is generated here: no samples, no third-party recordings. Each track loops seamlessly
(the reverb tail is folded back onto the start).
"""
import os, sys, subprocess, wave
import numpy as np

SR = 44100
rng = np.random.default_rng(1234)

def mtof(m): return 440.0 * 2 ** ((m - 69) / 12)

# ------------------------------------------------------------------ helpers
def fft_filter(x, lo=None, hi=None, order=1):
    n = len(x)
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(n, 1 / SR)
    g = np.ones_like(f)
    if hi: g /= (1 + (f / hi) ** (2 * order)) ** 0.5
    if lo: g *= 1 - 1 / (1 + (f / lo) ** (2 * order)) ** 0.5
    return np.fft.irfft(X * g, n)

def env_adsr(n, a, d, s, r, sustain_len):
    t = np.arange(n) / SR
    e = np.where(t < a, t / max(a, 1e-4), s + (1 - s) * np.exp(-(t - a) / max(d, 1e-4)))
    rel = t > sustain_len
    e[rel] *= np.exp(-(t[rel] - sustain_len) / max(r, 1e-4))
    return e

_cache = {}
def note(inst, midi, dur, vel):
    key = (inst.__name__, midi, round(dur, 3), round(vel, 2))
    if key not in _cache: _cache[key] = inst(mtof(midi), dur) * vel
    return _cache[key]

def additive(f, t, harmonics, cutoff, detune=0.0, odd=False, phase=0.0):
    out = np.zeros_like(t)
    fd = f * (1 + detune)
    for k in range(1, harmonics + 1):
        if odd and k % 2 == 0: continue
        fk = fd * k
        if fk > 16000: break
        a = (1 / k) / np.sqrt(1 + (fk / cutoff) ** 4)
        out += a * np.sin(2 * np.pi * fk * t + phase * k)
    return out

# ------------------------------------------------------------------ instruments (mono, return array)
def pad(f, dur):
    n = int((dur + 1.2) * SR); t = np.arange(n) / SR
    x = sum(additive(f, t, 24, 1800 + f * 2, d, phase=p) for d, p in ((0, 0), (0.004, 1.3), (-0.005, 2.1)))
    return x * env_adsr(n, 0.35, 0.8, 0.8, 0.7, dur) * 0.18

def pluck(f, dur):
    n = int((dur + 0.5) * SR); t = np.arange(n) / SR
    x = np.zeros(n)
    for k in range(1, 18):
        fk = f * k
        if fk > 14000: break
        x += (1 / k) * np.exp(-t * (5 + k * 2.2)) * np.sin(2 * np.pi * fk * t)
    return x * env_adsr(n, 0.003, 0.3, 0.0, 0.1, dur) * 0.5

def lead(f, dur):
    n = int((dur + 0.3) * SR); t = np.arange(n) / SR
    vib = 1 + 0.004 * np.sin(2 * np.pi * 5.5 * t) * np.clip((t - 0.25) * 3, 0, 1)
    ph = 2 * np.pi * np.cumsum(f * vib) / SR
    x = np.zeros(n)
    for k in (1, 2, 3, 4, 5, 7):
        if f * k > 12000: break
        x += (1 / k) / np.sqrt(1 + (f * k / 3200) ** 4) * np.sin(ph * k)
    return x * env_adsr(n, 0.02, 0.4, 0.75, 0.18, dur) * 0.32

def bass(f, dur):
    n = int((dur + 0.15) * SR); t = np.arange(n) / SR
    x = additive(f, t, 10, 600) + 0.6 * np.sin(2 * np.pi * f * t)
    return x * env_adsr(n, 0.004, 0.18, 0.6, 0.06, dur) * 0.42

def subbass(f, dur):
    n = int((dur + 0.4) * SR); t = np.arange(n) / SR
    x = np.sin(2 * np.pi * f * t) + 0.15 * np.sin(4 * np.pi * f * t)
    return x * env_adsr(n, 0.05, 1.0, 0.85, 0.3, dur) * 0.5

def rhodes(f, dur):
    n = int((dur + 1.0) * SR); t = np.arange(n) / SR
    idx = 1.6 * np.exp(-t * 3.5)
    x = np.sin(2 * np.pi * f * t + idx * np.sin(2 * np.pi * f * t))
    x += 0.12 * np.exp(-t * 14) * np.sin(2 * np.pi * f * 14 * t) if f * 14 < 16000 else 0
    trem = 1 + 0.06 * np.sin(2 * np.pi * 4.2 * t)
    return x * trem * env_adsr(n, 0.004, 1.6, 0.25, 0.35, dur) * 0.28

def bell(f, dur):
    n = int((dur + 1.5) * SR); t = np.arange(n) / SR
    x = np.sin(2 * np.pi * f * t + 0.8 * np.exp(-t * 4) * np.sin(2 * np.pi * f * 3.5 * t))
    x += 0.25 * np.sin(2 * np.pi * f * 2 * t) * np.exp(-t * 3)
    return x * env_adsr(n, 0.002, 0.9, 0.0, 0.4, dur) * 0.3

# ------------------------------------------------------------------ drums
def kick(soft=False):
    n = int(0.45 * SR); t = np.arange(n) / SR
    f = 42 + (110 if not soft else 80) * np.exp(-t * 32)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * (7 if not soft else 9))
    x[: int(0.003 * SR)] += rng.uniform(-0.4, 0.4, int(0.003 * SR))
    return x * (0.9 if not soft else 0.75)

def snare(soft=False):
    n = int(0.35 * SR); t = np.arange(n) / SR
    noise = fft_filter(rng.uniform(-1, 1, n), lo=1200, hi=7000 if not soft else 4000)
    x = noise * np.exp(-t * (16 if not soft else 22)) * 0.9 + np.sin(2 * np.pi * 190 * t) * np.exp(-t * 28) * 0.5
    return x * (0.55 if not soft else 0.38)

def hat(open_=False, soft=False):
    n = int((0.35 if open_ else 0.08) * SR); t = np.arange(n) / SR
    x = fft_filter(rng.uniform(-1, 1, n), lo=7000, hi=14000 if not soft else 9000, order=2)
    return x * np.exp(-t * (11 if open_ else 55)) * (0.22 if not soft else 0.16)

# ------------------------------------------------------------------ mixing
class Song:
    def __init__(self, bpm, bars, tail=5.0):
        self.bpm = bpm; self.spb = 60 / bpm
        self.length = int(bars * 4 * self.spb * SR)
        self.n = self.length + int(tail * SR)
        self.buses = {}
        self.kicks = []

    def bus(self, name):
        if name not in self.buses: self.buses[name] = np.zeros((2, self.n))
        return self.buses[name]

    def place(self, busname, x, beat, pan=0.0, jitter=0.0):
        start = int((beat * self.spb + jitter) * SR)
        if start < 0 or start >= self.n: return
        end = min(self.n, start + len(x))
        b = self.bus(busname)
        l, r = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
        b[0, start:end] += x[: end - start] * l * 1.414
        b[1, start:end] += x[: end - start] * r * 1.414

    def play(self, busname, inst, midi, beat, dur_beats, vel=1.0, pan=0.0, jitter=0.0):
        self.place(busname, note(inst, midi, dur_beats * self.spb, vel), beat, pan, jitter)

    def sidechain(self, depth=0.5, release=0.16):
        e = np.ones(self.n)
        for b in self.kicks:
            s = int(b * self.spb * SR)
            m = min(self.n - s, int(release * 5 * SR))
            if m <= 0: continue
            t = np.arange(m) / SR
            e[s:s + m] = np.minimum(e[s:s + m], 1 - depth * np.exp(-t / release))
        return e

def reverb(x, seconds=2.2, damp=4000, seed=5):
    r = np.random.default_rng(seed)
    n = int(seconds * 1.5 * SR); t = np.arange(n) / SR
    out = np.zeros_like(x)
    nfft = 1 << int(np.ceil(np.log2(x.shape[1] + n)))
    for ch in range(2):
        w = r.uniform(-1, 1, n)
        low = fft_filter(w, hi=damp)
        ir = low * np.exp(-t * 6.9 / seconds) + (w - low) * np.exp(-t * 6.9 / (seconds * 0.4))
        ir[: int(0.022 * SR)] = 0
        ir /= np.sqrt(np.sum(ir ** 2))
        y = np.fft.irfft(np.fft.rfft(x[ch], nfft) * np.fft.rfft(ir, nfft), nfft)[: x.shape[1]]
        out[ch] = y
    return out

def master(song, sends, gains, sc=None, lowpass=None, crackle=0.0):
    mix = np.zeros((2, song.n)); send = np.zeros((2, song.n))
    for name, b in song.buses.items():
        g = gains.get(name, 1.0)
        if sc is not None and name in sc[0]: b = b * sc[1]
        mix += b * g
        send += b * g * sends.get(name, 0.0)
    mix += reverb(send) * 1.6
    if lowpass:
        for ch in range(2): mix[ch] = fft_filter(mix[ch], hi=lowpass)
    if crackle:
        c = np.zeros(song.n); idx = rng.integers(0, song.n, int(song.n / SR * 9))
        c[idx] = rng.uniform(-1, 1, len(idx)) * crackle
        c = fft_filter(c, lo=900, hi=6000) + fft_filter(rng.uniform(-1, 1, song.n), hi=500) * crackle * 0.05
        mix += c
    L = song.length
    mix[:, : song.n - L] += mix[:, L:]          # fold tail onto the start: seamless loop
    mix = mix[:, :L]
    for ch in range(2): mix[ch] = fft_filter(mix[ch], lo=28)   # remove rumble / DC
    rms = np.sqrt(np.mean(mix ** 2))
    mix *= 10 ** (-17 / 20) / max(rms, 1e-9)      # about -17 dBFS RMS
    return np.tanh(mix * 1.1) / np.tanh(1.1)       # soft limiter

def write(path, mix, quality=5):
    pcm = (np.clip(mix.T, -1, 1) * 32767).astype("<i2")
    wav = path.replace(".ogg", ".wav")
    with wave.open(wav, "wb") as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", wav, "-c:a", "libvorbis", "-q:a", str(quality), path], check=True)
    os.remove(wav)
    peak = np.max(np.abs(mix)); rms = np.sqrt(np.mean(mix ** 2))
    print(f"{os.path.basename(path)}: {mix.shape[1]/SR:.1f}s peak {20*np.log10(peak):.1f} dBFS rms {20*np.log10(rms):.1f} dBFS")

# ------------------------------------------------------------------ track 1: title ("Nexus Rising")
def title_track():
    s = Song(104, 48)
    chords = [(45, [57, 60, 64]), (41, [53, 57, 60]), (48, [55, 60, 64]), (43, [55, 59, 62])]  # Am F C G
    arp = [0, 1, 2, 3, 2, 1, 2, 3]
    p1 = [(0,1.5,76),(1.5,.5,74),(2,1,72),(3,1,74),(4,1.5,72),(5.5,.5,69),(6,2,72),
          (8,1.5,76),(9.5,.5,79),(10,1,76),(11,1,74),(12,3,74),(15,1,71)]
    p2 = [(0,1.5,76),(1.5,.5,74),(2,1,72),(3,1,76),(4,1.5,77),(5.5,.5,76),(6,2,72),
          (8,1,79),(9,1,81),(10,1,79),(11,1,76),(12,2,74),(14,2,71)]
    for bar in range(48):
        root, tones = chords[bar % 4]; b0 = bar * 4
        s.play("pad", pad, root + 12, b0, 4, 0.9, pan=0)
        for m in tones: s.play("pad", pad, m, b0, 4, 0.55, pan=(m % 3 - 1) * 0.5)
        if bar >= 2:
            notes = tones + [tones[0] + 12]
            for i in range(16):
                s.play("arp", pluck, notes[arp[i % 8]] + 12, b0 + i * 0.25, 0.25, 0.5 + 0.2 * (i % 4 == 0), pan=0.35 * np.sin(i))
        if 8 <= bar < 48:
            for i in range(8):
                s.play("bass", bass, root - 12 + (12 if i % 2 else 0), b0 + i * 0.5, 0.45, 0.9)
        if 8 <= bar < 40:
            for b in (0, 2): s.place("drums", kick(), b0 + b); s.kicks.append(b0 + b)
            if bar % 4 == 3: s.place("drums", kick(), b0 + 3.5); s.kicks.append(b0 + 3.5)
            for b in (1, 3): s.place("snare", snare(), b0 + b)
            for i in range(8): s.place("drums", hat(open_=(i == 7 and bar % 2 == 1)), b0 + i * 0.5, pan=0.25)
        if 24 <= bar < 40 and bar % 4 == 0:
            phrase = p1 if (bar // 4) % 2 == 0 else p2
            for (b, d, m) in phrase: s.play("lead", lead, m, b0 + b, d, 0.8, pan=-0.1)
    sc = s.sidechain(0.55)
    return master(s, {"pad": 0.35, "arp": 0.45, "lead": 0.4, "snare": 0.5, "drums": 0.08},
                  {"pad": 0.55, "arp": 0.5, "bass": 0.85, "drums": 0.9, "snare": 0.8, "lead": 0.6},
                  sc=({"pad", "bass", "arp"}, sc))

# ------------------------------------------------------------------ track 2: day ("Garage Hours")
def day_track():
    s = Song(84, 48)
    prog = [(41, [57, 60, 64, 67]), (40, [55, 59, 62, 64]), (38, [53, 57, 60, 64]), (36, [52, 55, 59, 62]),
            (41, [57, 60, 64, 67]), (40, [55, 59, 62, 64]), (38, [53, 57, 60, 64]), (43, [53, 57, 59, 64])]
    mel = [(0,1,76),(1,.5,79),(1.5,1.5,76),(3,1,74),(4,1.5,74),(5.5,.5,72),(6,2,67),
           (8,1,69),(9,.5,72),(9.5,1.5,74),(11,1,76),(12,3,72),
           (16,1,76),(17,.5,79),(17.5,1.5,81),(19,1,79),(20,1.5,76),(21.5,.5,74),(22,2,71),
           (24,1,74),(25,1,72),(26,1,69),(27,1,72),(28,4,74)]
    swing = 0.17
    for bar in range(48):
        root, tones = prog[bar % 8]; b0 = bar * 4
        for hit, dur in ((0, 1.6), (1.5 + swing, 1.2), (3 + swing * 0.5, 0.9)):
            if hit == 3 + swing * 0.5 and bar % 2 == 0: continue
            for j, m in enumerate(tones):
                s.play("keys", rhodes, m, b0 + hit, dur, 0.6 + 0.15 * rng.random(), pan=(j - 1.5) * 0.25, jitter=j * 0.012)
        if 4 <= bar < 44:
            s.play("bass", subbass, root, b0, 1.4, 0.9)
            s.play("bass", subbass, root + (7 if bar % 2 else 12), b0 + 2.5, 1.0, 0.7)
            s.play("bass", subbass, root + (5 if bar % 4 == 3 else 0), b0 + 3.5 + swing * 0.5, 0.45, 0.55)
            for i in range(8):
                beat = b0 + i * 0.5 + (swing * 0.5 if i % 2 else 0)
                s.place("drums", hat(soft=True) * (0.6 + 0.4 * (i % 2 == 0)) * (0.8 + 0.2 * rng.random()), beat, pan=0.3)
            if not (36 <= bar < 40):
                s.place("drums", kick(soft=True), b0)
                s.place("drums", kick(soft=True) * 0.7, b0 + 2.5 + swing * 0.5)
                if bar % 2: s.place("drums", kick(soft=True) * 0.5, b0 + 1.75)
                for b in (1, 3): s.place("drums", snare(soft=True), b0 + b, pan=-0.05, jitter=0.012)
        if 20 <= bar < 36 and bar % 8 == 4:
            for (b, d, m) in mel: s.play("lead", bell, m, b0 + b, d, 0.75, pan=0.15)
    return master(s, {"keys": 0.3, "lead": 0.4, "drums": 0.12},
                  {"keys": 0.8, "bass": 0.9, "drums": 0.85, "lead": 0.55},
                  lowpass=7500, crackle=0.06)

# ------------------------------------------------------------------ track 3: night ("Server Glow")
def night_track():
    s = Song(70, 32)
    prog = [(45, [57, 60, 64, 71]), (41, [53, 57, 64, 71]), (36, [55, 59, 64, 67]), (40, [55, 59, 62, 67])]  # Am9 Fmaj7#11 Cmaj7 Em7
    motif = [(0, 2, 76), (2, 1, 74), (3, 3, 71), (6, 2, 72), (8, 4, 69), (12, 2, 67), (14, 2, 71)]
    for bar in range(32):
        root, tones = prog[(bar // 2) % 4]; b0 = bar * 4
        if bar % 2 == 0:
            for j, m in enumerate(tones): s.play("pad", pad, m, b0, 8, 0.5, pan=(j - 1.5) * 0.4)
            s.play("bass", subbass, root - 12, b0, 7.5, 0.85)
        for i in range(8):
            m = tones[[0, 2, 1, 3, 2, 1, 3, 2][i]] + 12
            s.play("arp", pluck, m, b0 + i * 0.5, 0.5, 0.32 + 0.1 * (i == 0), pan=0.5 * np.sin(i * 1.7 + bar))
        if 8 <= bar < 28:
            s.place("drums", kick(soft=True) * 0.8, b0)
            for i in range(8): s.place("drums", hat(soft=True) * (0.5 + 0.5 * (i % 2)), b0 + i * 0.5, pan=-0.3)
            s.place("drums", snare(soft=True) * 0.5, b0 + 3)
        if 12 <= bar < 28 and bar % 4 == 0:
            for (b, d, m) in motif: s.play("lead", bell, m + 12, b0 + b, d, 0.5, pan=0.2)
    return master(s, {"pad": 0.5, "arp": 0.6, "lead": 0.7, "drums": 0.15},
                  {"pad": 0.6, "arp": 0.55, "bass": 0.8, "drums": 0.7, "lead": 0.45}, lowpass=9000)

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out, exist_ok=True)
    for name, fn in (("music_title", title_track), ("music_day", day_track), ("music_night", night_track)):
        _cache.clear()
        write(os.path.join(out, name + ".ogg"), fn())
