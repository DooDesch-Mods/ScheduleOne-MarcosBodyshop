"""
Films the workshop effects, the menu, the show ride, the ride heights and the hydraulics of a running test slot.

    python clips.py --slot mptest --out <folder> [--only paint,engine,...]

Start the slot with session.ps1 -Full and Debug builds of this mod and Chassis. Each clip is a film.py take: <name>.mp4
with the game's sound, plus a contact sheet <name>.png. Exit code 1 when a take failed.
"""
import argparse
import importlib.util
import os
import re
import subprocess
import sys
import time

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
TOOLS = os.path.join(ROOT, "Workspace", "tools")
S1 = os.path.join(TOOLS, "bridge", "s1.py")
YARD = (11.7, 1.3, -18.0, 240)
PAINT = "factory_red"


def s1(*args):
    p = subprocess.run([sys.executable, "-I", S1, "--slot", SLOT, *map(str, args)],
                       capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=120)
    return p.stdout + p.stderr


def run(cmd):
    return s1("run", cmd)


def film(name, seconds, *at):
    cmd = ["film.py", "--slot", SLOT, "--out", OUT, "--name", name, "--seconds", str(seconds)]
    for second, command in at:
        cmd += ["--at", str(second), command]
    # In this process, so that beta048/s1beta.py --test can point S1 at the slot it knows.
    spec = importlib.util.spec_from_file_location("film", os.path.join(TOOLS, "film", "film.py"))
    tool = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(tool)
    tool.S1 = S1
    was, sys.argv = sys.argv, cmd
    try:
        return tool.main() == 0
    finally:
        sys.argv = was


def hall(car, door=""):
    s1("time", "1200")
    run("bodyshop key back")
    run("chassis car remove")
    time.sleep(0.6)
    s1("tp", "5", "1.2", "-8.5", "--yaw", "180")
    run(("bodyshop hall " + door).strip())
    run("spawnvehicle " + car)
    time.sleep(2)
    s1("tp", 3, 1.2, -18)
    run("bodyshop cash 200000")
    run("bodyshop open")
    time.sleep(4)


def goto(category, entry, group=""):
    """Opens the entry in the page the way its own code does, so the list and the camera are where a player has them."""
    s1("eval", "marcosbodyshop", "(function(){stack=[stack[0]];function to(id){var l=level();for(var i=0;i<l.rows.length;i++)"
       "if(l.rows[i].id===id)l.pick=i;}to('%s');render();enter();%sto('%s');changed();return picked().id;})()"
       % (category, "to('g:%s');enter();" % group if group else "", entry))


def purchase(name, category, entry, group="", seconds=5.5):
    goto(category, entry, group)
    time.sleep(2.5)
    return film(name, seconds, (0.8, "bodyshop key enter"))


def shop(which):
    todo = {
        "menu": lambda: film("menu", 9, *[(0.5 + i * 0.7, "bodyshop key " + k) for i, k in enumerate(("down", "down", "down", "enter", "down", "down", "back", "down", "down", "down", "enter"))]),
        "paint": lambda: purchase("paint", "paint", PAINT, "Factory"),
        "engine": lambda: purchase("engine", "engine", "engine_1"),
        "tyres": lambda: purchase("tyres", "tyres", "bodyshop_tyres_grip"),
        "xenon": lambda: purchase("xenon", "looks", "xenon_blue", "Xenon Headlights"),
        "nitro": lambda: purchase("nitro", "booster", "bodyshop_nitro"),
        "donkbuy": lambda: purchase("donkbuy", "stance", "bodyshop_stance_donk"),
        "showride": lambda: film("showride", 9.5, (0.3, "bodyshop key back"), (0.6, "bodyshop key back"), (0.9, "bodyshop key back")),
    }
    return [todo[n]() for n in todo if n in which]


def still(name, car, parts, commands, seconds, eye):
    """The car in the yard, filmed by a fixed camera while the hydraulics work."""
    run("bodyshop key back")
    run("chassis car remove")
    time.sleep(1)
    run("chassis car put %s %s %s %s %s" % ((car,) + YARD))
    time.sleep(3)
    for p in parts:
        run("chassis tune part " + p)
    time.sleep(3)
    s1("tp", 5.5, 1.2, -17)
    run("bodyshop hydro puppet")
    s1("time", "1200")
    s1("cam", "set", "--sight", "off", "--hud", "hide", "--fov", "45", "--eye", *eye, "--target", 11.7, 1.0, -18.0)
    ok = film(name, seconds, *commands)
    s1("cam", "release")
    return ok


DANCE = ((0.6, "bodyshop hydro hop"), (2.2, "bodyshop hydro front 0.7"), (3.4, "bodyshop hydro rear 0.7"), (4.6, "bodyshop hydro left 0.7"), (5.8, "bodyshop hydro right 0.7"), (7.2, "bodyshop hydro hop"))


def main():
    global SLOT, OUT
    ap = argparse.ArgumentParser()
    ap.add_argument("--slot", default=os.environ.get("S1_SLOT", "mptest"))
    ap.add_argument("--out", default=os.environ.get("CLIPS_OUT"), required="CLIPS_OUT" not in os.environ)
    ap.add_argument("--only", default=os.environ.get("CLIPS_ONLY", "paint,engine,tyres,xenon,nitro,menu,showride,yard,dance,donk,monster"))
    a = ap.parse_args()
    SLOT, OUT = a.slot, a.out
    which = a.only.split(",")
    run("setweather clear")
    done = []
    if set(which) & {"paint", "engine", "tyres", "xenon", "nitro", "menu", "donkbuy", "showride"}:
        hall("cheetah")
        done += shop(which)
        time.sleep(3)
    if "yard" in which:
        hall("veeper", "2.9")
        done.append(purchase("yard", "stance", "bodyshop_stance_monster", "", 7))
        time.sleep(2)
        done.append(film("yard-showride", 11, (0.5, "bodyshop key back"), (1.0, "bodyshop key back")))
        time.sleep(3)
    if "dance" in which:
        done.append(still("dance", "cheetah", ["bodyshop_stance_slammed", "bodyshop_hydraulics_3"], DANCE, 10, (8.0, 1.0, -23.4)))
    if "donk" in which:
        done.append(still("donk", "cheetah", ["bodyshop_stance_donk", "bodyshop_hydraulics_2"], DANCE[:3], 6, (8.0, 1.0, -23.4)))
    if "monster" in which:
        done.append(still("monster", "veeper", ["bodyshop_stance_monster", "bodyshop_hydraulics_3"], DANCE[:3], 6, (7.6, 1.2, -24.4)))
    run("chassis car remove")
    sys.exit(0 if all(done) else 1)


if __name__ == "__main__":
    main()
