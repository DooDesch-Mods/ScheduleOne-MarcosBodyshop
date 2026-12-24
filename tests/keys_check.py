"""
The hydraulics key and the skip keys with real key presses, and a corner with the high ride heights. PASS or FAIL per check.

    python keys_check.py --slot mptest [--only corner,nitro,keys,skip]

Needs Debug builds of this mod and Chassis and a loaded save. The keys and skip parts bring the game window to the front
for a few seconds at a time and send keys only, never the mouse. They wait until nobody has used the PC for a while.
On the 0.4.8 test copy: beta048/s1beta.py --test <this file> --slot mptest7.

corner  Donk and Monster Truck take full lock at town speed without tipping over
nitro   from a stand, the car gets further with nitro than without
keys    X hops, X with W/A/S/D raises the sides and Space hops while the car stays put and does not brake; then W drives
skip    Enter buys in the menu, Space and Enter end the install effect without buying again
"""
import argparse
import ctypes
import json
import os
import re
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import juice_check as j  # noqa: E402

INPUT = os.path.join(HERE, "..", "tools", "realinput.py")
PAD = ("0", "120.6", "-100", "0")
SPEEDS = (30, 50, 70)
CORNER_CARS = os.environ.get("CORNER_CARS", "")  # only these ride heights, comma separated
QUIET = 20  # seconds without any input before keys are sent
_mine = None


class LASTINPUTINFO(ctypes.Structure):
    _fields_ = [("cbSize", ctypes.c_uint), ("dwTime", ctypes.c_uint)]


def last_input():
    i = LASTINPUTINFO(ctypes.sizeof(LASTINPUTINFO), 0)
    ctypes.windll.user32.GetLastInputInfo(ctypes.byref(i))
    return i.dwTime


class InUse(Exception):
    pass


def quiet():
    """Waits until nobody is using the PC. The keys sent here do not count as use."""
    until = time.time() + 240
    while last_input() != _mine and ctypes.windll.kernel32.GetTickCount() - last_input() < QUIET * 1000:
        if time.time() > until:
            raise InUse()
        time.sleep(1)


def press(*steps):
    global _mine
    quiet()
    p = subprocess.run([sys.executable, "-I", INPUT, str(PID), *map(str, steps)], capture_output=True, text=True)
    _mine = last_input()
    ok = p.returncode == 0 and "FAILED" not in p.stdout
    return ok or j.check(False, "keys sent", (p.stdout + p.stderr).strip()[-300:])


def pad(car, *parts):
    j.run("bodyshop pad")
    j.run("chassis car remove")
    time.sleep(0.6)
    out = j.run("chassis car put %s %s %s %s %s" % ((car,) + PAD))
    time.sleep(2)
    for p in parts:
        j.run("chassis tune part " + p)
    time.sleep(3)
    entered = j.run("chassis car enter " + car)
    time.sleep(2)
    return j.check("car put:" in out and "(driver)" in entered, " ".join((car,) + parts) + " on the pad", "" if "(driver)" in entered else entered.strip()[-200:])


def corner():
    for car, part in (("cheetah", ""), ("cheetah", "donk"), ("cheetah", "monster"), ("veeper", ""), ("veeper", "donk"), ("veeper", "monster")):
        if CORNER_CARS and (part or "stock") not in CORNER_CARS.split(","):
            continue
        for speed in SPEEDS:
            # Every run starts at the same end of the pad, else the next one runs out of road before it is up to speed.
            if not pad(car, *(["bodyshop_stance_" + part] if part else [])):
                break
            start = len(j.log())
            j.run("bodyshop corner %d 4" % speed)
            m = j.wait(r"corner: entry ([\d.]+) slowest (-?[\d.]+) lean ([\d.]+) after ([\d.]+)", start, 30)
            name = "%s %s at %d km/h" % (car, part or "stock", speed)
            if not j.check(bool(m) and float(m.group(1)) >= speed * 0.8, name + " gets up to speed", m.group(0) if m else "no answer"):
                break
            if not j.check(bool(m) and float(m.group(4)) < 20 and float(m.group(3)) < 45, name + " stays on its wheels", m.group(0) if m else "no answer"):
                break


def nitro():
    """The same full throttle from a stand, without and with nitro: with it the car has to get further."""
    way = {}
    for burn in (False, True):
        if not pad("cheetah", "bodyshop_nitro"):
            return
        start = len(j.log())
        j.run("bodyshop hydro watch 5")
        j.run("chassis drive 1 0 4.5")
        if burn:
            j.run("bodyshop nitro 4")
        m = j.wait(r"hydro watch: up ([\d.]+) down (-?[\d.]+) pitch ([\d.]+) roll ([\d.]+) moved ([\d.]+) top ([\d.]+)", start, 12)
        way[burn] = float(m.group(5)) if m else 0
        if burn:
            time.sleep(1)
            m = re.search(r"boosted (\d+) physics steps", j.log()[start:])
            j.check(bool(m) and int(m.group(1)) > 50, "the nitro drives the wheels", m.group(0) if m else "no line in the log")
    j.check(way[False] > 5 and way[True] > way[False] * 1.15, "nitro pushes the car", "%.1f m without, %.1f m with" % (way[False], way[True]))


def watched(name, good, *steps):
    quiet()
    start = len(j.log())
    j.run("bodyshop hydro watch 6")
    if not press(*steps):
        return
    m = j.wait(r"hydro watch: up ([\d.]+) down (-?[\d.]+) pitch ([\d.]+) roll ([\d.]+) moved ([\d.]+) top ([\d.]+)", start, 10)
    v = [float(x) for x in m.groups()] if m else None
    j.check(bool(v) and good(*v), name, "up %.2f, pitch %.1f, roll %.1f, moved %.2f m" % (v[0], v[2], v[3], v[4]) if v else "no answer")


def rolled(name, *steps):
    quiet()
    start = len(j.log())
    j.run("bodyshop roll 9")
    if steps:
        press(*steps)
    m = j.wait(r"roll: key (\w+) way ([\d.]+)", start, 10)
    time.sleep(1.5)
    if not j.check(bool(m) and m.group(1) == str(bool(steps)), name, "%s m" % m.group(2) if m else "no answer"):
        return None
    return float(m.group(2))


def keys():
    if not pad("cheetah", "bodyshop_hydraulics_2"):
        return
    still = 0.6
    watched("X tapped hops", lambda up, down, pitch, roll, moved, top: up > 0.3 and moved < still, "key", "x")
    watched("X and W raise the front, the car stays", lambda up, down, pitch, roll, moved, top: pitch > 1.5 and moved < still, "down", "x", "wait", 900, "down", "w", "wait", 1200, "up", "w", "up", "x")
    watched("X and S raise the rear, the car stays", lambda up, down, pitch, roll, moved, top: pitch > 1.5 and moved < still, "down", "x", "wait", 900, "down", "s", "wait", 1200, "up", "s", "up", "x")
    watched("X and A raise the left", lambda up, down, pitch, roll, moved, top: roll > 1.5 and moved < still, "down", "x", "wait", 900, "down", "a", "wait", 1200, "up", "a", "up", "x")
    watched("X and D raise the right", lambda up, down, pitch, roll, moved, top: roll > 1.5 and moved < still, "down", "x", "wait", 900, "down", "d", "wait", 1200, "up", "d", "up", "x")
    start = len(j.log())
    watched("X held, Space hops", lambda up, down, pitch, roll, moved, top: up > 0.3 and moved < still, "down", "x", "wait", 1500, "key", "space", "wait", 900, "key", "space", "wait", 500, "up", "x")
    j.check("the drive keys drive again" in j.log()[start:], "the drive keys are given back")
    free = rolled("rolls without keys")
    braked = rolled("rolls with S alone", "down", "s", "wait", 1300, "up", "s")
    held = rolled("rolls with X and S", "down", "x", "down", "s", "wait", 1300, "up", "s", "up", "x")
    if free and braked and held:
        j.check(held > free * 0.8 and held > braked * 1.15, "X and S do not brake", "free %.2f m, S %.2f m, X and S %.2f m" % (free, braked, held))
    watched("W drives as before", lambda up, down, pitch, roll, moved, top: moved > 2, "down", "w", "wait", 1500, "up", "w")
    watched("Space holds the car as before", lambda up, down, pitch, roll, moved, top: up < 0.15, "key", "space")
    j.run("bodyshop exit")
    time.sleep(2)


def pick(category, entry):
    """Opens the entry in the page the way its own code does, so Enter buys it."""
    return j.s1("eval", "marcosbodyshop", "(function(){stack=[stack[0]];function to(id){var l=level();for(var i=0;i<l.rows.length;i++)"
                "if(l.rows[i].id===id)l.pick=i;}to('%s');render();enter();to('%s');changed();return picked().id;})()" % (category, entry))


def skip():
    if not j.open_menu("shitbox"):
        return
    for key, category, entry in (("space", "engine", "engine_1"), ("enter", "brakes", "brakes_1")):
        answer = pick(category, entry)
        time.sleep(1)
        start = len(j.log())
        press("key", "enter", "wait", 1050, "key", key)
        m = j.wait(r"install effect " + category + "/" + entry + r" (cut short|done) after ([\d.]+) s", start, 8)
        j.check(bool(m) and m.group(1) == "cut short", key + " ends the install effect", m.group(0) if m else answer.strip()[-200:])
        time.sleep(1.5)
        began = len(re.findall(r"install effect \S+ on net", j.log()[start:]))
        j.check(began == 1, key + " buys nothing else", "%d effect(s) began" % began)
    start = len(j.log())
    j.run("bodyshop key back")
    time.sleep(0.4)
    j.run("bodyshop key back")
    j.check(bool(j.wait(r"\[Show\] .*?hall dark", start, 4)), "the show ride starts")
    begun = time.time()
    press("key", "space")
    j.check(bool(j.wait(r"\[Show\] over", start, 8)) and time.time() - begun < 5.5, "Space ends the show ride", "%.1f s" % (time.time() - begun))


def main():
    global PID
    ap = argparse.ArgumentParser()
    ap.add_argument("--slot", default=os.environ.get("S1_SLOT", "mptest"))
    ap.add_argument("--only", default=os.environ.get("KEYS_ONLY", "corner,nitro,keys,skip"))
    a = ap.parse_args()
    j.SLOT, j.SHOTS = a.slot, ""
    j.LOG = j.log_of(a.slot)
    folder = os.path.dirname(os.path.dirname(j.LOG)).lower() + os.sep
    p = subprocess.run(["pwsh", "-NoProfile", "-Command", "Get-CimInstance Win32_Process -Filter \"Name='Schedule I.exe'\" | "
                        "Select-Object ProcessId,ExecutablePath | ConvertTo-Json -AsArray"], capture_output=True, text=True)
    pids = [x["ProcessId"] for x in json.loads(p.stdout or "[]") if (x["ExecutablePath"] or "").lower().startswith(folder)]
    if not j.check(len(pids) == 1, "one game runs in the slot", str(pids)):
        sys.exit(1)
    PID = pids[0]
    start = len(j.log())
    for part in a.only.split(","):
        try:
            {"corner": corner, "nitro": nitro, "keys": keys, "skip": skip}[part.strip()]()
        except InUse:
            print("SKIP the rest of %s: somebody uses the PC" % part, flush=True)
    j.no_errors(start)
    print("%d check(s) failed" % j.fails)
    sys.exit(1 if j.fails else 0)


if __name__ == "__main__":
    main()
