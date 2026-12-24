"""
Renders Assets/sounds/cues.txt from the game's exported audio, without the game: one wav per cue, and a table with
length, peak, loudness and the moment of the loudest 5 ms. FAIL for a clip that does not exist or a cue that clips.

    python tests/cue_preview.py <folder with the exported AudioClip files> [--out <folder>] [--only <name>]
"""
import argparse
import os
import subprocess
import sys
import wave

import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
SOUNDS = os.path.join(HERE, "..", "Assets", "sounds")
KEYS = ("at", "pitch", "len", "in", "out", "lp", "hp")


def parse(path):
    alias, cues, cue = {}, {}, None
    for n, line in enumerate(open(path, encoding="utf-8"), 1):
        s = line.strip()
        if not s or s.startswith("#"):
            continue
        if s.startswith("alias "):
            k, v = s[6:].split(" = ")
            alias[k] = v
        elif s.startswith("cue "):
            p = s.split()
            head = dict(zip(p[2::2], map(float, p[3::2])))
            cue = cues[p[1]] = {"gain": head.get("gain", 1.0), "layers": []}
        else:
            head, tail = s.split(" : ")
            p, layer = head.split(), {"vol": 0.0, "loop": False, "clips": []}
            layer["vol"] = float(p.pop(0))
            while p:
                k = p.pop(0)
                if k == "loop":
                    layer["loop"] = True
                elif k in KEYS:
                    layer[k] = float(p.pop(0))
                else:
                    raise SystemExit("line %d: '%s'" % (n, k))
            for c in tail.split(" | "):
                name, span = c.rsplit("@", 1)
                a, _, b = span.partition("-")
                layer["clips"].append((alias.get(name, name), float(a), float(b) if b else None))
            cue["layers"].append(layer)
    return cues


class Clips:
    def __init__(self, folder):
        self.folder, self.have = folder, {}

    def get(self, name):
        if name not in self.have:
            if name.startswith("own:"):
                x = np.frombuffer(open(os.path.join(SOUNDS, name[4:] + ".pcm"), "rb").read(), np.int16) / 32768.0
                x = np.interp(np.arange(len(x) * 2) / 2, np.arange(len(x)), x)
            else:
                path = next((os.path.join(self.folder, name + e) for e in (".ogg", ".wav") if os.path.exists(os.path.join(self.folder, name + e))), None)
                if path is None:
                    raise KeyError(name)
                x = np.frombuffer(subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-ac", "1", "-ar", str(SR), "-"], capture_output=True).stdout, np.float32)
            self.have[name] = x.astype(np.float64)
        return self.have[name]


def layer_sound(clips, layer, variant, seconds):
    name, a, b = layer["clips"][variant % len(layer["clips"])]
    x, pitch = clips.get(name), layer.get("pitch", 1.0)
    end = b if b is not None else len(x) / SR
    long = seconds if layer["loop"] else layer.get("len", (end - a) / pitch)
    pos = a * SR + np.arange(int(long * SR)) * pitch
    if layer["loop"]:
        pos = np.mod(pos, len(x) - 1)
    y = np.interp(pos, np.arange(len(x)), x, right=0.0)
    if "lp" in layer:
        y = sosfilt(butter(2, layer["lp"], "low", fs=SR, output="sos"), y)
    if "hp" in layer:
        y = sosfilt(butter(2, layer["hp"], "high", fs=SR, output="sos"), y)
    t = np.arange(len(y)) / SR
    env = np.ones(len(y))
    if layer.get("in"):
        env *= np.clip(t / layer["in"], 0, 1)
    env *= np.clip((long - t) / max(layer.get("out", 0.01), 0.005), 0, 1)
    return np.concatenate([np.zeros(int(layer.get("at", 0.0) * SR)), y * env * layer["vol"]])


def render(clips, cue, variant=0, seconds=2.0):
    parts = [layer_sound(clips, l, variant + i, seconds) for i, l in enumerate(cue["layers"])]
    out = np.zeros(max(map(len, parts)))
    for p in parts:
        out[:len(p)] += p
    return out * cue["gain"]


def db(v):
    return 20 * np.log10(max(v, 1e-6))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("folder")
    ap.add_argument("--out", default="")
    ap.add_argument("--only", default="")
    a = ap.parse_args()
    clips, fails = Clips(a.folder), 0
    for name, cue in parse(os.path.join(SOUNDS, "cues.txt")).items():
        if a.only and a.only not in name:
            continue
        takes = []
        for v in range(max(len(l["clips"]) for l in cue["layers"])):
            try:
                takes.append(render(clips, cue, v))
            except KeyError as e:
                fails += 1
                print("FAIL %s: no clip %s" % (name, e))
                break
        if not takes:
            continue
        peak = [db(np.abs(t).max()) for t in takes]
        loud, top = [], []
        for t in takes:
            p = np.convolve(t * t, np.ones(SR // 10) / (SR // 10))
            loud.append(db(np.sqrt(p.max())))
            top.append(np.argmax(np.convolve(t * t, np.ones(220))) / SR)
        bad = max(peak) > 3.0
        fails += bad
        print("%s %-12s %d takes  %.2f s  peak %5.1f..%5.1f dB  loudest 100 ms %5.1f..%5.1f dB  hit at %.3f..%.3f s" % (
            "FAIL" if bad else "ok  ", name, len(takes), max(map(len, takes)) / SR, min(peak), max(peak), min(loud), max(loud), min(top), max(top)))
        if a.out:
            os.makedirs(a.out, exist_ok=True)
            x = np.concatenate([np.concatenate([t, np.zeros(SR // 3)]) for t in takes])
            with wave.open(os.path.join(a.out, name + ".wav"), "wb") as f:
                f.setparams((1, 2, SR, 0, "NONE", ""))
                f.writeframes((np.clip(x, -1, 1) * 32767).astype(np.int16).tobytes())
    print("%d problem(s)" % fails)
    return 1 if fails else 0


if __name__ == "__main__":
    sys.exit(main())
