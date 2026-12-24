"""Synthesises the workshop sounds as 16-bit mono PCM at 22050 Hz, next to this script.

    python workshop.py [wav-dir]

ui-move, ui-open, ui-back   short clicks of the menu
spray                       a spray gun that swells, hisses and stops
impact                      something heavy bolted on: a dull hit with a ring of metal
thud                        a car landing on its tyres
clunk                       a big lamp switched on
pump                        the electric pump of a hydraulic suspension under load
valve                       its valve letting the pressure go
sparkle                     the glint that runs over fresh paint

Everything is shaped noise and sines from a fixed seed, so a run gives the same files again. Needs numpy.
"""
import os
import sys
import wave

import numpy as np

from nitro import RATE, PEAK, band, sweep

rng = np.random.default_rng(1107)


def t(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def noise(x):
    return rng.standard_normal(len(x))


def decay(x, seconds, attack=0.001):
    return np.clip(x / attack, 0, 1) * np.exp(-x / seconds)


def ring(x, partials, start=0.0):
    out = np.zeros(len(x))
    y = np.maximum(x - start, 0)
    for freq, amp, dur in partials:
        out += amp * np.sin(2 * np.pi * freq * y) * np.exp(-y / dur) * (x >= start)
    return out


def click(freq, dur, bright):
    x = t(0.07)
    return ring(x, [(freq, 0.7, dur), (freq * 2.4, 0.3, dur * 0.5)]) + bright * band(noise(x), 2500, 8000) * decay(x, 0.004)


def spray():
    x = t(2.3)
    shape = np.clip(x / 0.07, 0, 1) * np.clip((2.3 - x) / 0.28, 0, 1)
    passes = 0.72 + 0.28 * np.sin(2 * np.pi * 1.35 * x - 0.6)
    hiss = sweep(noise(x), lambda s: 5200 + 1300 * np.sin(2 * np.pi * 1.35 * s), lambda s: 2100)
    body = band(noise(x), 900, 2600)
    trigger = band(noise(x), 1500, 6000) * (decay(x, 0.006) + decay(np.maximum(x - 2.05, 0), 0.006) * (x > 2.05))
    return (hiss * 1.0 + body * 0.35) * shape * passes + trigger * 0.8


def impact():
    x = t(0.6)
    hit = np.sin(2 * np.pi * (150 * x - 90 * x ** 2)) * decay(x, 0.05)
    metal = ring(x, [(612, 0.30, 0.10), (1187, 0.24, 0.08), (1933, 0.18, 0.06), (3120, 0.10, 0.04)])
    return hit * 1.1 + metal + band(noise(x), 700, 5200) * decay(x, 0.012) * 0.9


def thud():
    x = t(0.75)
    low = np.sin(2 * np.pi * (74 * x + 9 * np.exp(-x / 0.03))) * decay(x, 0.12, 0.003)
    tyre = band(noise(x), 90, 700) * decay(x, 0.07, 0.003) * 1.5
    y = np.maximum(x - 0.10, 0)
    rattle = band(noise(x), 1400, 4200) * np.exp(-y / 0.05) * (x > 0.10) * 0.28
    creak = ring(x, [(212, 0.10, 0.16), (347, 0.07, 0.12)], 0.16)
    return low * 1.2 + tyre + rattle + creak


def clunk():
    x = t(0.9)
    relay = band(noise(x), 600, 3500) * decay(x, 0.010)
    low = np.sin(2 * np.pi * 58 * x) * decay(x, 0.09, 0.002)
    hum = (np.sin(2 * np.pi * 100 * x) + 0.4 * np.sin(2 * np.pi * 200 * x) + 0.2 * np.sin(2 * np.pi * 300 * x)) * np.clip(x / 0.03, 0, 1) * np.exp(-x / 0.25)
    room = band(noise(x), 200, 1200) * decay(x, 0.16, 0.01) * 0.35
    return relay * 1.3 + low * 1.0 + hum * 0.18 + room


def pump():
    x = t(0.62)
    load = 1 - 0.16 * np.clip(x / 0.5, 0, 1)
    phase = 2 * np.pi * np.cumsum(188 * load * np.clip(0.55 + x / 0.09, 0, 1)) / RATE
    motor = np.sin(phase) + 0.6 * np.sin(2 * phase + 0.4) + 0.45 * np.sin(3 * phase) + 0.3 * np.sin(5 * phase) + 0.18 * np.sin(8 * phase)
    motor = np.tanh(motor * 1.4)
    grit = band(noise(x), 900, 3600) * (0.6 + 0.4 * np.sin(phase))
    shape = np.clip(x / 0.02, 0, 1) * np.clip((0.62 - x) / 0.12, 0, 1)
    return (band(motor, 120, 3800) * 0.8 + grit * 0.35) * shape


def valve():
    x = t(0.55)
    hiss = sweep(noise(x), lambda s: 5200 - 5200 * min(s, 0.5), lambda s: 1700)
    return hiss * decay(x, 0.13, 0.004) + band(noise(x), 300, 1400) * decay(x, 0.02) * 0.7


def sparkle():
    x = t(1.1)
    out = np.zeros(len(x))
    for i, f in enumerate((2093, 2637, 3136, 4186, 5274)):
        out += ring(x, [(f, 0.34 - i * 0.03, 0.22), (f * 2.01, 0.08, 0.10)], i * 0.055)
    swish = sweep(noise(x), lambda s: 3000 + 5200 * min(s / 0.4, 1), lambda s: 900) * np.clip(x / 0.2, 0, 1) * np.exp(-np.maximum(x - 0.25, 0) / 0.12)
    return out + swish * 0.25


SOUNDS = {
    "ui-move": lambda: click(1250, 0.010, 0.25) * 0.8,
    "ui-open": lambda: click(720, 0.022, 0.5),
    "ui-back": lambda: click(470, 0.022, 0.35),
    "spray": spray, "impact": impact, "thud": thud, "clunk": clunk, "pump": pump, "valve": valve, "sparkle": sparkle,
}


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    wavs = sys.argv[1] if len(sys.argv) > 1 else None
    if wavs:
        os.makedirs(wavs, exist_ok=True)
    for name, make in SOUNDS.items():
        x = make()
        x = x - np.mean(x)
        tail = min(len(x), int(0.01 * RATE))
        x[-tail:] *= np.linspace(1, 0, tail)
        data = (x / np.max(np.abs(x)) * PEAK * 32767).astype("<i2").tobytes()
        with open(os.path.join(here, name + ".pcm"), "wb") as f:
            f.write(data)
        if wavs:
            with wave.open(os.path.join(wavs, name + ".wav"), "wb") as w:
                w.setnchannels(1)
                w.setsampwidth(2)
                w.setframerate(RATE)
                w.writeframes(data)
        print(name, len(data), "bytes")


if __name__ == "__main__":
    main()
