# Frameless gameplay and UI Inspector editing

- Mouse and Tutorial scenes: GameDeviceFrame Image disabled, original sprite remains assigned. Old TopHUD is inactive. Background extends to the canvas without moving the chart, bullet, or Pino movement rectangles.
- HUD_Readouts is authored in both scenes. Jacket, title, Combo/Score labels and values, gauge frame/track/fill/individual divisions are real Hierarchy objects with editable RectTransform, Image and TMP components.
- Gauge colors are serialized on MouseModeBulletDirector; the fill is live. Song and score data are live. Temporary graze feedback remains.
- Tools > Lulu In Beat > UI 편집 프리팹 > 전체 화면 편집 준비 / 갱신: captures TitleScene, SongSelectScene, Tutorial, Mouse (including inactive result/pause), StoryScene and Loading into Assets/Resources/RuruUILayouts. Edit the corresponding prefab in Edit mode. Existing matching layout edits are retained; deliberately removed old HUD elements are omitted.
- Procedurally spawned notes, bullets and judgement effects are not thousands of permanent scene objects. Edit their source settings on MouseModeChartPlayer, MouseModeBulletDirector, MouseRhythmPresentationUI, MouseCountdownPresentationUI, PinoMouseCursorUI and MouseBootSequenceUI. Dynamic text and selected sprites are supplied by the game, story/chart assets, not frozen by a capture.
- Unity compile, import and gameplay validation still required.
