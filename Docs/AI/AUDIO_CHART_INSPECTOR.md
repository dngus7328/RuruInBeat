# 음원·채보 정밀 분석기 — 사용법 및 AI 전용 프롬프트 (2026-12-02)

## 사용자 사용법
Unity 2022.3.62f3, GitHub Desktop Pull origin 후 Play Mode를 종료한 상태에서 **Tools → Ruru In Beat → 음원·채보 정밀 분석기**를 연다. 씬이나 Hierarchy에 컴포넌트를 추가할 필요 없다.
- 전곡 자료를 AI에 제공할 목적이면 **전곡 AI 보고서 생성** → **보고서 폴더 열기** → 열린 날짜별 폴더를 ZIP으로 압축하여 대화에 첨부한다. manifest.json이 COMPLETE_STATIC이고 expected=completed인지 먼저 확인한다. 취소/오류가 있으면 PARTIAL_OR_ERROR로 표기되며 errors를 확인한다. 일반곡은 실제 선곡 카탈로그에서 동적으로 검색하며 6곡으로 제한하지 않는다.
- 개별 확인은 일반 수록곡 선택 → 선택곡 PCM 분석. 원본 파형, 32개 로그 주파수 대역 스펙트럼, 온셋, 관측/추정 박자선, 기존 L/R/W와 탄막을 초 단위로 비교한다. 타임라인 클릭 또는 재생 위치 슬라이더로 이동한다. 노트 줄 근처 클릭은 최근접 판정 시각/온셋 오차를 표시한다.
- 게임 타격음을 켜고 재생하면 실제 PERFECT/휠 타격음이 판정 시점에 합성된다. 휠 중간음은 반 박자 연습용이며 실제 휠 입력 이력이 아니다. 구간 반복 시작/끝을 설정하거나 현재 위치부터 4초를 선택하고 재생한다. 0.5배는 PCM 샘플레이트를 낮추므로 음높이도 내려간다. 구간 또는 옵션을 바꾸면 재생을 다시 누른다. 청취 시 다른 Unity 오디오 미리듣기 창은 정지한다(공용 AudioUtil API).
- 기존 재제작 후보 파일이 있으면 GUID/곡 ID/차트·음원·씬 해시가 모두 일치할 때만 후보를 비교 표시하고 후보 청취 체크로 듣는다. STALE_OR_MISMATCHED이면 원본만 분석하며 낡은 후보를 적용하지 않는다.
- 실제 수정은 기존 채보 편집기 열기로 이동하여 사용자 승인 범위에서 수행한다. 분석기에는 차트 적용 기능이 없다. 수정 후 PCM 분석을 다시 실행하고 새 보고서를 추출한다.
- 원본 음원의 Import Settings는 변경하지 않는다. 분석/청취용 임시 PCM 복사와 WAV는 정상 종료 시 삭제한다. 강제 종료로 잔존하면 Unity 종료 후 Assets/__RuruInspectorPCM_* 또는 __RuruAudioAnalysisTemp_* 및 Assets/Editor/RuruPreviewCache의 임시 파일만 확인하여 제거한다.

## 보고서 규격
Reports/AudioChartInspector/<날짜별 폴더>/ 아래 manifest.json 및 곡별 <GUID>.inspection.json, <GUID>.spectrum.csv. 로컬 자료이며 Git 추적 대상 아님.
- inspection.json: 음원 경로/해시, 원본 차트 JSON과 해시, 씬 해시, BPM 후보/상관도, 기준 BPM, 박자 관측률, PCM 온셋(초/강도/대역별 가중 flux 비중/RMS), 추정 구간, 기존/후보의 모든 노트 위치/휠 경로/공격 및 판정 이벤트. deltaMs=노트 시각−최근접 검출 온셋 시각, 양수는 노트가 늦음. ±150ms 안 검출점 없으면 matched=false(나머지 필드는 미측정). 25/50ms 집계는 음향 근접도일 뿐 게임 판정 범위가 아님.
- spectrum.csv: 45Hz~min(11kHz, Nyquist), 32개 로그 대역 경계는 JSON spectrumEdgesHz 참조. seconds는 셀 시작(4-hop 간격, 24kHz에서 약 21.33ms), wave_min/max는 모노 PCM의 범위(0 포함), rms_peak/novelty_peak는 해당 셀의 분석 프레임 최대값, db_0~31은 Hann STFT에서 해당 대역의 최대 단일 bin 진폭 dB(바닥 -100dB). 1024 FFT의 주파수 분해능 이하인 저역 밴드는 빈 bin일 수 있다. 음원 원본이나 악기 분리 결과가 아니다.
- 탄막 MODELED_20MS는 기존 에디터의 실제 런타임 패턴 기반 20ms 근사 발사/위험/이탈 범위이며 안전 경로 합격 인증이 아니다. 유도탄·미지원·미해결 공격은 UNMODELED, 씬 분석 실패는 GEOMETRY_BLOCKED. markerSeconds를 실제 피격 시각으로 해석 금지.
- 원본/후보별 클릭 구성, 연속 동일 클릭, 1초 최대 판정 수, 최단 이벤트 간격 및 온셋 근접 분포를 제공한다. 휠 시작/끝만 판정 이벤트 집계에 포함하며 실제 유지 입력은 별도 검수.
- 원본은 분석 시점의 실제 로컬 에셋이다. 저장소와 일치하지 않을 수 있으므로 해시 및 파일 상태 확인 필수.

## AI에게 그대로 전달할 프롬프트
> 《루루 인 비트》의 AGENTS.md, 최신 제작 인덱스/변경표, CHART_BULLET_DESIGN.md, LEVEL_DESIGN_BALANCE.md, SONG_CHART_PRODUCTION_TEMPLATE.md, QA_ACCEPTANCE.md 및 AUDIO_CHART_INSPECTOR.md를 실제로 읽고 첨부한 음원·채보 정밀 분석 보고서를 분석해.
>
> manifest의 완료 상태, 곡별 GUID/음원·차트·씬 해시와 현재 GitHub 차트의 일치 여부를 확인해. 불일치·누락은 구분하고 임의 합격 처리하지 마. JSON과 스펙트럼 CSV를 코드로 전곡 분석하되 전체 원시 데이터를 대화에 복붙하지 말고 요약과 문제 구간만 사용해.
>
> 기준 BPM을 맹신하지 말고 독립 BPM 후보, 배속/반속 가능성, 구간별 관측률, 온셋 간격과 에너지·스펙트럼 패턴을 대조해. 박자/변속/오프셋/엇박/셋잇단/프레이즈/강약/지속음/휴지의 증거를 초 단위로 기록해. 악기 종류·멜로디·곡 구조를 데이터만으로 단정하지 말고 추정과 실제 청취를 구분해.
>
> 기존/후보의 L/R/W 비중, 연속 입력, 밀도, 타이밍 오차, 휠 시작/끝·경로, 화면 내 모티프 및 탄막 발사/위험/이탈을 함께 검수해. 저음=좌클릭/나머지=우클릭 고정, 동일 격자 순회, 온셋을 무조건 채택하는 방식은 금지. 마우스 이동/좌우 클릭/휠 전용 플레이 기준으로 곡의 음악성과 고유한 손맛을 설계해. 높은 레벨은 단순 노트 수 증가나 감소로 맞추지 마.
>
> 곡마다 시간 근거와 실제 수정 범위를 명확히 하고, 미모델 탄막이나 휠 중 회피 부담 및 실현 불가능 경로를 따로 검수해. 실제 플레이·청취 검증이 필요한 부분을 표시하고 정적 분석 통과를 출시 합격으로 간주하지 마. 승인된 변경 범위 이외의 GitHub/Unity 자산·기록·게임 규칙은 수정 금지. 보고서만으로 음악에 맞는 완성 채보를 보장하지 마. 사용자가 제작을 요청했다면 가능한 수정 데이터와 실제 검수 결과를 제출하고 설명만으로 대체하지 마.

## 검수 상태
신규 Editor 전용 스크립트와 합성 PCM 1kHz/휠 시간축 EditMode 테스트 제공. Unity 컴파일, 에디터 재생·반복·0.5배, 실제 6곡 추출, 타격음 청취 및 실제 플레이는 NOT_RUN. Test Runner의 RuruAudioChartInspectorEditModeTests 및 기존 RuruAudioChartRebuildEditModeTests 실행 후 Console 확인. 보고서 생성 중 원본 차트와 음원 meta/씬/저장 데이터 변경 여부 및 임시 PCM 정리도 확인한다. 숫자와 그래프는 실제 분석 데이터에서 생성되며 화면 예시의 임의 수치를 사용하지 않는다.


## 2026-12-04 — 자동 전곡 PCM 싱크 검사 v2
- Unity 메뉴의 전곡 AI 보고서 생성은 실제 카탈로그 일반곡과 별도 TUTORIAL_MOUSE를 포함한다. 신규 곡은 카탈로그에서 발견한다. 수록곡 수 고정 금지.
- 무인 실행: Unity 2022.3.62f3에서 `-batchmode -nographics -projectPath . -executeMethod RuruAudioChartInspector.RunBatchAudit -quit -logFile audio-audit.log`. 출력 기본 `artifacts/audio-sync/<run>/`; 환경 변수 RURU_AUDIO_AUDIT_DIR로 출력 루트 변경. 실패/누락은 예외 및 PARTIAL_OR_ERROR manifest. 실행마다 다른 폴더를 사용한다.
- GitHub Actions 기존 Unity EditMode 검사에 ExportAllActualSongAudioSyncEvidence가 연결된다. 실행 로그 RURU_AUDIO_SYNC 및 기존 unity-editmode-results artifact의 audio-sync 폴더를 읽는다. UNITY_CI_ENABLED/라이선스 및 artifact 실제 포함 여부 확인 필수. 실제 보고서가 없으면 실행 합격 처리 금지. 로컬 GUI 테스트는 중복 전체 분석을 피하고 메뉴 실행 사용.
- v2 report: sourceFileSha256/chartAssetSha256/commit, noteSync(클릭, 휠 시작·끝), releaseEvidence(실제 라이브러리 GenerateForChart 및 AlignDanger 기반 묶음별 시각과 탄환수), releaseSync, 4초 windows, 기존 스펙트럼/온셋/차트/위험 근사 유지. 후보도 별도 noteSync/releaseSync. 4초 창은 진단 구간이지 악구 추정이 아님.
- deltaMs = 판정/발사 시각 - PCM 검출 온셋 시각; 양수 늦음. ±150ms 내 최근접 검출점; 25/50/100ms 카운트, 전체 이벤트 분모의 25/50ms 비율, 매칭된 이벤트의 signed median/mean, 절대 median/p95, 평균 strength. hasMatched=false일 때 0은 미측정. 미매칭은 비율 분모에서 제외하지 않는다. 기준 위상/악기 해석·반복 악구 분석은 별도로 수행.
- LIBRARY_SCHEDULE은 라이브러리 발사 묶음만, PARTIAL_LIBRARY_SCHEDULE은 감독 스크립트 추가 발사 가능, UNMODELED는 미측정이며 합격으로 간주 금지. 실제 가속/폭발/레이저/위험 도달/하드웨어 출력/입력 지연 및 음악성은 별도 검수. 단일 온셋 오차를 최적화해 모든 노트를 일괄 이동하거나 노트·탄막 수를 강제하지 않는다.
- AI는 [작업 인계서](AI_HANDOFF.md) 및 [인계 기록](HANDOFF_LOG.md)을 읽고 실제 증거와 커밋을 확인한다.


## 2026-12-04 — 제작 싱크와 사용자 판정 분리 [사용자 확정]
채보의 의도한 음향 시작점 또는 음악적 경계와 판정 시각 차이 목표는 0ms. 장비별 입력 보정 및 관대한 PERFECT와 독립. 검출 해상도/악기 어택 특성 별도 기록. ±80/105/130ms 사용자 판정은 제작 허용 오차가 아니다. 곡별 반복 악구 및 tempo map, PCM 근거, 개별 타격/휠 경계와 탄막 발사/폭발을 함께 확인. 전체 오프셋 보정 전 부호별 오차 분포·구절별 편차·원본 해시 확인. 최근접 온셋만 보고 전곡 동일 보정 또는 일괄 스냅 금지.


## 2026-12-04 — 실제 채보 전곡 PCM 제작 검수 게이트
`RunBatchAuditAndVerifyAuthoredTiming`은 기존 보고서 저장 후 모든 실제 판정과 library 발사 묶음 및 특수 레이저/폭탄 발사 시작 cue에 대해 검출점 누락 또는 1 analysis hop + 0.2ms 초과 시 실패한다. 플레이 판정창과 독립이다. `RunBatchAudit` 진단용 진입점은 그대로. `SPECIAL_FIRE_CUE`는 실제 발사/폭발 시작 마커이며 pellet count로 집계하지 않는다. 추가 director reply, 폭탄 후속 링, 변화·가속·종료 및 실제 청취는 별도 검수. `wavesync`는 기존 library 발사 그룹에 상대 beat 오프셋을 적용하며 동시 발사 묶음, 궤도, 수량 보존; 개별 곡 자료 근거 없이 일괄 적용 금지.
