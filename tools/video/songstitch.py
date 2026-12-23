"""song_<name>.bin (dev command songgrab: overlapping 8192-sample windows of what an AudioSource played) -> one wav.
usage: python tools/video/songstitch.py <in.bin> <out.wav>"""
import struct, sys, wave
import numpy as np
raw = open(sys.argv[1], "rb").read(); freq, rate = struct.unpack("<ii", raw[:8]); N = 8192; R = 4 + N * 8
rec = [np.frombuffer(raw, np.float32, N * 2, 8 + k * R + 4).reshape(2, N) for k in range((len(raw) - 8) // R)]
gaps = 0; chans = []
for c in (0, 1):   # (each on its own: the sound card's buffer may move on between reading left and right)
    out = [rec[0][c]]; prev = rec[0][c]; miss = 0
    for w in rec[1:]:
        w = w[c]
        cand = np.where(prev == w[0])[0] if w[0] != 0 else range(0, N - 31, 32)
        s = next((int(s) for s in cand if N - s >= 32 and np.array_equal(w[:N - s], prev[s:])), None)
        if s is None: miss += 1; s = N
        out.append(w[N - s:]); prev = w
    chans.append(np.concatenate(out)); gaps += miss
print("channel lengths", [len(c) for c in chans])
n = min(map(len, chans)); x = np.stack([c[-n:] for c in chans])   # (they end together; one of them may have started a buffer earlier)
loud = np.where(np.abs(x).max(axis=0) > 1e-4)[0]; x = x[:, loud[0]:loud[-1] + 1]
x = x / np.abs(x).max() * 0.89
with wave.open(sys.argv[2], "wb") as f:
    f.setnchannels(2); f.setsampwidth(2); f.setframerate(rate); f.writeframes((x.T * 32767).astype("<i2").tobytes())
print(f"{sys.argv[2]}: {x.shape[1] / rate:.2f} s, {len(rec)} windows, {gaps} gaps")
