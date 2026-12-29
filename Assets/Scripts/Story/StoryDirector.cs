using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// =====================================================================================
//  StoryDirector
//
//  StoryChapter.steps 를 위에서 아래로 훑으며 게임을 진행시키는 "진행 담당자".
//
//  흐름
//    StartNewGame() 또는 ResumeFromCurrentSave()
//      → EnterChapter()  : 챕터 에셋을 잡고 재개 위치(_stepIndex)를 정한다
//      → PlayNext()      : 조건을 통과하는 다음 StoryStep 을 찾아 커서를 맞추고 씬을 준비한다
//      → RunStep()       : 종류에 따라 대화를 틀거나(FixedEvent 등) 탐색에 손을 뗀다(FreeExploration)
//      → CompleteCurrentStep() : 끝나면 기록 → 시간대 → 오토세이브 → 점프 → 다시 PlayNext()
//      → FinishChapter() : 목록이 끝나면 다음 챕터를 고르거나 엔딩
//
//  저장과의 관계
//    이 클래스는 세이브 데이터를 "읽고 쓰는" 유일한 진행 로직이다.
//    - 읽기: StoryStep.condition 평가, 재개 위치
//    - 쓰기: cursor(일차/시간대/마지막 항목), world(완료 이벤트), ChapterRecord(심문 결과/도장)
//    파일 입출력은 DataManager 가 한다. 여기서는 AutoSave() 를 부를 뿐이다.
//
//  배치
//    부트 씬에 StoryDirector 오브젝트를 하나 두고 _database 에 StoryDatabase 에셋을 연결한다.
//    (Singleton 이 자동 생성한 오브젝트에는 _database 가 비어 있으므로 반드시 씬에 미리 둘 것)
// =====================================================================================

public class StoryDirector : Singleton<StoryDirector>
{
    [Tooltip("모든 StoryChapter 가 등록된 데이터베이스 에셋")]
    [SerializeField] private StoryDatabase _database;

    // ---- 진행 상태 (세이브에 없는, 런타임 전용) ----
    private StoryChapter _chapter;        // 지금 진행 중인 챕터 에셋
    private StoryStep _currentStep;       // 지금 재생 중인 항목. 없으면 null
    private int _stepIndex = -1;          // _chapter.steps 안에서 _currentStep 의 위치

    // 씬 로드 대기용
    private string _pendingSceneName;
    private Action _pendingAfterSceneLoad;

    // ---- 바깥에서 구독하는 이벤트 ----
    /// <summary>자유 탐색 항목이 시작됐다. 탐색 쪽(맵/시간 UI)이 이걸 받아 준비한다.</summary>
    public event Action<StoryStep> OnExplorationStarted;
    /// <summary>막다른 길(isGameOver 항목)에 닿았다. 메인메뉴 복귀 등은 구독자가 한다.</summary>
    public event Action OnGameOverReached;
    /// <summary>마지막 챕터까지 끝났다. 어떤 엔딩인지 넘겨 준다.</summary>
    public event Action<EEnding> OnGameEnded;

    public StoryChapter CurrentChapter => _chapter;
    public StoryStep CurrentStep => _currentStep;
    public bool IsExploring => _currentStep != null && _currentStep.kind == EStoryStepKind.FreeExploration;

    private GameSaveData Save => DataManager.Instance.CurrentSaveData;

    /// <summary>세이브 로그 UI 가 챕터 이름을 찾을 때 쓴다. (SaveLabelFormatter 참고)</summary>
    public StoryDatabase Database => _database;

    protected override void Awake()
    {
        base.Awake();

        if (_database == null)
            Debug.LogError("[StoryDirector] StoryDatabase 가 연결되지 않았습니다. 인스펙터에서 _database 를 지정하세요.");

        // 씬 전환 직후 Ink 첫 줄이 컷씬(FadeOutIMD 등)이면, 그 컷씬이 화면에 올라올 때까지 로딩 화면을 걷지 않게 한다.
        // 컷씬 프리팹은 비동기로 로드되므로 이 걸쇠가 없으면 바뀐 씬이 몇 프레임 드러날 수 있다.
        LoadingSceneController.HoldFadeOut = () =>
        {
            DialogueManager dm = FindAnyObjectByType<DialogueManager>();
            return dm != null && dm.IsEventPlaying;
        };
    }

    // =================================================================================
    //  진입점
    // =================================================================================

    /// <summary>
    /// 새 게임. 세이브를 새로 만들고 시작 챕터(보통 프롤로그) 첫 항목부터 재생한다.
    ///
    /// 이때 오토세이브도 빈 진행으로 덮어쓴다. 오토세이브는 "지금 이어 가는 진행"이고 게임을 켤 때 읽히므로,
    /// 그대로 두면 새 게임 도중에 껐다 켰을 때 메인메뉴가 예전 진행의 해금 상태를 보여 주게 된다.
    /// 예전 오토세이브는 되돌릴 수 없으니, 새 게임 버튼을 만들 때는 누르기 전에 확인을 받을 것.
    /// </summary>
    public void StartNewGame()
    {
        if (_database == null || _database.startingChapter == null)
        {
            Debug.LogError("[StoryDirector] 시작 챕터가 없습니다. StoryDatabase.startingChapter 를 확인하세요.");
            return;
        }

        DataManager.Instance.CreateNewGame(_database.startingChapter.chapterId);
        Save.BeginChapter(_database.startingChapter.chapterId);
        DataManager.Instance.AutoSave();
        EnterChapter(_database.startingChapter);
    }

    /// <summary>
    /// 불러오기. DataManager.LoadGameData(slot) 로 세이브를 읽은 다음 이 함수를 부른다.
    /// 커서가 가리키는 챕터의 "마지막으로 끝낸 항목 다음"부터 재개한다.
    /// 즉 심문 도중에 저장된 세이브는 없고, 항상 항목 경계에서 다시 시작한다.
    /// </summary>
    public void ResumeFromCurrentSave()
    {
        if (Save == null)
        {
            Debug.LogWarning("[StoryDirector] 불러온 세이브가 없습니다.");
            return;
        }

        StoryChapter chapter = _database != null ? _database.GetChapter(Save.cursor.chapterId) : null;
        if (chapter == null) return; // GetChapter 가 이미 에러를 남겼다

        EnterChapter(chapter);
    }

    /// <summary>
    /// 하던 항목을 버리고 메인메뉴로 돌아간다. (일시정지 창의 "메인화면으로")
    ///
    /// 저장은 하지 않는다. 진행은 항목이 끝날 때만 오토세이브되므로, 하던 항목은 다음에 처음부터 다시 한다.
    /// 메모리의 세이브는 오토세이브로 되돌린다. 메인메뉴는 "게임을 막 켰을 때"와 같은 상태를 봐야 하기 때문이다
    /// (하다 만 항목이 메모리에만 남긴 변화가 메인메뉴의 해금 표시나 이어하기 판단에 섞이지 않게).
    /// </summary>
    public void ReturnToMainMenu()
    {
        // 하던 항목을 놓는다. 씬 로드나 가림막을 기다리던 RunStep / StartDialogue 는 _currentStep 이 달라진 것을 보고 스스로 그만둔다.
        _currentStep = null;
        _chapter = null;
        _stepIndex = -1;

        // 대화를 멈춘다. 강제 중단이라 OnDialogueEnd(= CompleteCurrentStep) 는 불리지 않는다. 루프 소리도 여기서 멈춘다.
        DialogueManager.Instance.InterruptDialogue();
        SoundManager.Instance.StopBGM();

        DataManager.Instance.LoadGameData(StoryIds.Slot.AutoSave);

        // 화면을 덮고 있던 컷씬은 로딩 화면이 가린 뒤(= 메인메뉴 씬이 올라온 직후)에 걷는다. 먼저 걷으면 게임 화면이 잠깐 드러난다.
        EnsureScene(SceneNames.MainMenu, () => CutSceneManager.DismissAll(immediate: true));
    }

    /// <summary>
    /// 이어하기(메인메뉴). 오토세이브를 읽어 재개한다. 오토세이브가 없으면 아무 일도 하지 않는다.
    /// </summary>
    public void ContinueFromAutoSave()
    {
        if (!DataManager.Instance.LoadGameData(StoryIds.Slot.AutoSave))
        {
            Debug.LogWarning("[StoryDirector] 이어 갈 오토세이브가 없습니다.");
            return;
        }

        ResumeFromCurrentSave();
    }

    /// <summary>
    /// 이어 갈 진행이 오토세이브에 있는가. 메인메뉴의 이어하기 버튼을 켤지 정한다.
    /// 오토세이브가 없거나, 있어도 새 게임 직후 그대로(시작 챕터에서 아직 아무 항목도 끝내지 않음)면 false.
    /// 현재 메모리의 세이브가 아니라 파일을 본다. 이어하기가 실제로 읽는 것이 파일이기 때문이다.
    /// </summary>
    public bool CanContinueFromAutoSave()
    {
        GameSaveData autoSave = DataManager.Instance.PeekGameData(StoryIds.Slot.AutoSave);
        if (autoSave == null) return false;

        // 챕터가 바뀔 때도 lastCompletedStepId 는 비므로, "시작 챕터에서 비어 있을 때"만 새 게임 직후로 본다.
        bool isStartingChapter = _database == null || _database.startingChapter == null
            || autoSave.cursor.chapterId == _database.startingChapter.chapterId;
        bool nothingCompleted = string.IsNullOrEmpty(autoSave.cursor.lastCompletedStepId);

        return !(isStartingChapter && nothingCompleted);
    }

    /// <summary>
    /// 챕터 에셋을 잡고, 세이브 커서의 lastCompletedStepId 를 목록 위치로 풀어 재개 지점을 정한다.
    /// 새 게임이면 커서가 비어 있으므로 -1 (= 첫 항목부터).
    /// </summary>
    private void EnterChapter(StoryChapter chapter)
    {
        _chapter = chapter;
        _currentStep = null;

        string lastId = Save.cursor.lastCompletedStepId;
        _stepIndex = chapter.IndexOfStep(lastId);

        if (_stepIndex < 0 && !string.IsNullOrEmpty(lastId))
            Debug.LogWarning($"[StoryDirector] 세이브가 가리키는 항목 {lastId} 이(가) 챕터 {chapter.chapterId} 에 없습니다. 챕터 처음부터 시작합니다.");

        Debug.Log($"[StoryDirector] 챕터 진입: {chapter} (재개 위치 {_stepIndex})");
        PlayNext();
    }

    // =================================================================================
    //  진행 루프
    // =================================================================================

    /// <summary>
    /// _stepIndex 다음부터 조건을 통과하는 첫 항목을 찾아 재생한다.
    /// 조건에 막힌 항목은 건너뛴다. 이게 "같은 자리에 변주 여러 개 두기"가 동작하는 원리다.
    /// </summary>
    private void PlayNext()
    {
        GameSaveData save = Save;

        int i = _stepIndex + 1;
        while (i < _chapter.steps.Count)
        {
            StoryStep candidate = _chapter.steps[i];
            if (candidate != null && candidate.IsPlayable(save)) break;
            i++;
        }

        if (i >= _chapter.steps.Count)
        {
            FinishChapter();
            return;
        }

        _stepIndex = i;
        _currentStep = _chapter.steps[i];
        ApplyCursor(save, _currentStep);

        Debug.Log($"[StoryDirector] ▶ {_currentStep}  [day {save.cursor.dayIndex} {save.cursor.timeSlot}]");

        StoryStep step = _currentStep;
        EnsureScene(step.sceneName, () => RunStep(step));
    }

    /// <summary>
    /// 항목이 선언한 시간 위치를 커서에 반영한다. (day 가 0 이면 건드리지 않는다)
    /// 날이 바뀌면 "오늘 만난 사람" 목록을 비운다.
    /// </summary>
    private void ApplyCursor(GameSaveData save, StoryStep step)
    {
        if (step.day > 0)
        {
            if (save.cursor.dayIndex != step.day) save.world.metToday.Clear();
            save.cursor.dayIndex = step.day;
            save.cursor.timeSlot = step.timeSlot;
            save.cursor.slotActionCount = 0;
        }

        save.cursor.phase = step.kind switch
        {
            EStoryStepKind.FreeExploration => EStoryPhase.Exploration,
            EStoryStepKind.Interrogation   => EStoryPhase.Interrogation,
            EStoryStepKind.Briefing        => EStoryPhase.Briefing,
            _                              => EStoryPhase.Cutscene,
        };
    }

    /// <summary>
    /// 씬이 준비된 뒤 실제로 항목을 돌린다.
    /// </summary>
    private void RunStep(StoryStep step)
    {
        // 씬 로드를 기다리는 사이 다른 흐름(불러오기 등)이 끼어들었으면 무시
        if (step != _currentStep) return;

        if (step.kind == EStoryStepKind.FreeExploration)
        {
            // 여기서는 손을 뗀다. 탐색 쪽이 RegisterExplorationAction / SkipTimeSlot / EndExplorationSlot 으로 끝낸다.
            // 앞 대화가 화면을 덮은 채 끝났다면 여기서 걷는다.
            // 탐색에는 그 화면을 이어받을 대화가 없으므로, 그대로 두면 덮인 화면에 갇힌다.
            CutSceneManager.DismissAll();

            Debug.Log("[StoryDirector] 자유 탐색 시작. 시간대가 소모되면 EndExplorationSlot() 이 호출되어야 합니다.");
            OnExplorationStarted?.Invoke(step);
            return;
        }

        if (step.dialogue == null)
        {
            Debug.LogWarning($"[StoryDirector] {step} 에 DialogueData 가 없습니다. 건너뜁니다.");
            CompleteCurrentStep();
            return;
        }

        // 같은 씬에서 이어지며 무대가 달라지면, 바뀌는 모습이 보이지 않게 화면을 덮고 나서 시작한다.
        DialogueStage stage = DialogueStage.Current;
        if (stage != null && stage.NeedsCover(step.dialogue)) stage.Cover(() => StartDialogue(step));
        else StartDialogue(step);
    }

    /// <summary>
    /// 항목의 대화를 시작한다. 무대와 BGM 은 SetDialogue 가, 첫 대사는 그다음 PlayDialogue 가 맡는다.
    /// </summary>
    private void StartDialogue(StoryStep step)
    {
        // 화면을 덮는 사이 다른 흐름(불러오기 등)이 끼어들었으면 무시
        if (step != _currentStep) return;

        // 심문 상태는 심문 한 번 동안만 산다. 앞 심문의 점수와 포로 상태가 이번 심문으로 이어지면 안 된다.
        if (step.kind == EStoryStepKind.Interrogation && InkStatusManager.Instance != null)
            InkStatusManager.Instance.ResetStatus();

        DialogueManager dm = DialogueManager.Instance;
        dm.OnDialogueEnd = CompleteCurrentStep;   // 대화가 끝나면 이 항목도 끝난다
        dm.SetDialogue(step.dialogue);
        dm.PlayDialogue();
    }

    /// <summary>
    /// 현재 항목을 끝낸다. 모든 종류의 항목이 결국 여기로 모인다.
    /// 순서가 중요하다: 기록 → 커서 → 시간대 → (게임오버) → 오토세이브 → 점프 → 다음.
    /// 오토세이브가 커서 갱신 뒤에 오므로, 로드하면 정확히 "이 항목 다음"부터 재개된다.
    /// </summary>
    private void CompleteCurrentStep()
    {
        StoryStep step = _currentStep;
        if (step == null) return;

        GameSaveData save = Save;

        // 1) 종류별 기록
        if (step.kind == EStoryStepKind.Interrogation) FoldInterrogationResult(save, step);
        if (step.kind == EStoryStepKind.Briefing) SealChapterStamp(save);

        // 이 항목이 열어 주는 기능. 오토세이브(5)보다 앞이어야 해금이 파일에 함께 남는다.
        if (step.unlocksOnComplete != null)
            foreach (string unlockId in step.unlocksOnComplete)
                DataManager.Instance.Unlock(unlockId);

        // 2) 커서: 이 항목을 끝낸 것으로
        save.cursor.lastCompletedStepId = step.id;
        save.world.MarkCompleted(step.id);

        // 3) 시간대 소모
        if (step.consumesTimeSlot)
        {
            bool newDay = StoryRules.AdvanceTimeSlot(save.cursor);
            if (newDay) save.world.metToday.Clear();
        }

        // 4) 막다른 길이면 여기서 멈춘다 (저장하지 않는다 — 배드엔딩 직전 상태를 덮어쓰지 않기 위해)
        if (step.isGameOver)
        {
            _currentStep = null;
            Debug.Log($"[StoryDirector] 게임 오버: {step}");
            OnGameOverReached?.Invoke();
            return;
        }

        // 5) 체크포인트
        if (step.autoSaveAfter) DataManager.Instance.AutoSave();

        // 6) 점프. _stepIndex 를 "점프 대상의 바로 앞"으로 두면 PlayNext 가 그 대상을 집는다.
        if (!string.IsNullOrEmpty(step.jumpToStepId))
        {
            int target = _chapter.IndexOfStep(step.jumpToStepId);
            if (target >= 0) _stepIndex = target - 1;
            else Debug.LogWarning($"[StoryDirector] {step} 의 jumpToStepId {step.jumpToStepId} 을(를) 찾을 수 없습니다. 다음 항목으로 진행합니다.");
        }

        _currentStep = null;
        PlayNext();
    }

    /// <summary>
    /// 목록 끝. 다음 챕터 갈림길을 평가하고, 갈 곳이 없으면 엔딩.
    /// 도장은 여기서 찍지 않는다. Briefing 항목에서만 찍는다 (프롤로그처럼 브리핑이 없는 챕터는 도장이 없다).
    /// </summary>
    private void FinishChapter()
    {
        GameSaveData save = Save;
        StoryChapter next = _chapter.ResolveNextChapter(save);

        if (next == null)
        {
            EEnding ending = StoryRules.JudgeEnding(save);
            Debug.Log($"[StoryDirector] 모든 챕터 종료. 엔딩: {ending}");
            _currentStep = null;
            OnGameEnded?.Invoke(ending);
            return;
        }

        Debug.Log($"[StoryDirector] 챕터 전환: {_chapter.chapterId} → {next.chapterId}");

        // 탐색 상태를 비우고 커서를 새 챕터 첫날 오전으로. Ledger / chapters 는 그대로.
        save.BeginChapter(next.chapterId);
        DataManager.Instance.AutoSave();   // 챕터 경계는 항상 체크포인트

        EnterChapter(next);
    }

    // =================================================================================
    //  기록
    // =================================================================================

    /// <summary>
    /// 심문 한 번이 끝났을 때 InkStatusManager 의 값을 챕터 기록에 옮겨 적는다.
    /// InkStatusManager 는 심문 한 번 동안만 사는 임시 상태이고 심문 씬과 함께 사라진다. 저장 대상은 ChapterRecord 다.
    /// 뒤에 오는 브리핑은 이 기록을 읽으므로, 심문 직후에 저장하고 불러와도 같은 결과가 나온다.
    ///
    /// 즉시발각 횟수 / 올바른 단서 수습 성공 / 수습 실패는 아직 Ink 쪽에서 올라오는 통로가 없다.
    /// Ink EXTERNAL 함수를 추가하면 여기서 함께 적으면 된다.
    /// </summary>
    private void FoldInterrogationResult(GameSaveData save, StoryStep step)
    {
        InkStatusManager status = InkStatusManager.Instance;
        if (status == null)
        {
            Debug.LogWarning("[StoryDirector] InkStatusManager 가 없어 심문 결과를 기록하지 못했습니다.");
            return;
        }

        ChapterRecord record = save.CurrentChapterRecord;
        record.RecordInterrogation(new InterrogationRecord
        {
            stepId = step.id,
            finalState = status.CurrentObjectiveState,
            infoScore = status.IntelPoint,
            explorationCreativeUsed = status.CreativeFlagCount,
        });

        Debug.Log($"[StoryDirector] 심문 결과 기록: {step.id} 포로 상태 {status.CurrentObjectiveState}, 정보점수 {status.IntelPoint} (챕터 합계 {record.InfoScore}), 탐색 기반 창역 {record.ExplorationCreativeUsed}회");
    }

    /// <summary>
    /// 브리핑이 끝나면 도장을 한 번만 계산해 봉인한다. 이미 봉인돼 있으면 건드리지 않는다.
    /// </summary>
    private void SealChapterStamp(GameSaveData save)
    {
        ChapterRecord record = save.CurrentChapterRecord;
        if (record.IsSealed) return;

        record.sealedStamp = StoryRules.JudgeStamp(record);
        Debug.Log($"[StoryDirector] 도장 봉인: {record.chapterId} → {record.sealedStamp}");
    }

    // =================================================================================
    //  탐색 파트가 부르는 API
    // =================================================================================

    /// <summary>
    /// 탐색 중 상호작용 하나를 알린다.
    ///   isInstant = true  : 즉시소모형. 시간대가 바로 끝난다.
    ///   isInstant = false : 누적소모형. StoryChapter.actionsPerTimeSlot 번 쌓이면 시간대가 끝난다.
    /// 상호작용 횟수는 world.interactionCounts 에 ID 별로 누적된다 (연속 방문형 단서 판단용).
    /// </summary>
    public void RegisterExplorationAction(string interactionId, bool isInstant)
    {
        if (!IsExploring)
        {
            Debug.LogWarning($"[StoryDirector] 자유 탐색 중이 아닌데 상호작용 {interactionId} 이(가) 들어왔습니다.");
            return;
        }

        GameSaveData save = Save;
        save.world.IncrementInteraction(interactionId);

        if (isInstant)
        {
            EndExplorationSlot();
            return;
        }

        save.cursor.slotActionCount++;
        if (save.cursor.slotActionCount >= _chapter.actionsPerTimeSlot)
            EndExplorationSlot();
    }

    /// <summary>오늘 이 인물과 마주쳤다. 하루 마무리 이벤트 변주의 재료.</summary>
    public void MarkMetToday(string characterId)
    {
        if (Save == null || string.IsNullOrEmpty(characterId)) return;
        if (!Save.world.metToday.Contains(characterId)) Save.world.metToday.Add(characterId);
    }

    /// <summary>수동 스킵(침대에서 휴식 등). 시간대를 한 칸 넘긴다.</summary>
    public void SkipTimeSlot() => EndExplorationSlot();

    /// <summary>
    /// 현재 자유 탐색 항목을 끝낸다. 시간대 소모 → 오토세이브 → 다음 항목은 CompleteCurrentStep 이 처리.
    /// </summary>
    public void EndExplorationSlot()
    {
        if (!IsExploring)
        {
            Debug.LogWarning("[StoryDirector] 자유 탐색 중이 아닙니다.");
            return;
        }
        CompleteCurrentStep();
    }

    // =================================================================================
    //  씬 준비
    // =================================================================================

    /// <summary>
    /// 항목이 요구하는 씬이 이미 떠 있으면 바로, 아니면 로딩이 끝나는 즉시 onReady 를 부른다.
    ///
    /// LoadingSceneController.LoadScene 의 콜백은 페이드인 직후(= 씬 로드 전)에 불리므로 쓰지 않고,
    /// SceneManager.sceneLoaded 를 직접 구독한다. 이 이벤트는 새 씬 오브젝트들의 Awake 가 끝난 뒤,
    /// 그 프레임이 화면에 그려지기 전에 불리므로 DialogueManager.SetDialogue 가 태그로 텍스트박스를 찾을 수 있고,
    /// Ink 첫 줄의 FadeOutIMD 같은 컷씬도 예전 DialogueTrigger(Awake/Start) 와 같은 프레임에 요청된다.
    /// 여기서 한 프레임이라도 더 기다리면 로딩 화면이 걷히는 동안 바뀐 씬이 잠깐 드러날 수 있다.
    /// </summary>
    private void EnsureScene(string sceneName, Action onReady)
    {
        if (string.IsNullOrEmpty(sceneName) || SceneManager.GetActiveScene().name == sceneName)
        {
            onReady?.Invoke();
            return;
        }

        _pendingSceneName = sceneName;
        _pendingAfterSceneLoad = onReady;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        LoadingSceneController.Instance.LoadScene(sceneName);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != _pendingSceneName) return;

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        Action callback = _pendingAfterSceneLoad;
        _pendingAfterSceneLoad = null;
        _pendingSceneName = null;

        // 같은 프레임에 바로 실행한다 (위 summary 참고).
        callback?.Invoke();
    }
}
