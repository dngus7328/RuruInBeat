# 스토리 등록 및 구현 계약 (미구현)
## 현행 사실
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
