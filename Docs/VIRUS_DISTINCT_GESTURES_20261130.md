# 2026-11-30: distinct virus attack gestures

Reference research: Boghog's Bullet Hell Shmup 101 (static patterns and spatial control); Just Shapes & Beats creator interview at Game Developer (teach a hazard safely, then iterate on it to music); screenshots of Touhou spiral/radial patterns and official JS&B. No copied assets, graze remains removed. The lower-level cues introduce familiar trajectories before the advanced ones. Four actual trajectory generators added (rotating fan, continuous curved ribbon, staggered echo, rotating radial crown). 40 selected cue variants were authored using existing attack positions, local tempo and difficulty. Existing note times, types, wheel paths, tempo map, special and gate attacks are retained. Choreographed trajectories now preserve normalized horizontal geometry at non-2:1 aspect ratios.

Analytical normal-projectile route audit (900x450, 27px conservative radius, 40px per 0.1 sec):
- BOOTBEAT_MOUSE_LV6: 4 changed cues; 217 normal pellets; peak visible 20; minimum 13/21 free slots; continuous path passes.
- RhythmGameTheme_MOUSE: 5 changed cues; 147 normal pellets; peak visible 20; minimum 13/21 free slots; continuous path passes.
- popn_dash: 8 changed cues; 229 normal pellets; peak visible 23; minimum 13/21 free slots; continuous path passes.
- ArcadeGroove_MOUSE: 7 changed cues; 275 normal pellets; peak visible 29; minimum 12/21 free slots; continuous path passes.
- FullBandHit_MOUSE: 8 changed cues; 352 normal pellets; peak visible 35; minimum 12/21 free slots; continuous path passes.
- MabatakiNoSenritsu_MOUSE: 8 changed cues; 334 normal pellets; peak visible 34; minimum 12/21 free slots; continuous path passes.

This numerical simulation is not a Unity playthrough; specials/legacy gates, music listening and actual input/visual clarity remain unverified. The original audio was not auditioned, so no claim that the rhythm notes were musically reauthored.
