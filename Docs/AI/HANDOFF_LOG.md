# AI 작업 인계 기록 (추가 전용)
## 2026-12-04 / AUDIO-SYNC-AUTO-01
- 사용자 승인: Unity 자동 음원·채보 박자 검사 시스템 구축, 모든 AI의 실행 방법과 행동 인계서 GitHub 등록.
- 시작 기준: 5ce7395e1fefcb89cdf5c4d8249bef7ec10d931c; 변경 커밋은 이 파일을 포함한 Git 커밋에서 확인. 레몬 소다 PR #65와는 별개.
- 변경: 기존 RuruAudioChartInspector 확장, batch entry, 기존 EditMode 테스트에 실제 전체 곡 export 추가, AGENTS/제작 인덱스/분석기 지침/인계 문서 연결. 기존 런타임 코드·씬·채보·음원·저장 불변.
- 설계: Unity 실제 PCM/tempo map 재사용, 노트+휠 양 끝/발사 묶음별 부호 있는 오차, 25/50/100ms 근접도, 중앙값/p95/강도, 4초 진단 창, 원본 파일 SHA256, 동적 카탈로그+튜토리얼. 비 choreography 발사 스케줄은 추가 director 공격이 있을 수 있어 PARTIAL 표시. 검사 근접도는 음악성/판정 정확도/물리 오디오 출력 지연과 다름.
- 검수: 소스와 호출 경로 대조 수행. 합성 요약 회귀 및 전체 곡 batch 검사 추가. 실제 Unity 컴파일·CI 생성 보고서·실제 청취/손 플레이 NOT_RUN(커밋 후 Actions 확인 필요). 임의 자동 채보 수정 없음.
- 다음: Unity EditMode Actions에서 ExportAllActualSongAudioSyncEvidence 결과 및 unity-editmode-results의 audio-sync 하위 산출물 확인. 실패 시 로그 근거로 수정 후 재실행. PR #65에도 적용 후 동일 음원 기준 비교하고 겹침/전환 결함 교정. 실제 청취 및 플레이 미검증이면 병합 보류.
