"""
Opens the bodyshop the way a player does: walks up to Marco, talks to him, picks the bodyshop's choice. PASS or FAIL
per check. Works with a Release build; game version 0.4.8 translates Marco's choices, so run it in more than one language.

    python marco_talk.py --slot mptest [--expect <Marco's own text before the mod changes it>]

Needs a loaded save. Exit code 1 on any FAIL.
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
sys.path.insert(0, os.path.dirname(S1))
fails = 0


def check(ok, name, text=""):
    global fails
    fails += 0 if ok else 1
    print(("PASS " if ok else "FAIL ") + name + (": " + text if text else ""), flush=True)
    return ok


def log_of(slot):
    table = json.loads(subprocess.run([sys.executable, os.path.join(ROOT, "Workspace", "tools", "slots", "slots.py"), "table"], capture_output=True, text=True).stdout)
    # The 0.4.8 test copy is not in the slot table; beta048/s1beta.py --test runs this file against it.
    root = table[slot]["root"] if slot in table else os.path.join(ROOT, "_MPTest" + slot[-1], "Schedule I")
    return os.path.join(root, "MelonLoader", "Latest.log")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--slot", default=os.environ.get("S1_SLOT", "mptest"))
    ap.add_argument("--expect", default="")
    ap.add_argument("--car", default="shitbox")
    ap.add_argument("--shot", default="")
    a = ap.parse_args()
    import s1 as bridge
    game = bridge.Game(a.slot)

    def log():
        with open(log_of(a.slot), encoding="utf-8", errors="replace") as f:
            return f.read()

    def wait(pattern, start, seconds):
        until = time.time() + seconds
        while time.time() < until:
            m = re.search(pattern, log()[start:])
            if m:
                return m
            time.sleep(0.25)
        return None

    world = log().rfind("[Core] world loaded.")
    m = wait(r"\[Marco\] (?:repaint choice '(.*?)' replaced by '(.*?)'\.|Marco has no .*)", max(world, 0), 20)
    if not check(bool(m) and m.group(2) is not None, "Marco's repaint choice is found", m.group(0) if m else "no line in the log"):
        return 1
    if a.expect:
        check(m.group(1) == a.expect, "the game shows the expected language", "'%s'" % m.group(1))
    choice = m.group(2)

    game.call("set_time", {"time": "1200"})
    game.call("teleport", {"x": 5, "y": 1.2, "z": -8.5, "yaw": 180})
    game.run("spawnvehicle " + a.car)
    # Marco greys the choice out until his detector has seen the car, and he looks only when the talk starts.
    time.sleep(6)
    opened = None
    for x, z in ((8.3, -10.3), (7.6, -9.4), (9.4, -10.4), (7.4, -10.6), (6.8, -8.8)):
        game.call("teleport", {"x": x, "y": 1.2, "z": z, "yaw": 0})
        time.sleep(1)
        # The talk point hangs on his spine, too deep for the path to name him; the nearest one is his, and the menu proves it.
        opened = game.call("interact", {"query": "Spine2/Dialogue Interaction"})
        if opened.get("ok"):
            break
    if not check(bool(opened and opened.get("ok")), "Marco can be talked to", json.dumps(opened.get("result") or opened.get("error"))[:300]):
        return 1
    # ui_find goes by the path; the text stands in the label.
    mine, seen = None, []
    for _ in range(14):
        time.sleep(0.7)
        seen = (game.call("ui_find", {"query": "DialogueChoice"}).get("result") or {}).get("elements") or []
        mine = next((i for i, e in enumerate(seen) if choice in e.get("label", "")), None)
        if mine is not None:
            break
        game.call("dialogue_continue")
    if a.shot:
        out = subprocess.run([sys.executable, S1, "--slot", a.slot, "shot"], capture_output=True, text=True, encoding="utf-8", errors="replace").stdout
        p = re.search(r'([A-Z]:[^"\n]*\.png)', out)
        if p:
            import shutil
            shutil.copy(p.group(1).replace("\\\\", "\\"), a.shot)
    start = len(log())
    check(mine is not None, "'%s' is among his answers" % choice, json.dumps(seen, ensure_ascii=False)[:300])
    clicked = game.call("ui_click", {"query": "DialogueChoice", "index": mine}) if mine is not None else {"error": "no such answer"}
    check(bool(clicked.get("ok")), "the answer takes a click", json.dumps(clicked.get("result") or clicked.get("error"), ensure_ascii=False)[:200])
    m = wait(r"\[Menu\] open: garage 'marco'[^\n]*", start, 8)
    check(bool(m), "his answer opens the bodyshop", m.group(0)[:160] if m else log()[start:][-400:])
    print("%d check(s) failed" % fails)
    return 1 if fails else 0


if __name__ == "__main__":
    sys.exit(main())
