using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// =====================================================================================
//  ExplorationInteractable
//
//  탐색 파트의 "순서 없는 상호작용" 하나. 맵 씬의 NPC, 관찰 포인트, 침대 같은 오브젝트에 붙인다.
//
//  StoryStep 과의 관계
//    - StoryChapter.steps 는 "순서가 있는 줄기"다. 고정 이벤트, 심문, 브리핑이 여기 들어간다.
//    - 자유 탐색 시간대는 그 줄기에서 FreeExploration 항목 하나로 표현되고,
//      그동안 StoryDirector 는 손을 뗀 채 "시간대가 소모됐다"는 신호만 기다린다.
//    - 그 시간대 안에서 플레이어가 아무 순서로나 말을 거는 대상이 바로 이 컴포넌트다.
//      StoryStep 이 아니므로 챕터 에셋에 등록하지 않고, 씬에 놓아 두기만 하면 된다.
//
//  재활용하는 것
//    - DialogueData / DialogueManager : 대화 재생. 고정 이벤트와 완전히 같은 방식으로 튼다.
//    - StoryCondition               : "4일차부터 등장", "담배가 있어야 말이 통함" 같은 등장 조건.
//    - ExplorationState              : 상호작용 횟수, 완료 여부, 오늘 만난 인물 기록.
//    - Ink 의 TriggerStoryFlag       : 대화 안에서 플래그를 심으면 Ledger 에 쌓이고,
//                                      나중에 어떤 StoryStep 의 조건에서든 참조할 수 있다.
//
//  한 번의 상호작용 흐름
//    TryInteract()
//      → CanInteract() 로 등장 조건 / 1회성 / 재생 중 여부 확인
//      → variants 에서 조건에 맞는 첫 번째 DialogueData 선택
//      → DialogueManager 로 재생, 끝나면 OnDialogueFinished()
//          → 완료 기록, 만난 인물 기록, 단서/플래그 부여
//          → 시간대 소모 방식에 따라 StoryDirector 에 알림
//          → onFinished 이벤트 (연출, 사운드 등은 인스펙터에서 연결)
// =====================================================================================

/// <summary>
/// 상호작용 하나가 하루의 시간대를 어떻게 소모하는가. (SystemDesign 14. 시간대 소모 규칙)
/// </summary>
public enum EExplorationConsumption
{
    /// <summary>시간이 흐르지 않는다. 잡담, 사소한 관찰. 횟수만 기록된다</summary>
    None,

    /// <summary>누적소모형. StoryChapter.actionsPerTimeSlot 번 쌓이면 시간대가 넘어간다</summary>
    Cumulative,

    /// <summary>즉시소모형. 이 상호작용 하나로 시간대가 바로 끝난다. 비중 있는 단서, 무거운 대화</summary>
    Instant,
}

/// <summary>
/// "이 조건이면 이 대화" 한 쌍. variants 목록에 순서대로 넣고 조건이 맞는 첫 번째가 재생된다.
/// StoryStep 의 조건부 항목과 같은 원리라, 재방문 대사나 단서 보유 여부에 따른 변주를 여기서 나눈다.
///
/// 예) 베라 (흡연구역)
///   [0] condition: requiredClues = [CLUE_CIGARETTE]  → dialogue: Vera_WithCigarette
///   [1] condition: (비움)                            → dialogue: Vera_Default
/// 마지막 변주는 조건을 비워 두어 "그 외 전부"를 받게 하는 것이 안전하다.
/// </summary>
[Serializable]
public class DialogueVariant
{
    [Tooltip("에디터 메모. 로직에 쓰이지 않는다")]
    public string note;

    [Tooltip("이 대화를 고르기 위한 조건. 비어 있으면 항상 선택된다")]
    public StoryCondition condition = new StoryCondition();

    [Tooltip("재생할 대화 (Ink 파일 + 배경 + 캐릭터)")]
    public DialogueData dialogue;
}

public class ExplorationInteractable : MonoBehaviour
{
    // ---------------------------------------------------------------------------------
    //  식별
    // ---------------------------------------------------------------------------------
    [Header("식별")]
    [Tooltip("이 상호작용의 고정 ID. 예: NPC_VERA_SMOKING, OBJ_BED. 횟수와 완료 여부가 이 이름으로 세이브에 기록된다. 한 번 정하면 바꾸지 말 것")]
    public string interactionId;

    // ---------------------------------------------------------------------------------
    //  등장 조건
    // ---------------------------------------------------------------------------------
    [Header("등장 조건")]
    [Tooltip("이 조건을 통과해야 상호작용할 수 있다. 비어 있으면 항상 가능. 예: minDay = 4 (4일차부터 등장)")]
    public StoryCondition availability = new StoryCondition();

    [Tooltip("한 번 끝내면 다시는 상호작용할 수 없다. 이벤트성 NPC 에 켠다. 꺼 두면 몇 번이든 말을 걸 수 있다")]
    public bool oneTimeOnly = false;

    [Tooltip("켜면 상호작용할 수 없을 때 오브젝트를 비활성화한다. 아직 등장하지 않은 NPC 를 숨기는 용도")]
    public bool hideWhenUnavailable = false;

    // ---------------------------------------------------------------------------------
    //  대화
    // ---------------------------------------------------------------------------------
    [Header("대화 (조건에 맞는 첫 번째를 재생)")]
    [Tooltip("위에서 아래로 검사해 조건을 통과하는 첫 변주를 튼다. 마지막 변주는 조건을 비워 둘 것")]
    public List<DialogueVariant> variants = new List<DialogueVariant>();

    // ---------------------------------------------------------------------------------
    //  시간대
    // ---------------------------------------------------------------------------------
    [Header("시간대 소모")]
    [Tooltip("None = 시간 안 흐름 / Cumulative = N회 쌓이면 다음 시간대 / Instant = 즉시 다음 시간대")]
    public EExplorationConsumption consumption = EExplorationConsumption.Cumulative;

    // ---------------------------------------------------------------------------------
    //  끝났을 때의 부가 효과 (대화 안에서 Ink 로 처리해도 되고, 여기서 데이터로 걸어도 된다)
    // ---------------------------------------------------------------------------------
    [Header("끝났을 때")]
    [Tooltip("이 인물을 '오늘 만난 사람'으로 기록한다. 하루 마무리 이벤트 변주(베크만/베라)의 재료. 비워 두면 기록하지 않는다")]
    public string metCharacterId;

    [Tooltip("대화가 끝나면 획득하는 단서 ID. Ink 안에서 주고 싶으면 비워 두고 Ink 쪽에서 처리한다")]
    public List<string> cluesOnFinish = new List<string>();

    [Tooltip("대화가 끝나면 심는 플래그 ID. Ink 의 TriggerStoryFlag 와 같은 효과")]
    public List<string> flagsOnFinish = new List<string>();

    [Tooltip("대화가 끝난 뒤 호출. 연출, 사운드, 오브젝트 끄기 등을 인스펙터에서 연결한다")]
    public UnityEvent onFinished;

    // ---------------------------------------------------------------------------------
    //  입력 (임시)
    // ---------------------------------------------------------------------------------
    [Header("입력")]
    [Tooltip("켜면 Collider 를 마우스로 클릭했을 때 상호작용한다. 정식 입력 시스템이 붙기 전 테스트용. 정식 흐름은 외부에서 TryInteract() 를 부른다")]
    public bool interactOnClick = true;

    // 대화가 재생되는 동안 다시 눌리는 것을 막는다.
    private bool _isPlaying = false;

    // =================================================================================
    //  상태 조회
    // =================================================================================

    /// <summary>
    /// 지금 이 오브젝트와 상호작용할 수 있는가.
    /// 등장 조건, 1회성 완료 여부, 재생 중 여부를 모두 본다. 세이브가 없으면(테스트 씬) 조건은 통과로 친다.
    /// 하이라이트 표시나 커서 변경 같은 UI 가 이 값을 읽으면 된다.
    /// </summary>
    public bool IsAvailable => CanInteract(DataManager.Instance != null ? DataManager.Instance.CurrentSaveData : null);

    public bool CanInteract(GameSaveData save)
    {
        if (_isPlaying) return false;
        if (string.IsNullOrEmpty(interactionId)) return false;

        if (!availability.IsMet(save)) return false;

        if (oneTimeOnly && save != null && save.world.IsCompleted(interactionId)) return false;

        return true;
    }

    /// <summary>
    /// 이 오브젝트와 지금까지 몇 번 상호작용했는가. 연속 방문형 단서("1차 접촉 후 재방문") 판단에 쓴다.
    /// 변주 조건으로 쓰고 싶다면 Ink 쪽에 변수로 넘기거나, 1차 접촉 때 플래그를 심어 두는 쪽이 간단하다.
    /// </summary>
    public int VisitCount
    {
        get
        {
            GameSaveData save = DataManager.Instance != null ? DataManager.Instance.CurrentSaveData : null;
            return save != null ? save.world.GetInteractionCount(interactionId) : 0;
        }
    }

    // =================================================================================
    //  진입점
    // =================================================================================

    private void Start()
    {
        RefreshVisibility();
    }

    /// <summary>
    /// hideWhenUnavailable 이 켜져 있으면 등장 조건에 따라 오브젝트를 켜고 끈다.
    /// 시간대가 바뀌거나 단서를 얻은 뒤에 맵 쪽 코드가 모든 Interactable 에 대해 다시 불러 주면 된다.
    /// </summary>
    public void RefreshVisibility()
    {
        if (!hideWhenUnavailable) return;
        if (_isPlaying) return;

        bool available = IsAvailable;
        if (gameObject.activeSelf != available)
            gameObject.SetActive(available);
    }

    /// <summary>
    /// 테스트용 클릭 입력. Collider 가 있어야 동작한다. interactOnClick 이 꺼져 있으면 무시.
    /// </summary>
    private void OnMouseDown()
    {
        if (!interactOnClick) return;
        if (InputManager.IsPointerOverUI()) return;   // UI 위를 클릭한 경우는 무시
        TryInteract();
    }

    /// <summary>
    /// 상호작용을 시도한다. 플레이어 입력 코드(E 키, 클릭 등)가 이 함수를 부른다.
    /// 조건이 안 맞으면 아무 일도 하지 않고 false 를 돌려준다.
    /// </summary>
    public bool TryInteract()
    {
        GameSaveData save = DataManager.Instance != null ? DataManager.Instance.CurrentSaveData : null;

        if (!CanInteract(save))
            return false;

        DialogueData dialogue = PickDialogue(save);
        if (dialogue == null)
        {
            Debug.LogWarning($"[ExplorationInteractable] {interactionId}: 조건에 맞는 대화 변주가 없습니다. variants 의 마지막 항목은 조건을 비워 두세요.", this);
            return false;
        }

        _isPlaying = true;

        DialogueManager dm = DialogueManager.Instance;
        dm.OnDialogueEnd = OnDialogueFinished;   // 대화가 끝나면 아래 OnDialogueFinished 가 불린다
        dm.SetDialogue(dialogue);
        dm.PlayDialogue();
        return true;
    }

    /// <summary>
    /// variants 를 위에서 아래로 검사해 조건을 통과하는 첫 번째 대화를 고른다. 없으면 null.
    /// </summary>
    private DialogueData PickDialogue(GameSaveData save)
    {
        foreach (DialogueVariant variant in variants)
        {
            if (variant == null || variant.dialogue == null) continue;
            if (variant.condition == null || variant.condition.IsMet(save))
                return variant.dialogue;
        }
        return null;
    }

    // =================================================================================
    //  종료 처리
    // =================================================================================

    /// <summary>
    /// 대화가 정상 종료됐을 때 DialogueManager 가 부른다.
    /// (InterruptDialogue 로 강제 중단된 경우에는 불리지 않으므로 _isPlaying 이 남을 수 있다.
    ///  그 경우를 대비해 맵 쪽에서 ResetPlaying() 을 불러 주거나, 씬 전환으로 오브젝트가 사라지게 둔다)
    /// </summary>
    private void OnDialogueFinished()
    {
        _isPlaying = false;

        DataManager data = DataManager.Instance;
        GameSaveData save = data != null ? data.CurrentSaveData : null;

        // 1) 세이브에 남기는 기록. 세이브가 없는 테스트 씬이면 건너뛴다.
        if (save != null)
        {
            if (oneTimeOnly) save.world.MarkCompleted(interactionId);

            if (!string.IsNullOrEmpty(metCharacterId) && !save.world.metToday.Contains(metCharacterId))
                save.world.metToday.Add(metCharacterId);

            foreach (string clue in cluesOnFinish) data.AddClue(clue);
            foreach (string flag in flagsOnFinish) data.TriggerStoryFlag(flag);
        }

        // 2) 시간대 소모를 StoryDirector 에 알린다.
        NotifyDirector(save);

        // 3) 인스펙터에 연결된 후처리.
        onFinished?.Invoke();

        // 4) 1회성이었다면 이제 조건이 바뀌었으니 숨김 여부를 다시 본다.
        RefreshVisibility();
    }

    /// <summary>
    /// 소모 방식에 따라 StoryDirector 에 상호작용을 등록한다.
    ///   None       : 횟수만 세이브에 기록하고 시간은 흐르지 않는다.
    ///   Cumulative : StoryDirector 가 횟수를 세어 N회째에 시간대를 끝낸다.
    ///   Instant    : StoryDirector 가 즉시 시간대를 끝낸다.
    /// StoryDirector 가 없거나(테스트 씬) 자유 탐색 중이 아니면 시간은 건드리지 않고 경고만 남긴다.
    /// </summary>
    private void NotifyDirector(GameSaveData save)
    {
        // Singleton.Instance 는 없으면 빈 오브젝트를 만들어 버리므로, 있는지만 조용히 찾는다.
        StoryDirector director = FindAnyObjectByType<StoryDirector>();

        if (consumption == EExplorationConsumption.None || director == null || !director.IsExploring)
        {
            // 시간은 흐르지 않지만 "몇 번 만났나"는 남겨 둔다. (재방문 판단용)
            save?.world.IncrementInteraction(interactionId);

            if (consumption != EExplorationConsumption.None)
                Debug.LogWarning($"[ExplorationInteractable] {interactionId}: 자유 탐색 중이 아니라 시간대를 소모하지 않았습니다.", this);
            return;
        }

        // RegisterExplorationAction 이 횟수 기록과 시간대 소모를 함께 처리한다.
        director.RegisterExplorationAction(interactionId, isInstant: consumption == EExplorationConsumption.Instant);
    }

    /// <summary>
    /// 대화가 강제 중단돼 _isPlaying 이 남았을 때 바깥에서 풀어 주는 용도.
    /// </summary>
    public void ResetPlaying() => _isPlaying = false;

    // =================================================================================
    //  에디터 검증
    // =================================================================================

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(interactionId))
            Debug.LogWarning($"[ExplorationInteractable] {name}: interactionId 가 비어 있습니다. 세이브에 기록할 수 없습니다.", this);

        if (variants.Count == 0)
            Debug.LogWarning($"[ExplorationInteractable] {name}: 대화 변주가 하나도 없습니다.", this);
    }
}
