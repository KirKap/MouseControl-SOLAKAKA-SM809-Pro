"""Check the SM809 Pro feature inventory. No vendor JavaScript or driver is executed.

Run with --live to compare public release files, or --cache for the local research
snapshot. Without either flag this checks the reviewed data against native sources.
"""
from pathlib import Path
from urllib.request import Request, urlopen
from concurrent.futures import ThreadPoolExecutor
import argparse
import hashlib
import json
import re

root = Path(__file__).resolve().parents[1]
baseline = json.loads(Path(__file__).with_name("VendorBaseline.json").read_text("utf8"))


def require(ok, description):
    if not ok:
        raise ValueError(description)


def check_native():
    catalog = (root / "native/Catalog.cs").read_text("utf8")
    triples = {x.replace(" ", "") for x in re.findall(r"new byte\[\] \{ ([0-9, ]+) \}", catalog)}
    keys = set(map(int, re.findall(r'\{ (\d+), "', catalog.split(" Codes =")[0])))
    for variant, actions in baseline["actions"].items():
        missing = set(actions) - triples - {"112,0,0", "48,50,0"}
        require(not missing, variant + " missing button codes " + str(missing))
        print(variant, len(actions), "button codes incl. combo and burst templates")
    for item in baseline["keyboard"]:
        mask, key = map(int, item.split(","))
        require((key in keys and mask == 0) or
                (key == 0 and mask in [1 << i for i in range(8)]), "Missing key " + item)
    protocol = (root / "native/Protocol.cs").read_text("utf8")
    order = re.search(r"int\[\] order = \{ ([0-9, ]+) \}", protocol)
    require(order and list(map(int, order[1].split(","))) == baseline["order"], "Physical button order")
    classic = root / "MouseControl/Driver/SM809pro_Mouse_V2.1.15_1.exe"
    if classic.is_file():
        require(hashlib.sha256(classic.read_bytes()).hexdigest() == baseline["classicSha256"],
                "The Classic installer has changed")
    print(len(baseline["keyboard"]), "Hub keyboard entries and physical order OK")


def compare_asset(entry, live):
    if live:
        with urlopen(Request(entry["url"], headers={"User-Agent": "SM809-Feature-Audit/1"}), timeout=60) as f:
            data = f.read(4 * 1024 * 1024)
    else:
        data = (root / "research" / entry["file"]).read_bytes()
    require(hashlib.sha256(data).hexdigest() == entry["sha256"],
            "Changed file, repeat feature review: " + entry["url"])
    return entry["file"], data.decode("utf8")


def compare_sources(live):
    with ThreadPoolExecutor(4) as pool:
        files = dict(pool.map(lambda x: compare_asset(x, live), baseline["assets"]))
    for letter, label in [("a", "Classic"), ("b", "New Version")]:
        app = next(v for k, v in files.items() if k.startswith(letter + "index-"))
        view = next(v for k, v in files.items() if k.startswith(letter + "DeviceView-"))
        require(sorted(set(re.findall(r"code:\[(\d+,\d+,\d+)\]", view))) == baseline["actions"][label],
                "Action list " + label)
        require('17:{name:"3311"' in app and "continuous firing" in app and
                "min:200" in view and "max:255" in view and "min:0" in view and
                re.search(r"code:\[48,\w+.value.interval,\w+.value.count\]", view),
                "Sensor, DPI or infinite clicks " + label)
        require("sendFeatureReport" in app and "receiveFeatureReport(6)" in app and
                "sendCommand(6" in view, "HID interface " + label)
    d = json.loads(files["audit/sm809.json"])["data"]
    require(d["modelId"] == "19" and d["displayName"] == "SM809 Pro" and
            d["keyLayout"]["physicalOrder"] == baseline["order"], "Wrong Hub model")
    require(d["buttons"][11]["unlockable"] and
            [b["id"] for b in d["buttons"] if not b["allowMacro"]] == [16, 17, 18],
            "Review left click and macro safety rules")
    require(d["configVersion"] == 11 and d["protocolId"] == "yuandaxin-mouse-v1" and
            d["limits"] == {"dpiLevels": 6, "dpiMax": 24000, "dpiMin": 200,
                            "pollingRates": [125, 250, 500, 1000]}, "Sensor limits")
    require(d["featureConfig"]["macros"] == {"actionLimit": 120, "defaultMode": 1, "defaultRepeat": 1,
                                            "delayMax": 4095, "playbackModes": [1, 2, 4], "repeatMax": 255},
            "Macro limits or playback modes")
    require({e["id"]: e["color"] for e in d["lighting"]["effects"]} ==
            {i: i == 15 for i in [0, 1, 2, 3, 4, 5, 6, 7, 15]}, "Lighting modes")
    connection = next(v for k, v in files.items() if k.startswith("audit/new/connection-"))
    commands = set(re.findall(r"`(set\w+|sendMacros|reset)`", connection))
    require(commands == {"setKeys", "setDpiBoth", "setDpiColors", "setPollingRate", "setLod", "setPower",
                         "setSensorAdvanced", "setLighting", "sendMacros", "reset"} and
            "verifiedStatus" in connection, "Review commands and status verification")
    print("Hub model 19, macro limits, lighting and", len(commands), "write operations OK")
    adapter = next(v for k, v in files.items() if k.startswith("audit/new/adapter-"))
    codes = set(re.findall(r'"(\d+,\d+,\d+)":', adapter))
    keys = {code for code in codes if code.startswith("112,0,") or
            code.startswith("112,") and code.endswith(",0")}
    require(sorted(k[4:] for k in keys) == baseline["keyboard"], "Keyboard inventory changed")
    require(sorted(codes - keys) == baseline["actions"]["Hub"], "Hub button inventory changed")
    if live:
        for url, needle in baseline["pages"].items():
            with urlopen(url, timeout=45) as response:
                require(needle in response.read().decode("utf8"), "New release at " + url)
        with urlopen(baseline["catalog"], timeout=45) as response:
            rows = json.load(response)["data"]["devices"]
        current = sorted((d["productId"], d["configVersion"]) for d in rows if d["displayName"] == "SM809 Pro")
        require(current == [(32926, 11), (32927, 11)], "Recheck Hub model and configuration version")
        with urlopen(baseline["desktop"], timeout=45) as response:
            builds = json.load(response)["data"]["list"]
        require(any(b.get("version") == "1.1.5" and b.get("platform") == "win32" for b in builds),
                "New Windows Hub installer")
    print(len(files), "reviewed assets match. Physical HID not tested.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--live", action="store_true")
    modes.add_argument("--cache", action="store_true")
    options = parser.parse_args()
    check_native()
    if options.live or options.cache:
        compare_sources(options.live)
