# 스토리 등록 및 구현 계약
## 변경 전 기준 사실
- TitleMenuController.StartGame: tutorialCompleted 또는 tutorialSkipped가 아니면 StoryFlow.Load(BeforeTutorial, "Tutorial"), 이후 곡 선택.
- Resources/StoryFlowSettings.asset: routes 빈 배열. 기존 StoryTrigger는 BeforeTutorial, AfterTutorial, AfterSongClear. StoryData의 배열에는 화자·텍스트·표정·배치·숨김·배경·효과음, 데이터 수준 배경/BGM이 있다.
- Tools > Lulu In Beat > 스토리 > 0. 스토리 편집기 / 2. 새 스토리 만들기 / 3. 스토리 연결 설정. 기존 편집기 확장 우선.
- SaveManager.SaveData.songBestRecords는 songId별 기록; RecordClearedSong은 600000 미만 거절. completedStoryIds도 존재. 현재 일반곡의 유효 songId 집합과 기록을 교집합하여 중복 제거하면 기존 저장 호환 가능. 숨김 튜토리얼, 기록 없는 곡, 실패 제외. 샘플 QA 점수 제외. 신규 저장 포맷 강제 변경 없음.

## 확정 방향 / 구현 후보
- 프롤로그는 최초 게임 시작에 자동으로 재생 후 기존 튜토리얼 opening으로. 기존 튜토리얼 종료 스토리를 중복 재생하지 않는다. 생략 분기는 기존 완료/생략 정책 보존. 프롤로그도 재감상 가능.
- 신규 에피소드는 기존 AfterSongClear의 곡별 자동 재생 루트와 구별한다. StoryData 참조, 최소 누적 클리어 곡 수, 표시 순서, 이전 화 ID(선택), 카테고리로 구성하는 별도 등록 목록을 제안. 사용자는 Inspector/스토리 편집기에서 추가. 시나리오 원고 자체에는 점수/랭크 조건 없음.
- 타이틀에 스토리 메뉴. 기존 타이틀 비주얼과 전환 유지. 목록에 제목, 해금 조건 진행, 미감상/감상, 잠금 상태. 잠긴 화의 내용은 숨김. 재생 후 목록으로 복귀, 이전 선택 및 스크롤 유지. 이전 화 선행 조건 및 튜토리얼 생략 후 접근은 구현 후보로 사용자 검토.
- 원고 장면: R은 루루 게임방, P는 피노 내부 공간. 기존 StoryData의 hideLeft/hideRight로 한 인물만 표시. 원고 장면 변경 시 배경 설정. 원본 에셋 경로/실제 배경 확인 전 임의 원화 생성 금지. 표정 키 R0~3 / P0~4는 StoryData.expression의 정수로 대응. 말이 바뀌는 장면마다 상대 캐릭터를 숨김. 효과음은 기존 자산 확인 후 지정하며 지문을 음원 파일명으로 간주하지 않는다.
- 대사는 원고의 실제 대사만. 장면명, 지문, 화별 제목, 줄 번호는 화면 대화 본문에 삽입 금지. 긴 텍스트 자동 줄바꿈 및 기존 초당 20자/클릭 전체 출력/자동·스킵·기록 유지. 플레이 중 대사 없음.
- 완료된 ID로 감상 표시. 재감상은 점수나 이수 기록을 변경하지 않음. 스킵·중단 시 감상 완료 처리 범위는 기존 정책 대조 및 별도 확정. 에디터 임의 화 미리보기는 저장 차단.

## QA
0/1/2/4/6 유효 클리어, 중복 songId, 실패, 숨김 튜토리얼, 신규곡 추가, 기존 save.json, 이전 화 미감상, 동일 화 반복, 타이틀 복귀, 기존 튜토리얼 분기, 마우스 전용 플레이, QA 저장 격리 검수. 글자 크기·줄바꿈·감광·시점 전환·기록 UI는 720p/1080p/1440p 및 실제 화면비 검수. Unity 실행 NOT_RUN.

## 2026-12-02 구현 및 사용법
- Pull origin → Play Mode 종료 상태에서 Unity 재컴파일. TitleScene의 기존 게임 시작/설정/종료 사이에 스토리 버튼 추가. 기존 버튼 원본과 등장 연출 재사용. StoryScene의 LibraryStage: 왼쪽 최대 6화 목록, 오른쪽 선택화 배경·소개·해금 조건·감상 버튼. 16:9 기준 배치, 다음/이전 페이지, 마우스 휠/화살표/Enter/Esc 지원. 잠긴 제목·내용·배경 숨김. 스토리 재생 종료/스킵 후 목록 복귀, 선택 유지. 최초 시작 프롤로그는 기존 BeforeTutorial route로 연결하며 기존 튜토리얼 입장·종료·실습 로직은 보존.
- Tools > Lulu In Beat > 스토리 > 0. 스토리 편집기: Object Field에서 `Assets/Resources/Stories/S01_*.asset` 선택. +/복제/삭제/↑↓. 줄 유형은 대사(화자 표시), 상황 지문(이름 숨김, 등장 인물 감광), 시간 대기(지정 초 뒤 자동 진행). 화자/시점 R/P로 기존 배경 결정, 표정 선택, 상대 숨김. 인물 행동 None/Enter/Exit/Shake/ShiftLeft/ShiftRight, 기존 배경·효과음, BGM 변경 체크 후 클립 지정(비우면 정지). 대기/인물 행동은 편집기로 추가 가능. 신규 BGM/SFX 자산 생성이나 임의 곡 연결 없음.
- 새 이야기 버튼으로 StoryData 에셋 생성 후 `등록 목록` 버튼으로 Resources/StoryFlowSettings.asset의 Episodes 배열에 추가. Required Clears를 정수로, Prerequisite Id는 앞 화 ID 또는 공란, Category와 Synopsis 지정. 프롤로그는 Prologue 및 Routes의 BeforeTutorial 별도. 제목은 목록에만 노출. 순서와 고유 ID를 유지. 0/1/2/4/6 조건은 현 등록 제작값이며 조정 가능.
- Tools > Ruru In Beat > 개발자 테스트: 스토리 샘플 클리어 수 -1(실제)~6, 스토리 목록 확인. 샘플은 이전 기준을 만족한 화의 감상 표시를 임시 적용하며 실제 SaveData에 반영하지 않는다. 일반 플레이 중에는 완료한 화 ID만 저장; 목록에서 스킵은 감상 미완료 유지. 기존 프롤로그 자동 route의 스킵 정책은 유지. 기존 일반곡 클리어 점수·판정·저장 스키마 유지.
- 원고 및 Unity 에셋 6개: 260항목(대사 220, 지문 39, 대기 1), 표정/시점 분리. 문서의 화별 원고와 에셋 대사를 함께 갱신. 기존 원화·배경과 공용 UI 리소스만 참조. Unity 컴파일·실행·화면 캡처·음향/모션 실물 검수 NOT_RUN. EditMode 회귀 검사 추가(미실행). 직접 확인: 새 저장 첫 게임 시작 → 프롤로그 → 튜토리얼; 기존 저장 시작 → 선곡; 스토리 0/1/2/4/6 상태; 지문→대사 밝기·이름 복원; 대기·스킵·감상 완료·다시 보기·페이지·타이틀 복귀. 720p~4K에서 확인.
