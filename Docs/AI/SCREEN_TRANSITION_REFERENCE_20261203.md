# 화면 전환 참고 조사 — 2026-12-03

사용자 피드백: 7cbffe46의 단순 색면 슬라이드는 불합격. 화면의 가림 자체가 아니라 실제 연출 품질이 문제다. 기존 전환 구현은 최종 디자인으로 승인되지 않았으며 다음 적용 때 교체 대상. 이번 요청은 참고 조사와 스토리 QA 기능 추가이며, 새로운 전환 디자인을 임의 적용하지 않는다.

## 실제 참고 자료 및 확인 범위
- DJMAX RESPECT V: [UI 아카이브](https://interfaceingame.com/games/djmax-respect-v/)의 선곡/모드 선택 영상 항목/로딩/결과 자료. [공식 Steam Freestyle 이미지](https://store.steampowered.com/app/1214810/DJMAX_RESPECT_V__UNLOCK_SONG_PACK/)에서 재킷·곡 정보가 강조된 화면, [Muse Dash PACK 공식 테마 이미지](https://store.steampowered.com/app/1958170/DJMAX_RESPECT_V__Muse_Dash_PACK/)에서 캐릭터 원화, 강한 타이포, 테이프 그래픽이 통일된 화면 확인. 채택 원리: 작품 그래픽 언어와 정보 위계. 4/5/6/8키·기어·테이프 외형 복제 금지.
- Muse Dash: [실제 스크린샷 아카이브](https://www.mobygames.com/game/128030/muse-dash/screenshots/)의 캐릭터 일러스트 및 로딩 화면, [공식 1.4.0 트레일러 설명](https://www.youtube.com/watch?v=ZbhjXHuX5sU)에서 별도 해금 로딩 일러스트 확인. 채택 원리: 대기 시간도 작품의 아트 경험이며 빈 바탕/막대만으로 처리할 필요 없음. 캐릭터·색상·장식 복제 금지.
- UNBEATABLE: [공식 프레스킷](https://whitelabel.unbeatablegame.com/press-kit), [플레이 및 결과 영상 자료(05:07 결과 항목)](https://www.youtube.com/watch?v=TU6WIJ2HaWw). 별도 아케이드/스토리 구조와 결과 장면 자료. 채택 후보: 타이포·아트·음악과 연출의 결합, 다음 장면의 맥락 유지.
- 태고의 달인 Drum 'n' Fun: [UI 자료](https://interfaceingame.com/games/taiko-no-tatsujin-drum-n-fun/)에 선곡·일반 로딩·레벨 로딩·결과를 분리한 실제 화면 존재. 채택 후보: 진입 맥락마다 표현을 구별.

정적 화면 실물과 영상 페이지/설명은 확인했으나 동영상을 프레임 단위 재생·청취하는 환경은 확보하지 못했다. 전환 시간, easing, 프레임별 요소 이동을 타 게임의 실제 측정값으로 주장하지 않는다. 후속 제작은 실제 전환 영상/캡처 확인 및 기존 Unity 화면과의 시간축 대조를 우선한다.

## 다음 제작 원칙 (OPEN)
- 진입/복귀/재도전/결과의 의미에 따라 각각 별도 스토리보드. 동일 색면 마스크 반복을 디자인 완성으로 취급하지 않음.
- 실제 선택 재킷·배경·기존 타이틀 메뉴·피노 반응 등 현재 자산을 연결할 후보를 검토하고 실제 자산 위치/크기/레이어/오디오 전환을 측정. 기존 LOAD-02의 로딩 정보 제한과 충돌하는 재킷 등은 승인 후 적용.
- 기존 모니터 개폐·READY/GO·DSP·입력·실제 비동기 준비·저장·재시작 정책 보존. 새로운 인위적 대기 금지.
- 완성 화면 캡처 및 시간축 영상, 타이틀 품질 대비, 실제 720p/1080p, 연타·포커스·오디오·재도전·복귀를 검수. 코드/정지 합성만으로 승인하지 않음.
