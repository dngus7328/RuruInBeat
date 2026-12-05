# 곡별 채보·탄막 설계 인덱스
현재 6개 일반곡+튜토리얼의 전 구간 설계 후보. 신규곡 확장 상한 없음. [공통 제작 계약](STANDARDS.md) · [신규곡 양식](TEMPLATE.md) · [검수 기록](REVIEW.json).

| 곡 | Lv | 구절 | 클릭 | 휠 | 공격 | 상세 | 이벤트 |
|---|---:|---:|---:|---:|---:|---|---|
| 레몬 소다 | 1 | 9 | 46 | 5 | 4 | [설계](Songs/TUTORIAL_MOUSE/DESIGN.md) | [데이터](Songs/TUTORIAL_MOUSE/EVENTS.json) |
| 시작의 박동 | 4 | 10 | 168 | 7 | 32 | [설계](Songs/BOOTBEAT_MOUSE_LV6/DESIGN.md) | [데이터](Songs/BOOTBEAT_MOUSE_LV6/EVENTS.json) |
| 솜결의 맥박 | 5 | 12 | 173 | 9 | 24 | [설계](Songs/RhythmGameTheme_MOUSE/DESIGN.md) | [데이터](Songs/RhythmGameTheme_MOUSE/EVENTS.json) |
| 톡톡 튀는 질주 | 8 | 12 | 188 | 10 | 26 | [설계](Songs/popn_dash/DESIGN.md) | [데이터](Songs/popn_dash/EVENTS.json) |
| 엇박자의 춤 | 9 | 13 | 244 | 11 | 29 | [설계](Songs/ArcadeGroove_MOUSE/DESIGN.md) | [데이터](Songs/ArcadeGroove_MOUSE/EVENTS.json) |
| 합주의 일격 | 13 | 13 | 299 | 12 | 34 | [설계](Songs/FullBandHit_MOUSE/DESIGN.md) | [데이터](Songs/FullBandHit_MOUSE/EVENTS.json) |
| 찰나의 연주 | 14 | 13 | 268 | 13 | 34 | [설계](Songs/MabatakiNoSenritsu_MOUSE/DESIGN.md) | [데이터](Songs/MabatakiNoSenritsu_MOUSE/EVENTS.json) |

첨부 원본 음원 분석 및 현재 원본 차트 기반. EVENTS는 원본 정확한 beat·휠 경로 및 개별 위치/공격 후보, Unity 직접 import용 아님. 악기 해석·음향 일치·통합 회피·가독성·Unity·실제 플레이 검증 이전에는 적용 금지. 구절 경계는 실제 마디로 확정하지 않는다. 기존 7곡은 제작 대상이지 신규곡 제한이 아니다.

## 2026-12-04 — 음악 전개 중심 재설계 (최신 사용자 보완)
기존 좌표 교정과 공격 후보가 곡별 음악 연출의 완료를 뜻하지 않는다. [음악 연출 우선 규칙](MUSIC_ORCHESTRATION_RULES.md) 및 아래 7곡의 독립 구절별 제작안이 최신 방향이다. 실제 악기 확인·전체 개별 이벤트·통합 회피·Unity 적용/검증은 별도.

| 곡 | 전체 구절 | 음악 전개 설계 |
|---|---:|---|
| 레몬 소다 | 9 | [ORCHESTRATION](Songs/TUTORIAL_MOUSE/ORCHESTRATION.md) |
| 시작의 박동 | 10 | [ORCHESTRATION](Songs/BOOTBEAT_MOUSE_LV6/ORCHESTRATION.md) |
| 솜결의 맥박 | 12 | [ORCHESTRATION](Songs/RhythmGameTheme_MOUSE/ORCHESTRATION.md) |
| 톡톡 튀는 질주 | 12 | [ORCHESTRATION](Songs/popn_dash/ORCHESTRATION.md) |
| 엇박자의 춤 | 13 | [ORCHESTRATION](Songs/ArcadeGroove_MOUSE/ORCHESTRATION.md) |
| 합주의 일격 | 13 | [ORCHESTRATION](Songs/FullBandHit_MOUSE/ORCHESTRATION.md) |
| 찰나의 연주 | 13 | [ORCHESTRATION](Songs/MabatakiNoSenritsu_MOUSE/ORCHESTRATION.md) |

## 2026-12-05 — AI 실행형 제작 절차
[Codex 채보·탄막 제작 시스템](../CODEX_CHART_PRODUCTION_SYSTEM.md) 필수. Unity 직접 연결 없이 실제 코드·씬 기반 독립 프로그램을 이용해 원곡/공식 채보/기존·후보 채보를 실제 재생·비교·검증한다. DESIGN/EVENTS/ORCHESTRATION의 기존 후보를 검수 없이 적용하지 않는다. 각 곡의 새 콘셉트와 전 이벤트 근거, 통합 회피 경로, 실제 Unity/사람 검증 상태를 구별.
