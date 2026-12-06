"""Export a read-only chart review from current Unity assets and a Git baseline."""
import argparse
import base64
from bisect import bisect_left
import csv
import hashlib
import json
import math
import mimetypes
import os
from pathlib import Path
import re
import shutil
import subprocess

import numpy as np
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


def analyze_pcm(audio):
    rate, hop, frame = 24000, 96, 512
    pcm = np.frombuffer(subprocess.check_output([
        "ffmpeg", "-nostdin", "-v", "error", "-i", str(audio), "-vn",
        "-ac", "1", "-ar", str(rate), "-f", "f32le", "pipe:1"
    ]), dtype="<f4")
    if pcm.size < frame:
        raise ValueError(f"Audio too short for analysis: {audio}")
    bucket = rate // 100
    padded = np.pad(pcm, (0, -len(pcm) % bucket)).reshape(-1, bucket)
    wave = np.rint(np.clip(np.stack([padded.min(1), padded.max(1)], axis=1), -1, 1) * 127)
    windows = np.lib.stride_tricks.sliding_window_view(pcm, frame)[::hop]
    spectrum = np.log1p(np.abs(np.fft.rfft(windows * np.hanning(frame))))
    flux = np.maximum(np.diff(spectrum, axis=0, prepend=spectrum[:1]), 0)
    strength = .65 * flux[:, 1:6].mean(1) + flux[:, 6:65].mean(1)
    threshold = max(.045, float(np.percentile(strength, 75)))
    onsets = [round((i * hop + frame / 2) / rate, 5)
              for i in range(4, len(strength) - 4)
              if strength[i] >= threshold and i == i - 4 + int(np.argmax(strength[i-4:i+5]))]
    return {"duration": len(pcm) / rate, "waveHz": rate / bucket,
            "wave": wave.astype(int).ravel().tolist(), "onsets": onsets,
            "resolutionMs": hop / rate * 1000}


def editor_markers(report, audio_hash, chart_hash):
    if report["sourceFileSha256"] != audio_hash or report["chartAssetSha256"] != chart_hash:
        raise ValueError(f"Unity report does not match the audio/chart: {report['songId']}")
    events = []
    for item in report["originalEvents"]:
        events.append({"t": item["seconds"], "type": "notes",
                       "label": f"#{item['id']} {item['kind']} {item['endpoint']}",
                       "onset": item["onsetSeconds"] if item["matched"] else None})
    for item in report["releaseEvidence"]:
        kind = item["patternId"].split("|", 1)[0]
        lane = {"laser": "laser", "burst": "bomb"}.get(kind, "barrage")
        events.append({"t": item["seconds"], "type": lane, "label": item["status"],
                       "onset": item["onsetSeconds"] if item["matched"] else None})
    return {"events": events, "resolutionMs": 1000 * report["analysis"]["hopSamples"] /
            report["analysis"]["sampleRate"]}


def analysis_markers(chart, onsets):
    events = []

    def add(t, kind, label):
        index = bisect_left(onsets, t)
        nearest = min(onsets[max(0, index - 1):index + 1], key=lambda hit: abs(hit - t), default=None)
        events.append({"t": t, "type": kind, "label": label,
                       "onset": nearest if nearest is not None and abs(t - nearest) <= .15 else None})

    for note in chart["notes"]:
        add(note["t"], "notes", f"#{note['id']} {('좌클릭', '우클릭', '휠 시작')[note['kind']]}")
        if note["kind"] == 2:
            add(note["end"], "notes", f"#{note['id']} 휠 종료")
    for attack in chart["attacks"]:
        if attack["kind"] == "music_fan":
            for index, wave in enumerate(attack["waves"], 1):
                add(wave["t"], "barrage", f"탄막 {index}/{len(attack['waves'])}")
        elif attack["kind"] == "burst":
            for index, t in enumerate(attack["rings"]):
                add(t, "bomb", "폭탄 후속 대열" if index else "폭탄 폭발")
        elif attack["kind"] == "laser":
            add(attack["t"], "laser", "레이저 점등")
    return sorted(events, key=lambda event: event["t"])


def write_second_review(output, songs):
    lanes = ("notes", "barrage", "bomb", "laser")
    versions = ("before", "after")
    with (output / "second-by-second.csv").open("w", encoding="utf-8-sig", newline="") as file:
        rows = csv.writer(file)
        rows.writerow(["곡", "시작 초", "끝 초", "원곡 피크", "검출 강세 시각",
                       *[f"{version} {lane}" for version in versions for lane in lanes],
                       "후보 확인 표시 수", "후보 공격 스케줄 출처", "독립 화면 미재현 패턴"])
        for song in songs:
            pcm = song["pcm"]
            duration = pcm["duration"]
            events = {}
            for version in versions:
                chart = song[version]
                for item in chart.get("unity", {}).get("events", chart["syncEvents"]):
                    if 0 <= item["t"] < duration:
                        key = (int(item["t"]), version, item["type"])
                        events.setdefault(key, []).append(item)
            for start in range(math.ceil(duration)):
                end = min(start + 1, duration)
                low, high = [bisect_left(pcm["onsets"], t) for t in (start, end)]
                left = round(start * pcm["waveHz"]) * 2
                right = math.ceil(end * pcm["waveHz"]) * 2
                fields = []
                flagged = 0
                for version in versions:
                    for lane in lanes:
                        entries = []
                        for item in events.get((start, version, lane), []):
                            delta = None if item["onset"] is None else (item["t"] - item["onset"]) * 1000
                            if version == "after" and (delta is None or abs(delta) > 40):
                                flagged += 1
                            annotation = "강세 후보 없음" if delta is None else f"{delta:+.1f}ms"
                            entries.append(f"{item['t']:.3f} {item['label']} ({annotation})")
                        fields.append(" | ".join(entries))
                rows.writerow([song["title"], start, f"{end:.3f}",
                               f"{max(map(abs, pcm['wave'][left:right]), default=0) / 127:.3f}",
                               " ".join(f"{onset:.3f}" for onset in pcm["onsets"][low:high]),
                               *fields, flagged, "Unity 내보내기" if song["after"].get("unity") else "독립 모델",
                               ", ".join(song["after"]["omitted"])])


def export(output, baseline, unity_report=None, portable=False, single_html=False, all_in_one=False):
    output.mkdir(parents=True, exist_ok=True)
    reports = {}
    if unity_report is not None:
        for path in unity_report.rglob("*.inspection.json"):
            report = json.loads(path.read_text(encoding="utf-8-sig"))
            reports[(report["songId"], report["chartAssetSha256"])] = report
        if not reports:
            raise ValueError(f"No Unity inspection reports under {unity_report}")
    audio_by_guid = {guid(p): p.with_suffix("") for p in (ROOT / "Assets/Song").glob("*.meta")
                     if p.with_suffix("").suffix.lower() in {".mp3", ".wav", ".ogg"}}
    catalog = (ROOT / "Assets/Resources/SongSelectChartCatalog.asset").read_text()
    wanted = set(re.findall(r"guid: (\w+)", catalog))
    paths = [p for p in CHARTS.glob("*.asset") if guid(p.with_suffix(".asset.meta")) in wanted]
    tutorial = CHARTS / "TUTORIAL_MOUSE.asset"
    if tutorial not in paths:
        paths.append(tutorial)

    songs = []
    originals = {}
    for path in paths:
        current = read_asset(path.read_text(encoding="utf-8-sig"))
        if path != tutorial and current["data"]["difficulty"] != "MOUSE":
            continue
        original = read_asset(git_text(baseline, path))
        audio = audio_by_guid[current["song"]["guid"]]
        chart = current["data"]
        originals[chart["songId"]] = audio
        audio_hash = hashlib.sha256(audio.read_bytes()).hexdigest()
        chart_hash = hashlib.sha256(path.read_bytes()).hexdigest()
        before, after = timeline(original), timeline(current)
        pcm = analyze_pcm(audio)
        for chart_version in (before, after):
            chart_version["syncEvents"] = analysis_markers(chart_version, pcm["onsets"])
        report = reports.get((chart["songId"], chart_hash))
        if report:
            after["unity"] = editor_markers(report, audio_hash, chart_hash)
        elif unity_report is not None and any(key[0] == chart["songId"] for key in reports):
            raise ValueError(f"Stale Unity inspection report for {chart['songId']}")
        audio_link = os.path.relpath(audio, output)
        if portable:
            audio_link = f"audio/{chart['songId']}{audio.suffix.lower()}"
            target = output / audio_link
            target.parent.mkdir(exist_ok=True)
            shutil.copyfile(audio, target)
        songs.append({
            "id": chart["songId"], "level": chart["level"], "title": current["displayTitle"],
            "audio": audio_link, "audioSha256": audio_hash,
            "pcm": pcm,
            "scene": read_scene("Tutorial" if path == tutorial else "Mouse"),
            "before": before, "after": after,
        })
    songs.sort(key=lambda song: (song["level"], song["title"]))
    write_second_review(output, songs)
    here = Path(__file__).resolve().parent
    html = (here / "first_sight_review.html").read_text()
    if portable or single_html or all_in_one:
        for value in ("analysis", "after"):
            html = html.replace(f'<option value="{value}">', f'<option value="{value}" selected>')
    if all_in_one:
        html = html.replace('<option value="12" selected>', '<option value="12">')
        html = html.replace('<option value="1">1초', '<option value="1" selected>1초')
    if single_html or all_in_one:
        groups = [(f"{song['id']}.html", [song]) for song in songs] if single_html else [("index.html", songs)]
        prefix, suffix = html.split('<script src="charts.js"></script>', 1)
        for name, group in groups:
            with (output / name).open("w", encoding="utf-8") as standalone:
                standalone.write(prefix + "<script>const charts = [\n")
                for idx, song in enumerate(group):
                    audio = originals[song["id"]]
                    mime = mimetypes.guess_type(audio.name)[0] or "application/octet-stream"
                    encoded = base64.b64encode(audio.read_bytes()).decode("ascii")
                    if idx:
                        standalone.write(",\n")
                    entry = {**song, "audio": f"data:{mime};base64,{encoded}"}
                    standalone.write(json.dumps(entry, ensure_ascii=False).replace("<", "\\u003c"))
                standalone.write("\n];</script>" + suffix)
        print(f"Exported {len(songs)} tracks in {len(groups)} self-contained HTML file(s) to {output}")
        return
    (output / "index.html").write_text(html)
    (output / "charts.js").write_text("const charts = " + json.dumps(songs, ensure_ascii=False) + ";\n")
    print(f"Exported {len(songs)} tracks against {baseline} to {output}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--baseline", default="origin/main")
    parser.add_argument("--unity-report", type=Path, help="Folder of matching Unity *.inspection.json reports")
    delivery = parser.add_mutually_exclusive_group()
    delivery.add_argument("--portable", action="store_true", help="Copy original audio files alongside the HTML")
    delivery.add_argument("--single-html", action="store_true", help="Embed the chart and original audio in one HTML per song")
    delivery.add_argument("--all-in-one", action="store_true", help="Embed all charts and original audio in a single HTML")
    args = parser.parse_args()
    export(args.output.resolve(), args.baseline, args.unity_report, args.portable,
           args.single_html, args.all_in_one)
