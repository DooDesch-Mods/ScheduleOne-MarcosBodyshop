"""
The workshop's sounds in the running game: every recording is found, every cue plays, and each install effect plays the
cues that belong to it at the right second. PASS or FAIL per check.

    python sound_check.py --slot mptest

Needs a Debug build and a loaded save. On the 0.4.8 test copy: beta048/s1beta.py --test <this file> --slot mptest7.
"""
import argparse
import os
import re
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import juice_check as j  # noqa: E402

LINE = re.compile(r"^\[(\d+):(\d+):(\d+)\.(\d+)\].*?\[Cue\] (\S+) x[\d.]+ (in the hall|outside) t ([\d.]+)", re.M)

# category, entry, seconds to wait, and the cues that have to come: name -> earliest and latest second after the first cue
EFFECTS = (
    ("paint", "factory_red", 4, {"spray": (0, 0.1), "spray-end": (1.4, 2.4), "gloss": (1.5, 2.6)}),
    ("engine", "engine_3", 4, {"hit": (0, 1.2), "starter": (0.7, 1.0), "growl": (1.5, 1.8), "scream": (1.5, 1.8), "pop": (2.4, 3.0)}),
    ("turbo", "turbo", 4, {"starter": (0.7, 1.0), "spool": (1.5, 1.8), "blowoff": (2.4, 2.8)}),
    ("tyres", "bodyshop_tyres_grip", 4, {"jack-up": (0, 0.1), "hit": (0.3, 1.5), "land": (1.4, 2.6)}),
    ("brakes", "brakes_1", 4, {"jack-up": (0, 0.1), "hit": (0.3, 1.5), "brake": (0.8, 1.6), "land": (1.4, 2.6)}),
    ("stance", "bodyshop_stance_monster", 4, {"stretch": (0.8, 1.3), "land": (1.4, 2.6), "land-heavy": (1.4, 2.6)}),
    ("stance", "bodyshop_stance_slammed", 4, {"land": (1.4, 2.6), "scrape": (1.4, 2.6)}),
    ("booster", "bodyshop_nitro", 4, {"nitro-on": (0.5, 1.2), "nitro-roar": (0.5, 1.2), "spit": (0.5, 2.2), "nitro-off": (1.5, 2.6)}),
    ("steering", "bodyshop_steering_1", 4, {"lock": (0, 2.2)}),
    ("weight", "bodyshop_weight_1", 4, {"hit": (0, 1), "panel": (0, 1)}),
    ("hydraulics", "bodyshop_hydraulics_1", 4, {"pump": (0, 1.6), "valve": (0, 2), "hop": (0.5, 2.5), "land": (1, 3)}),
)


def heard(text):
    return [(m.group(5), int(m.group(1)) * 3600 + int(m.group(2)) * 60 + int(m.group(3)) + float("0." + m.group(4)), m.group(6)) for m in LINE.finditer(text)]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--slot", default=os.environ.get("S1_SLOT", "mptest"))
    ap.add_argument("--only", default="", help="only the effects of these categories, comma separated")
    a = ap.parse_args()
    j.SLOT, j.SHOTS = a.slot, ""
    j.LOG = j.log_of(a.slot)
    whole = j.log()
    ready = re.findall(r"\[Sound\] (\d+) sounds from (\d+) recordings ready.*", whole)
    lost = re.findall(r"\[Sound\] .* are not in the game: .*", whole)
    j.check(bool(ready) and not lost, "every recording is in the game", lost[-1] if lost else "%s sounds, %s recordings" % ready[-1] if ready else "no line in the log")

    j.run("chassis car remove")
    time.sleep(0.6)
    j.run("chassis car put cheetah 11.7 1.3 -18.0 240")
    j.s1("tp", "8.5", "1.2", "-17", "--yaw", "120")
    time.sleep(3)
    names = re.search(r"sounds: (.+)", j.run("bodyshop cue"))
    names = names.group(1).split() if names else []
    j.check(len(names) > 30, "the table lists its sounds", str(len(names)))
    start = len(j.log())
    for n in names:
        j.run("bodyshop cue " + n)
    time.sleep(1)
    text = j.log()[start:]
    played = {n for n, _, _ in heard(text)}
    j.check(not [n for n in names if not n.startswith("ui-") and n not in played], "every cue plays", str(sorted(set(names) - played)))
    faults = re.findall(r"\[Sound\] .*", text)
    j.check(not faults, "no sound fails", "; ".join(faults[:3]))
    time.sleep(2)

    for category, entry, seconds, want in EFFECTS:
        if a.only and category not in a.only.split(","):
            continue
        start = len(j.log())
        j.run("bodyshop fx %s %s" % (category, entry))
        time.sleep(seconds)
        got = heard(j.log()[start:])
        zero = got[0][1] if got else 0
        late = []
        for name, (first, last) in want.items():
            at = [t - zero for n, t, _ in got if n == name]
            if not any(first - 0.05 <= t <= last for t in at):
                late.append("%s %s" % (name, ["%.2f" % t for t in at] or "never"))
        j.check(not late, "%s %s has its sounds" % (category, entry), "; ".join(late) or " ".join("%s@%.2f" % (n, t - zero) for n, t, _ in got))
    j.run("chassis car remove")
    print("%d check(s) failed" % j.fails)
    sys.exit(1 if j.fails else 0)


if __name__ == "__main__":
    main()
