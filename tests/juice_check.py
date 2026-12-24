"""
Ride height, hydraulics, the install effects and the show ride, checked in a running game. PASS or FAIL per check.

    python juice_check.py --slot mptest [--only stand,dance,shop,high,yard,save] [--shots <folder>]

Needs Debug builds of this mod and Chassis and a loaded save, e.g.
    session.ps1 -Build _wt-Chassis-<topic>,_wt-MarcosBodyshop-<topic> -Check <this file>
As a -Check it takes the slot from S1_SLOT. Exit code 1 on any FAIL.

stand  a coupe and a van in every ride height: upright, still, tyres on the ground, body clear of it, in and out
dance  each hydraulics stage hops higher, the held sides lift, the car stays where it is
shop   one purchase of every kind in Marco's hall: its effect runs to the end and the car is as before
high   the tallest car as a monster truck fits the hall and is found there again
yard   a monster truck is served in the yard, with a show ride
save   ride height and hydraulics are the same after saving, leaving to the menu and loading
"""
import argparse
import json
import os
import re
import subprocess
import sys
import time

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
S1 = os.path.join(ROOT, "Workspace", "tools", "bridge", "s1.py")
FLAT = (11.7, 1.3, -18.0)  # the yard in front of Marco's hall
CARS = ["cheetah", "veeper"]
STANCES = ["low", "slammed", "offroad", "donk", "monster"]
fails = 0


def s1(*args):
    p = subprocess.run([sys.executable, "-I", S1, "--slot", SLOT, *args], capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=120)
    return p.stdout + p.stderr


def run(cmd):
    return s1("run", cmd)


def check(ok, name, text=""):
    global fails
    fails += 0 if ok else 1
    print(("PASS " if ok else "FAIL ") + name + (": " + text if text else ""), flush=True)
    return ok


def log():
    with open(LOG, encoding="utf-8", errors="replace") as f:
        return f.read()


def wait(pattern, start, seconds):
    until = time.time() + seconds
    while time.time() < until:
        m = re.search(pattern, log()[start:])
        if m:
            return m
        time.sleep(0.25)
    return None


def shot(name, eye=None, target=None):
    if not SHOTS:
        return
    out = s1("cam", "shot", "--sight", "off", "--hud", "hide", "--fov", "45", "--eye", *map(str, eye), "--target", *map(str, target)) if eye else s1("shot")
    m = re.search(r'([A-Z]:[^"\n]*\.png)', out)
    if m:
        import shutil
        os.makedirs(SHOTS, exist_ok=True)
        shutil.copy(m.group(1).replace("\\\\", "\\"), os.path.join(SHOTS, name + ".png"))


def num(text, key):
    m = re.search(r"\b" + key + r" (-?[\d.]+)", text)
    return float(m.group(1)) if m else None


def put(code):
    run("chassis car remove")
    time.sleep(0.6)
    out = run("chassis car put %s %s %s %s 240" % ((code,) + FLAT))
    time.sleep(2.5)
    return check("car put:" in out and "not spawned" not in out, code + " spawned")


def standing(name, wheel=None):
    t = run("bodyshop stand")
    tilt, speed, gap, clear, size = (num(t, k) for k in ("tilt", "speed", "wheelgap", "clearance", "wheel"))
    if tilt is None or gap is None or clear is None:
        return check(False, name, t.strip()[-200:]), None
    ok = tilt < 4 and speed < 0.15 and abs(gap) < 0.06 and clear > 0.02
    return check(ok, name, "tilt %.1f, speed %.2f, tyre gap %.3f, clearance %.3f, wheel %.2f m" % (tilt, speed, gap, clear, size)), (clear, size)


def stand():
    for car in CARS:
        if not put(car):
            continue
        run("chassis tune clear")
        time.sleep(1)
        _, stock = standing(car + " stock")
        for st in STANCES:
            run("chassis tune part bodyshop_stance_" + st)
            time.sleep(3)
            _, m = standing("%s %s" % (car, st))
            shot("stand-%s-%s" % (car, st), (17.2, 1.5, -21.2), (11.7, 1.0, -18.0))
            if stock and m:
                lower = st in ("low", "slammed")
                check(m[0] < stock[0] if lower else m[0] > stock[0], "%s %s sits %s" % (car, st, "lower" if lower else "higher"), "%.3f against %.3f" % (m[0], stock[0]))
            if st in ("slammed", "donk", "monster"):
                run("chassis car enter " + car)
                time.sleep(2)
                standing("%s %s with driver" % (car, st))
                start = len(log())
                run("bodyshop exit")
                m2 = wait(r"exit: out (\w+), over ground (-?[\d.]+), from the car ([\d.]+)", start, 5)
                check(bool(m2) and m2.group(1) == "True" and -0.3 < float(m2.group(2)) < 1.8, "%s %s get out" % (car, st), m2.group(0) if m2 else "no answer")
        run("chassis tune remove stance")
        time.sleep(3)
        _, back = standing(car + " back to stock")
        if stock and back:
            check(abs(back[0] - stock[0]) < 0.02 and abs(back[1] - stock[1]) < 0.02, car + " stock again", "%.3f / %.3f" % (back[0], stock[0]))


def watch(seconds, *commands):
    start = len(log())
    run("bodyshop hydro watch %s" % seconds)
    for c in commands:
        run("bodyshop hydro " + c)
    m = wait(r"hydro watch: up ([\d.]+) down (-?[\d.]+) pitch ([\d.]+) roll ([\d.]+) moved ([\d.]+)", start, seconds + 6)
    return [float(x) for x in m.groups()] if m else None


def dance():
    if not put("cheetah"):
        return
    last = 0
    for stage in (1, 2, 3):
        run("chassis tune part bodyshop_hydraulics_%d" % stage)
        run("chassis car enter cheetah")
        time.sleep(2)
        m = watch(3, "hop")
        check(bool(m) and m[0] > last + 0.05 and m[4] < 0.6, "hydraulics %d hops higher" % stage, str(m))
        last = m[0] if m else last
        for side, axis in (("front", 2), ("left", 3)):
            m = watch(2.5, side + " 1.5")
            check(bool(m) and m[axis] > 1.5 and m[4] < 0.6, "hydraulics %d raises the %s" % (stage, side), str(m))
        time.sleep(1)
        standing("hydraulics %d settles" % stage)
    run("bodyshop exit")


BUYS = [
    ("paint", "paint"), ("engine", "engine_1"), ("tyres", "bodyshop_tyres_grip"), ("brakes", "brakes_1"), ("suspension", "suspension_1"),
    ("stance", "bodyshop_stance_low"), ("hydraulics", "bodyshop_hydraulics_1"), ("transmission", "transmission_1"), ("turbo", "turbo"),
    ("steering", "bodyshop_steering_1"), ("weight", "bodyshop_weight_1"), ("booster", "bodyshop_nitro"), ("horn", "bodyshop_clown"),
    ("looks", "xenon_blue"), ("looks", "neon_blue"), ("looks", "tint_limo"), ("looks", "rims_gold"), ("looks", "smoke_red"),
    ("trunk", "bodyshop_trunk_1"), ("engine", "stock"),
]


def open_menu(car, door=""):
    run("chassis car remove")
    time.sleep(0.6)
    run(("bodyshop hall " + door).strip())
    time.sleep(0.6)
    s1("tp", "5", "1.2", "-8.5", "--yaw", "180")
    run("spawnvehicle " + car)
    time.sleep(2)
    s1("tp", "3", "1.2", "-18")
    run("bodyshop cash 200000")
    start = len(log())
    run("bodyshop open")
    m = wait(r"\[Menu\] open: garage 'marco', bay '(\w+)'", start, 8)
    check(bool(m), car + " menu opens", m.group(1) if m else "")
    time.sleep(1.5)
    return bool(m)


def buy(category, entry):
    if entry == "paint":
        m = re.search(r'"id":"([^"]*(?:metal|chrome)[^"]*gold[^"]*)"', run("bodyshop list paint"), re.I) or re.search(r'"id":"([^"]*blue[^"]*)"', run("bodyshop list paint"), re.I)
        if not m:
            return check(False, "paint entry found")
        entry = m.group(1)
    run("bodyshop list " + category)
    run("bodyshop pick %s/%s" % (category, entry))
    time.sleep(0.8)
    start = len(log())
    out = run("bodyshop buy %s/%s" % (category, entry))
    name = re.escape(category + "/" + entry)
    m = wait(r"install effect " + name + r" done after ([\d.]+) s", start, 7)
    return check(bool(m), "%s/%s goes in" % (category, entry), (m.group(1) + " s") if m else out.strip()[-160:])


def leave(name):
    start = len(log())
    run("bodyshop key back")
    time.sleep(0.4)
    run("bodyshop key back")
    m = wait(r"\[Show\] .*? (hall dark|yard, no darkening)", start, 4)
    check(bool(m), name + " show ride starts", m.group(0)[:150] if m else "")
    end = wait(r"\[Show\] over\.", start, 12)
    closed = wait(r"\[Menu\] closed", start, 4)
    check(bool(end and closed), name + " show ride ends and the menu closes")
    return m


def shop():
    if not open_menu("shitbox"):
        return
    before = run("bodyshop stand")
    for c, e in BUYS[:LIMIT]:
        buy(c, e)
    after = run("bodyshop stand")
    check(abs((num(after, "tilt") or 0) - (num(before, "tilt") or 0)) < 2, "the car stands as before", after.strip()[-160:])
    m = leave("hall")
    check(bool(m) and "hall dark" in m.group(0), "the hall goes dark")


def high():
    """The tallest car as a monster truck: it stays in the hall, and the hall still finds it for the next visit."""
    if not open_menu("dinkler"):
        return
    buy("stance", "bodyshop_stance_monster")
    time.sleep(1)
    shot("hall-monster")
    leave("tall car")
    start = len(log())
    run("bodyshop open")
    check(bool(wait(r"\[Menu\] open:.*bay 'hall'", start, 8)), "the hall finds the tall car again")
    run("bodyshop key back")
    time.sleep(1)


def yard():
    # Every car of the game fits the hall even as a monster truck; a lower door stands in for a larger car.
    if not open_menu("veeper", "2.9"):
        return
    start = len(log())
    buy("stance", "bodyshop_stance_monster")
    check(bool(wait(r"the menu goes on in the yard", start, 6)), "the monster truck is taken to the yard")
    time.sleep(2)
    shot("yard-monster")
    standing("monster truck in the yard")
    m = leave("yard")
    run("bodyshop hall")
    check(bool(m) and "yard" in m.group(0), "no darkening in the yard")


def save():
    if not open_menu("shitbox"):
        return
    buy("stance", "bodyshop_stance_donk")
    buy("hydraulics", "bodyshop_hydraulics_2")
    leave("save")
    time.sleep(1)
    before = run("bodyshop stand")
    sys.path.insert(0, os.path.dirname(S1))
    import s1 as bridge
    game = bridge.Game(SLOT)
    slot = game.health().get("saveSlot")
    if not isinstance(slot, int) or slot < 1:
        slot = 5  # an older bridge does not know it; test slots load save 5
    check(bool(game.call("save_now", timeout_ms=30000).get("ok")), "the game saves", "slot %s" % slot)
    time.sleep(4)
    game.call("return_to_menu")
    until = time.time() + 90
    while time.time() < until and (game.health().get("inGame") or game.health().get("loading")):
        time.sleep(0.5)
    start = len(log())
    answer = game.call("load_save", {"slot": slot}, timeout_ms=180000)
    s1("wait-ready", "--timeout", "90")
    if not check(bool(answer.get("ok")) and bool(game.health().get("inGame")), "the save loads again", str(answer.get("error") or "")):
        return
    s1("tp", "3", "1.2", "-18")
    time.sleep(4)
    after = run("bodyshop stand")
    same = all(num(before, k) is not None and num(after, k) is not None and abs(num(before, k) - num(after, k)) < 0.02 for k in ("wheel", "clearance"))
    check(same, "the ride height is still there", "%s | %s" % (before.strip()[-150:], after.strip()[-150:]))
    run("chassis car enter shitbox")
    time.sleep(2)
    m = watch(3, "hop")
    check(bool(m) and m[0] > 0.3, "the hydraulics are still there", str(m))
    run("bodyshop exit")


def log_of(slot):
    table = json.loads(subprocess.run([sys.executable, os.path.join(ROOT, "Workspace", "tools", "slots", "slots.py"), "table"], capture_output=True, text=True).stdout)
    # The 0.4.8 test copy is not in the slot table; beta048/s1beta.py --test runs this file against it.
    root = table[slot]["root"] if slot in table else os.path.join(ROOT, "_MPTest" + slot[-1], "Schedule I")
    return os.path.join(root, "MelonLoader", "Latest.log")


def no_errors(start):
    bad = [l for l in log()[start:].splitlines() if re.search(r"\[(Marco's Bodyshop|Marco's_Bodyshop|MarcosBodyshop|Chassis)\]", l) and re.search(r"ERROR|failed|Exception", l)]
    bad += [l for l in log()[start:].splitlines() if "Unhandled exception" in l or "Il2CppException" in l]
    check(not bad, "no errors in the log", " | ".join(bad[:6])[:900])


def main():
    global SLOT, LOG, SHOTS, LIMIT
    ap = argparse.ArgumentParser()
    ap.add_argument("--slot", default=os.environ.get("S1_SLOT", "mptest"))
    ap.add_argument("--only", default=os.environ.get("JUICE_ONLY", "stand,dance,shop,high,yard,save"))
    ap.add_argument("--buys", type=int, default=99, help="only the first N purchases of the shop part")
    ap.add_argument("--shots", default=os.environ.get("JUICE_SHOTS", ""))
    a = ap.parse_args()
    SLOT, SHOTS, LIMIT = a.slot, a.shots, a.buys
    LOG = log_of(SLOT)
    start = len(log())
    s1("time", "1200")
    for part in a.only.split(","):
        {"stand": stand, "dance": dance, "shop": shop, "high": high, "yard": yard, "save": save}[part.strip()]()
    no_errors(start)
    print("%d check(s) failed" % fails)
    sys.exit(1 if fails else 0)


if __name__ == "__main__":
    main()
