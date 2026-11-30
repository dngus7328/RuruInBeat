# Wheel and barrage pass

All 74 live song wheel paths authored as longer curved paths, keeping heads and tap records. Selected release extensions use available time before the next note (minimum 0.33s for changed ends) and quarter-beat offsets from old releases. These are candidate timing changes, not audio-verified recharting. Real wheel input coverage markers and stronger sustained input ratio in Mouse scene, tutorial's serialized settings retained. Fixed Pino movement clamping for its actual pivot. Three additional deterministic attack geometries: interleaved spiral arms, opening petals, two-speed ribbon/fan. Applied to selected attack cues only. No graze, no image asset change.

- BOOTBEAT_MOUSE_LV6: 7 paths; 7 extended tails; average 1.1s → 1.5s; longest 1.67s; 0 new barrage cues.
- RhythmGameTheme_MOUSE: 11 paths; 3 extended tails; average 1.28s → 1.39s; longest 2.53s; 1 new barrage cues.
- popn_dash: 11 paths; 10 extended tails; average 1.34s → 1.76s; longest 2.77s; 2 new barrage cues.
- ArcadeGroove_MOUSE: 14 paths; 3 extended tails; average 1.37s → 1.41s; longest 2.57s; 2 new barrage cues.
- FullBandHit_MOUSE: 17 paths; 2 extended tails; average 0.85s → 0.87s; longest 1.28s; 4 new barrage cues.
- MabatakiNoSenritsu_MOUSE: 14 paths; 5 extended tails; average 1.27s → 1.36s; longest 2.14s; 5 new barrage cues.

Verified exact tap record preservation in all charts; changed tail spacing checked. New barrage collision route, Unity compilation/play, actual audio fit and visual overlap require validation. No claim of human play testing.

Second pass: optimize paths against sampled visible tap-head overlap using 1792.54x859.26 scene note area, 133.4px note diameter, 2.2s lead, 0.13s GOOD window. A few longer higher-level wheels overlap independently timed clicks; tail spacing and other wheel overlap checked. The earlier duration table is superseded by:
- BOOTBEAT_MOUSE_LV6: 5 longer control paths, 0 mixed click/wheel phrases, average 1.24s, max 1.67s, sampled wheel/tap overlap pairs 0 → 0.
- RhythmGameTheme_MOUSE: 11 longer control paths, 0 mixed click/wheel phrases, average 1.39s, max 2.53s, sampled wheel/tap overlap pairs 0 → 0.
- popn_dash: 10 longer control paths, 2 mixed click/wheel phrases, average 2.01s, max 3.52s, sampled wheel/tap overlap pairs 0 → 0.
- ArcadeGroove_MOUSE: 10 longer control paths, 2 mixed click/wheel phrases, average 1.63s, max 2.78s, sampled wheel/tap overlap pairs 0 → 0.
- FullBandHit_MOUSE: 8 longer control paths, 1 mixed click/wheel phrases, average 0.96s, max 2.61s, sampled wheel/tap overlap pairs 0 → 0.
- MabatakiNoSenritsu_MOUSE: 9 longer control paths, 2 mixed click/wheel phrases, average 1.49s, max 3.01s, sampled wheel/tap overlap pairs 0 → 0.
This is a sampled head-body geometry check, not full visual, timing, audio, or play validation.
