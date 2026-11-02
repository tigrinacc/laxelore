"""PROJETO: sons de clima gerados (o cliente não tem chuva nem trovão): chuva em laço e 3 trovões distantes.

    python3 tools/make_weather_sounds.py ../LaxeLore/assets/sound/ambient
"""
import sys, os
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, lfilter

SR = 22050
rng = np.random.default_rng(7)

def lp(x, hz, order=2):
    b, a = butter(order, hz / (SR / 2), "low"); return lfilter(b, a, x)

def hp(x, hz, order=2):
    b, a = butter(order, hz / (SR / 2), "high"); return lfilter(b, a, x)

def norm(x, peak):
    return x / (np.max(np.abs(x)) + 1e-9) * peak

def save(path, x):
    wavfile.write(path, SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))

def rain(sec=8.0):
    """Chuva macia: chiado grave e abafado (passa-baixa 2,2 kHz) com poucos pingos suaves."""
    n = int(SR * sec)
    hiss = hp(lp(rng.normal(0, 1, n), 2200, 3), 250) * 0.45
    drops = np.zeros(n)
    for _ in range(int(sec * 45)):                       # pingos: poucos e abafados
        i = rng.integers(0, n - 600); L = rng.integers(200, 520)
        env = np.exp(-np.linspace(0, 6, L))
        drops[i:i + L] += rng.normal(0, 1, L) * env * rng.uniform(0.1, 0.45)
    drops = hp(lp(drops, 3000), 600) * 0.35
    x = hiss + drops
    # laço sem emenda: os últimos 0,5 s se misturam com o começo
    f = int(SR * 0.5); w = np.linspace(0, 1, f)
    x[:f] = x[:f] * w + x[-f:] * (1 - w)
    return norm(x[:-f], 0.35)

def thunder(sec, crack):
    n = int(SR * sec); t = np.linspace(0, sec, n)
    brown = np.cumsum(rng.normal(0, 1, n)); brown -= lp(brown, 15)   # ruído marrom sem deriva
    rumble = lp(brown, 160, 3)
    env = (1 - np.exp(-t * 12)) * np.exp(-t * (1.1 + 0.4 * rng.random()))
    # rolos: modulação lenta
    roll = 0.6 + 0.4 * lp(rng.normal(0, 1, n), 3)
    x = rumble * env * (roll / (np.max(np.abs(roll)) + 1e-9))
    if crack:
        c = hp(rng.normal(0, 1, n), 700) * np.exp(-t * 18) * 0.35
        x = norm(x, 1) + c
    return norm(x, 0.8)

if __name__ == "__main__":
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    save(os.path.join(out, "rain_loop.wav"), rain())
    for i, (s, c) in enumerate([(5.0, False), (6.0, True), (4.5, False)], 1):
        save(os.path.join(out, f"thunder{i}.wav"), thunder(s, c))
    print("ok")
