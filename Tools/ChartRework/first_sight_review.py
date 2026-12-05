"""Export a read-only chart review from current Unity assets and a Git baseline."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess

import yaml

from bootbeat_tempo import beat_to_seconds

ROOT = Path(__file__).resolve().parents[2]
CHARTS = ROOT / "Assets/MouseMode/ChartSystem/Charts"


def git_text(revision, path):
    return subprocess.check_output(
        ["git", "show", f"{revision}:{path.relative_to(ROOT).as_posix()}"],
        cwd=ROOT, text=True,
    )


def read_asset(text):
    return yaml.safe_load(text.split("MonoBehaviour:\n", 1)[1])


def guid(path):
    return re.search(r"^guid: (\w+)", path.read_text(), re.MULTILINE)[1]


def read_scene(name):
    # Read the actual serialized player fields, rather than obsolete chart approachSeconds.
    source = (ROOT / f"Assets/Scene/{name}.unity").read_text()
    return {key: float(re.search(rf"^  {key}: (\S+)", source, re.MULTILINE)[1])
            for key in ("noteSize", "noteVisualScale", "approachTravelSeconds", "approachStartScale")}


def timeline(asset):
    chart = asset["data"]
    notes = [
        {
            "id": n["id"],
            "kind": n["kind"],
            "t": beat_to_seconds(chart, n["beat"]),
            "end": beat_to_seconds(chart, n["endBeat"] if n["kind"] == 2 else n["beat"]),
            "p": n["position"],
            "path": n["path"] or [],
        }
        for n in chart["notes"]
    ]
    attacks, omitted = [], set()
    for attack in chart["attacks"]:
        kind, *fields = attack["patternId"].split("|")
        if kind not in {"music_fan", "laser", "burst"}:
            omitted.add(kind)
            continue
        parameters = dict(field.split("=", 1) for field in fields)
        shifts = parameters.pop("wavesync", None)
        values = {k: float(v) for k, v in parameters.items()}
        beat = attack["beat"]
        to_time = lambda offset: beat_to_seconds(chart, beat + offset)
        event = {"kind": kind, "t": to_time(0), "p": values,
                 "warn": max(0.0, min(to_time(-values.get("warning", 1.5)), to_time(0) - .65)),
                 "end": to_time(values.get("duration", 1.75))}
        if values.get("focusuntil", 0) > max(0, values.get("focusfrom", 0)):
            event["focus"] = [to_time(values.get("focusfrom", 0)), to_time(values["focusuntil"])]
        if kind == "music_fan":
            previous = 0.0
            release_beats = [previous]
            for index in range(1, int(values.get("pulses", 3))):
                previous = min(32.0, max(previous + .125, values.get(f"p{index}", previous + 1)))
                release_beats.append(previous)
            if shifts is not None:
                offsets = [float(value) for value in shifts.split(",")]
                if len(offsets) != len(release_beats):
                    omitted.add(f"{kind} (unmatched wavesync)")
                    continue
                release_beats = [at + shift for at, shift in zip(release_beats, offsets)]
            event["waves"] = [{"t": to_time(at), "beat": at} for at in release_beats]
        if kind == "burst":
            event["rings"] = [to_time(index * .5) for index in range(int(values.get("rings", 1)))]
        attacks.append(event)
    return {"notes": notes, "attacks": attacks, "omitted": sorted(omitted),
            "tempo": [[change["beat"], beat_to_seconds(chart, change["beat"]), change["bpm"]]
                      for change in [{"beat": 0, "bpm": chart["bpm"]}, *(chart["tempoChanges"] or [])]]}


def export(output, baseline):
    output.mkdir(parents=True, exist_ok=True)
    audio_by_guid = {guid(p): p.with_suffix("") for p in (ROOT / "Assets/Song").glob("*.meta")
                     if p.with_suffix("").suffix.lower() in {".mp3", ".wav", ".ogg"}}
    catalog = (ROOT / "Assets/Resources/SongSelectChartCatalog.asset").read_text()
    wanted = set(re.findall(r"guid: (\w+)", catalog))
    paths = [p for p in CHARTS.glob("*.asset") if guid(p.with_suffix(".asset.meta")) in wanted]
    tutorial = CHARTS / "TUTORIAL_MOUSE.asset"
    if tutorial not in paths:
        paths.append(tutorial)

    songs = []
    for path in paths:
        current = read_asset(path.read_text(encoding="utf-8-sig"))
        if path != tutorial and current["data"]["difficulty"] != "MOUSE":
            continue
        original = read_asset(git_text(baseline, path))
        audio = audio_by_guid[current["song"]["guid"]]
        chart = current["data"]
        songs.append({
            "id": chart["songId"], "level": chart["level"], "title": current["displayTitle"],
            "audio": os.path.relpath(audio, output), "audioSha256": hashlib.sha256(audio.read_bytes()).hexdigest(),
            "scene": read_scene("Tutorial" if path == tutorial else "Mouse"),
            "before": timeline(original), "after": timeline(current),
        })
    songs.sort(key=lambda song: (song["level"], song["title"]))
    here = Path(__file__).resolve().parent
    (output / "index.html").write_text((here / "first_sight_review.html").read_text())
    (output / "charts.js").write_text("const charts = " + json.dumps(songs, ensure_ascii=False) + ";\n")
    print(f"Exported {len(songs)} tracks against {baseline} to {output}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--baseline", default="origin/main")
    args = parser.parse_args()
    export(args.output.resolve(), args.baseline)
