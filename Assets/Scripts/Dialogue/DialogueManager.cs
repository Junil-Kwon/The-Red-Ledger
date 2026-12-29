using System;
using System.Collections;
using System.Collections.Generic;
using Ink.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using TMPro;

public class DialogueManager : Singleton<DialogueManager>
{
    [Header("Ink")]
    //[SerializeField] private TextAsset _inkJSON;
    private DialogueData _dialogueData;
    private Story _story;
    
    [Header("Speaker UI Elements")]
    [SerializeField] private List<GameObject> _currentChoices = new List<GameObject>();
    private string _choiceButtonPrefabPath = "Assets/Prefabs/ChoiceButton.prefab";
    // Addressables 는 로드할 때마다 참조 카운트가 올라가므로 핸들을 한 번만 받아 재사용하고, OnDestroy 에서 해제한다.
    private AsyncOperationHandle<GameObject> _choiceButtonHandle;
    //[SerializeField] private GameObject choiceButtonPrefab;
    //[SerializeField] private Transform choiceContainer;

    // 지금 강조된 선택지의 번호. 없으면 -1. ("선택지 강조" 참고)
    private int _focusedChoice = -1;
    // 숫자 키로 강조했는가. 그럴 때만 Enter/Space 가 그 선택지를 고른다.
    private bool _isChoiceFocusedByKey = false;

    [Header("Choice Settings")]
    [Tooltip("선택지가 떠 있는 동안 화면을 어둡게 덮는 정도. 0 이면 어두워지지 않는다")]
    [Range(0f, 1f)] [SerializeField] private float _choiceDimAlpha = 0.4f;
    [Tooltip("선택지가 뜰 때 화면이 어두워지는 데 걸리는 시간(초)")]
    [SerializeField] private float _choiceDimInTime = 0.5f;
    [Tooltip("선택지를 고른 뒤 화면이 다시 밝아지는 데 걸리는 시간(초). 다 밝아진 뒤에 다음 대사가 나온다")]
    [SerializeField] private float _choiceDimOutTime = 0.5f;

    // 선택지가 떠 있는 동안 화면을 덮는 검은 막. 선택지를 처음 띄울 때 만든다. (ChoiceDim 참고)
    private ChoiceDim _choiceDim;
    private Coroutine _choiceDimFade;

    [Header("Dialogue Settings")]
    [SerializeField] private float _textSpeed = 0.05f;

    private int _textBoxIndex = 0;
    private static readonly Color _baseTextColor = Color.black;
    private Color _defaultTextColor = Color.black;
    private Color _nextTextColor = Color.clear;
    private string _processedText;
    private bool _isTyping = false;
    private bool _isWaitingForAdvance = false;
    private ETutorialPopupType? _pendingPopupAfterAdvance;

    // 진행 중인 이벤트(컷씬, 팝업) 개수. 0 보다 크면 대사 진행과 입력이 잠긴다.
    // bool 이 아니라 개수로 세는 이유: Ink 가 컷씬을 연달아 두 개 부르면(즉시 흰 화면 → 서서히 걷힘)
    // 첫 컷씬의 완료 콜백이 두 번째 컷씬이 끝나기 전에 잠금을 풀어 버린다. 개수로 세면 둘 다 끝나야 풀린다.
    private int _pendingEvents = 0;
    private bool _isEventPlaying => _pendingEvents > 0;

    private void BeginEvent() => _pendingEvents++;
    private void EndEvent() => _pendingEvents = Mathf.Max(0, _pendingEvents - 1);

    // Ink 의 ~Wait(초) 가 쌓아 둔 시간. 한 번의 Continue 안에서만 유효하다. (RunCue 참고)
    private float _cueDelay = 0f;
    private readonly List<Coroutine> _delayedCues = new List<Coroutine>();

    // 이번 Continue 에서 Ink 가 컷씬(PlayCutScene, ShowImage, HideImage)을 불렀는가.
    private bool _cutSceneRequested = false;

    /// <summary>
    /// 컷씬 같은 이벤트가 요청되어 준비/재생 중인가.
    /// Ink 첫 줄의 PlayCutScene 이 호출되는 순간 true 가 되고, 컷씬이 화면에 올라오면 false 로 돌아온다.
    /// LoadingSceneController 가 이 값을 보고 "컷씬이 준비될 때까지 로딩 화면을 걷지 않는다".
    /// </summary>
    public bool IsEventPlaying => _isEventPlaying;

    /// <summary>
    /// 대화가 재생 중인가. PlayDialogue 부터 EndDialogue 까지 true 다 (선택지를 고르는 동안에도 true).
    /// 탐색 파트가 이 값을 보고 대화 중에는 커서 이동과 상호작용을 잠그고, 대화창을 띄웠다 내린다.
    /// </summary>
    public bool IsDialoguePlaying { get; private set; }

    // PlayDialogue 직후, 아직 첫 줄을 읽기 전인가. 앞 대화가 남긴 컷씬을 걷을지 판단하는 데 쓴다.
    private bool _isAtDialogueStart = false;

    private Coroutine _dialogueCoroutine;
    public Action OnDialogueEnd; // 대화 종료 시 호출될 액션

    void OnEnable()
    {
        //SubscribeInput();
    }

    void OnDisable()
    {
        UnsubscribeInput();
    }

    protected override void Awake()
    {
        base.Awake();
        //_inkStatusManager = FindAnyObjectByType<InkStatusManager>();
    }
    
    void Start()
    {
        /*
        InitializeStory();

        for (int i = 0; i < _textBoxes.Count; i++)
        {
            Debug.Log($"{i}번째 말풍선 등록: {_textBoxes[i].name}");
            TextBoxRouter.RegisterTextBox(i, _textBoxes[i].GetComponentInChildren<ITextBoxTarget>(true));
        }

        StartDialogue();
        */
    }

    // =================== 입력 methods ===================
    private void SubscribeInput()
    {
        if (InputManager.Input == null) return;

        PlayActions.DialogueActions actions = InputManager.Input.Dialogue;
        actions.Click.performed += HandleClick;
        actions.Advance.performed += HandleAdvance;
        actions.Choice1.performed += HandleChoice1;
        actions.Choice2.performed += HandleChoice2;
        actions.Choice3.performed += HandleChoice3;
    }

    private void UnsubscribeInput()
    {
        if (InputManager.Input == null) return;

        PlayActions.DialogueActions actions = InputManager.Input.Dialogue;
        actions.Click.performed -= HandleClick;
        actions.Advance.performed -= HandleAdvance;
        actions.Choice1.performed -= HandleChoice1;
        actions.Choice2.performed -= HandleChoice2;
        actions.Choice3.performed -= HandleChoice3;
    }

    private void HandleClick(InputAction.CallbackContext ctx)
    {
        //Debug.Log("HandleClick called");

        if (InputManager.IsPointerOverUI() || _isEventPlaying)
            return; // UI 위에서 클릭한 경우 또는 이벤트 진행 중일 때 대화 진행 방지

        SkipLine();
    }

    private void HandleAdvance(InputAction.CallbackContext ctx)
    {
        if (_isEventPlaying)
            return; // 이벤트 진행 중일 때는 대사 넘기기 무시

        if (TryConfirmFocusedChoice())
            return; // 숫자 키로 강조해 둔 선택지를 골랐다

        SkipLine();
    }

    private void HandleChoice1(InputAction.CallbackContext ctx) => FocusChoiceByKey(0);
    private void HandleChoice2(InputAction.CallbackContext ctx) => FocusChoiceByKey(1);
    private void HandleChoice3(InputAction.CallbackContext ctx) => FocusChoiceByKey(2);

    // =================== 대화 시스템 methods ===================

    public void SetDialogue(DialogueData dialogueData)
    {
        if (dialogueData == null)
        {
            Debug.LogError("DialogueData가 null입니다. 대화를 시작할 수 없습니다.");
            return;
        }

        _dialogueData = dialogueData;
        InitializeStory(_dialogueData.inkJSON);

        /*
        ITextBoxTarget[] textBoxTargets = FindObjectsByType<MonoBehaviour>().OfType<ITextBoxTarget>().ToArray();
        Debug.Log($"발견된 ITextBoxTarget 개수: {textBoxTargets.Length}");
        //말풍선 구독
        for (int i = 0; i < textBoxTargets.Length; i++)
        {
            //Debug.Log($"{i}번째 말풍선 등록: {_textBoxes[i].name}");
            TextBoxRouter.RegisterTextBox(i, textBoxTargets[i]);
        }
        */
        
        TextMeshProUGUI textBox = GameObject.FindWithTag("DialogueTextBox")?.GetComponent<TextMeshProUGUI>();

        if (textBox != null)
        {
            // 맨 아래 기본 레이어에 씬의 대화창을 등록한다. (레이어를 새로 쌓지 않는 이유는 TextBoxRouter.BaseLayer 참고)
            TextBoxRouter.Instance.BaseLayer.Set(0, textBox);

            // 새 대화는 빈 대화창에서 시작한다. 앞 대화의 마지막 대사가 남아 있으면
            // 덮여 있던 화면이 걷히는 동안 그 대사가 먼저 드러난다.
            textBox.text = "";
        }
        else
        {
            Debug.LogWarning("TextBox 태그가 지정된 GameObject를 찾을 수 없습니다.");
            return;
        }

        PrepareScene(_dialogueData);
    }

    /// <summary>
    /// 대화에 맞춰 배경, 캐릭터, BGM 을 준비한다. 화면이 덮여 있는 동안 불려야 한다. (DialogueStage 참고)
    /// </summary>
    private void PrepareScene(DialogueData dialogueData)
    {
        if (DialogueStage.Current != null)
        {
            DialogueStage.Current.Apply(dialogueData);
        }
        else if (dialogueData.backgroundImage != null || dialogueData.characters.Count > 0)
        {
            Debug.LogWarning($"{dialogueData.name} 에 배경이나 캐릭터가 있지만 이 씬에는 DialogueStage 가 없어 표시하지 않습니다.", dialogueData);
        }

        // 비어 있으면 앞 대화의 BGM 을 그대로 이어 간다.
        if (!string.IsNullOrEmpty(dialogueData.bgmId))
        {
            SoundManager.Instance.PlayBGM(dialogueData.bgmId);
        }
    }

    private void InitFields()
    {
        _textBoxIndex = 0;
        _nextTextColor = Color.black;
    }

    // =================== 선택지 강조 ===================
    //
    //  아무것도 강조되지 않았으면 모든 선택지가 흐릿하다.
    //  선택지 하나가 "강조"되면 그 선택지만 또렷해지고, 나머지는 거의 알아볼 수 없게 더 흐려진다. (ChoiceTMPEffect)
    //
    //  강조하는 방법은 두 가지다.
    //    마우스 : 선택지 위에 올리면 강조, 벗어나면 풀림. 클릭하면 고른다.
    //    키보드 : 숫자 키(1, 2, 3)로 강조하고, Enter/Space 로 고른다. 숫자 키만으로는 고르지 않는다.
    //
    //  Enter/Space 는 숫자 키로 강조했을 때만 고른다. 대사를 넘기는 키와 같아서,
    //  마우스가 우연히 선택지 자리에 놓여 있을 때 대사를 넘기다 그대로 골라 버리는 일을 막는다.

    /// <summary>숫자 키로 선택지를 강조한다. 고르지는 않는다.</summary>
    void FocusChoiceByKey(int choiceIndex)
    {
        if (_isEventPlaying)
            return; // 이벤트 진행 중일 때는 선택지 입력 무시

        if (!IsChoiceShown(choiceIndex)) // 쿨타임이 있다면 수정 필요
            return; // 선택지가 떠 있지 않으면 입력 무시

        SetChoiceFocus(choiceIndex, byKey: true);
    }

    /// <summary>숫자 키로 강조해 둔 선택지가 있으면 고른다. 골랐으면 true.</summary>
    bool TryConfirmFocusedChoice()
    {
        if (!_isChoiceFocusedByKey || !IsChoiceShown(_focusedChoice))
            return false;

        _currentChoices[_focusedChoice].GetComponent<Button>().onClick.Invoke(); // 해당 선택지 버튼의 클릭 이벤트 강제 호출
        return true;
    }

    /// <summary>선택지 위로 마우스가 올라오거나 벗어났을 때. (ChoiceButton.OnHoverChanged)</summary>
    void HandleChoiceHover(int choiceIndex, bool isHovered)
    {
        if (isHovered)
        {
            SetChoiceFocus(choiceIndex, byKey: false);
        }
        else if (_focusedChoice == choiceIndex && !_isChoiceFocusedByKey)
        {
            // 숫자 키로 강조한 선택지는 마우스가 벗어나도 풀지 않는다.
            SetChoiceFocus(-1, byKey: false);
        }
    }

    /// <summary>강조할 선택지를 바꾸고 모든 선택지의 모습을 맞춘다. -1 이면 강조를 푼다.</summary>
    void SetChoiceFocus(int choiceIndex, bool byKey, bool instant = false)
    {
        _focusedChoice = choiceIndex;
        _isChoiceFocusedByKey = byKey && choiceIndex >= 0;

        for (int i = 0; i < _currentChoices.Count; i++)
        {
            GameObject choice = _currentChoices[i];
            if (choice == null) continue;

            ChoiceTextState state = _focusedChoice < 0 ? ChoiceTextState.Idle
                : i == _focusedChoice ? ChoiceTextState.Focused
                : ChoiceTextState.PushedBack;
            choice.GetComponent<ChoiceButton>().SetState(state, instant);
        }
    }

    bool IsChoiceShown(int choiceIndex)
    {
        return choiceIndex >= 0
            && choiceIndex < _currentChoices.Count
            && _currentChoices[choiceIndex] != null
            && _currentChoices[choiceIndex].activeSelf;
    }

    void InitializeStory(TextAsset inkJSON)
    {
        if (inkJSON == null)
        {
            Debug.LogWarning("Ink JSON 파일이 할당되지 않았습니다.");
            _story = null;
            return;
        }
        _story = new Story(inkJSON.text);
        _story.onError += OnStoryError;
        BindExternalFunctions();
    }
    
    void OnStoryError(string message, Ink.ErrorType type)
    {
        if (type == Ink.ErrorType.Warning)
            Debug.LogWarning($"Ink Warning: {message}");
        else
            Debug.LogError($"Ink Error: {message}");
    }
    
    void BindExternalFunctions()
    {
        // 소리. ID 는 SoundTable 에셋에 등록된 것을 쓴다.
        //   PlayBGM  : 대화 도중에 배경음악을 바꾼다. (대화를 시작할 때의 곡은 DialogueData.bgmId)
        //   PlaySFX  : 한 번 나고 끝나는 소리
        //   PlayLoop : StopLoop 로 멈출 때까지 반복되는 소리. 멈추지 않고 대화가 끝나면 EndDialogue 가 멈춘다.
        _story.BindExternalFunction("PlayBGM", (string id) => {
            Debug.Log($"PlayBGM called with: {id}");
            RunCue(() => SoundManager.Instance.PlayBGM(id));
        });

        _story.BindExternalFunction("StopBGM", () => {
            Debug.Log("StopBGM called");
            RunCue(() => SoundManager.Instance.StopBGM());
        });

        _story.BindExternalFunction("PlaySFX", (string id) => {
            Debug.Log($"PlaySFX called with: {id}");
            RunCue(() => SoundManager.Instance.PlaySFX(id));
        });

        _story.BindExternalFunction("PlayLoop", (string id) => {
            Debug.Log($"PlayLoop called with: {id}");
            RunCue(() => SoundManager.Instance.PlayLoop(id));
        });

        _story.BindExternalFunction("StopLoop", (string id) => {
            Debug.Log($"StopLoop called with: {id}");
            RunCue(() => SoundManager.Instance.StopLoop(id));
        });

        // 뒤에 오는 소리와 컷씬, 다음 대사를 그만큼 늦춘다. 예) ~PlaySFX("DOOR_CLOSE") ~Wait(0.8) ~PlaySFX("LOCK_CLICK")
        _story.BindExternalFunction("Wait", (float seconds) => {
            if (seconds <= 0f) return;
            _cueDelay += seconds;
            RunCue(null); // 뒤에 아무것도 없어도 이 시간만큼은 대사 진행을 잠근다
        });

        // 화면을 덮고 걷는 페이드. 이름은 CutSceneType 에 있는 것을 쓴다. 예) ~PlayCutScene("FadeOutSTD")
        //
        // BindExternalFunction 의 lookaheadSafe 는 기본값(false)으로 둔다.
        //   Ink 는 대사 한 줄을 내보낸 직후 "다음 줄이 글루(<>)로 이어 붙는지" 확인하려고 뒤를 미리 읽는다(lookahead).
        //   true 면 그 미리 읽기 중에도 외부 함수를 실행해 버려서,
        //   "나는 특별하지 않다는 것을." 바로 뒤의 ~PlayCutScene("FadeInSTD") 가 대사가 화면에 뜨기도 전에 돌아간다.
        //   false 면 Ink 가 함수 호출 앞에서 멈추고, 플레이어가 대사를 넘긴 다음 Continue 에서 실행한다.
        _story.BindExternalFunction("PlayCutScene", (string cutSceneName) => {
            if (!Enum.TryParse(cutSceneName, true, out CutSceneType type))
            {
                Debug.LogError($"잘못된 컷씬 타입: {cutSceneName}");
                return;
            }

            _cutSceneRequested = true;
            BeginEvent();                                   // 동기 시점에 즉시 잠금
            RunCue(() => CutSceneManager.Instance.PlayCutScene(type, cutScene => {
                // 오버라이드가 있으면 그 색, 없으면(Hide 후 포함) 기본색으로 복원
                _defaultTextColor = cutScene?.DialogueTextColor ?? _baseTextColor;
                EndEvent();
            }));
        });
        
        // 직접 그린 그림을 화면에 띄우고 걷는다. ID 는 CutSceneImageTable 에셋에 등록된 것을 쓴다.
        // 이미 떠 있을 때 ShowImage 를 다시 부르면 그림만 서서히 바뀐다. 자세한 규칙은 ImageCutScene 참고.
        //   그림만     : ~ShowImage("A") ~Wait(2) ~HideImage()
        //   그림과 대사 : ~ShowImage("A") 다음에 평소처럼 대사를 쓴다
        _story.BindExternalFunction("ShowImage", (string id) => {
            Debug.Log($"ShowImage called with: {id}");
            _cutSceneRequested = true;
            BeginEvent();
            RunCue(() => CutSceneManager.Instance.ShowImage(id, EndEvent));
        });

        _story.BindExternalFunction("HideImage", () => {
            Debug.Log("HideImage called");
            _cutSceneRequested = true;
            BeginEvent();
            RunCue(() => CutSceneManager.Instance.HideImage(EndEvent));
        });

        // 심문 도중 캐릭터가 등장하고 퇴장한다. ID 는 캐릭터 프리팹에 적힌 것을 쓰며, DialogueData 의 출연진에 있어야 한다.
        //   예) ~ShowCharacter("YERKO")
        _story.BindExternalFunction("ShowCharacter", (string id) => {
            Debug.Log($"ShowCharacter called with: {id}");
            ChangeCharacter(id, true);
        });

        _story.BindExternalFunction("HideCharacter", (string id) => {
            Debug.Log($"HideCharacter called with: {id}");
            ChangeCharacter(id, false);
        });

        _story.BindExternalFunction("UpdateStatusRecoveryCount", (bool value) => {
            Debug.Log($"UpdateStatusRecoveryCount called with: {value}");
            InkStatusManager.Instance?.UpdateStatusRecoveryCount(value);
        });

        _story.BindExternalFunction("AddIntel", (int points) => {
            Debug.Log($"AddIntel called with: {points}");
            InkStatusManager.Instance?.AddIntel(points);
        });

        _story.BindExternalFunction("AddCreativeFlagCount", () => {
            Debug.Log("AddCreativeFlagCount called");
            InkStatusManager.Instance?.AddCreativeFlagCount();
        });

        // 플래그는 문자열 ID 그대로 저장한다. Ink 에서 새 플래그를 쓸 때 C# enum 을 고칠 필요가 없다.
        // 오타 검사는 enum 대신 에디터 검증(Red Ledger/Validate Story Data)과 플레이 로그로 잡는다.
        _story.BindExternalFunction("TriggerStoryFlag", (string flag) => {
            Debug.Log($"TriggerStoryFlag called with: {flag}");
            DataManager.Instance.TriggerStoryFlag(flag);
        });

        _story.BindExternalFunction("HasStoryFlag", (string flag) => {
            return DataManager.Instance.HasStoryFlag(flag);
        });

        _story.BindExternalFunction("GetObjectiveState", () => {
            return InkStatusManager.Instance?.GetObjectiveState();
        });

        _story.BindExternalFunction("GetIntelPoint", () => {
            return InkStatusManager.Instance?.GetIntelPoint() ?? 0;
        });

        // 브리핑. 심문이 끝난 뒤 피심문자 프로파일로 화면을 덮고 이 챕터의 도장을 찍는다.
        // 프로파일 그림의 ID 는 다른 컷씬 그림과 같이 CutSceneImageTable 에 등록된 것을 쓴다.
        //   예) ~ShowProfile("PROFILE_YERKO") ~StampProfile() 다음에 베크만의 반응 대사를 쓴다. 대사는 프로파일 위에 나온다.
        // 어떤 도장이 찍힐지는 Ink 가 정하지 않고 챕터 기록으로 판정한다. (StoryRules.StampOf)
        _story.BindExternalFunction("ShowProfile", (string id) => {
            Debug.Log($"ShowProfile called with: {id}");
            _cutSceneRequested = true;
            BeginEvent();
            RunCue(() => CutSceneManager.Instance.ShowProfile(id, EndEvent));
        });

        _story.BindExternalFunction("StampProfile", () => {
            Debug.Log("StampProfile called");
            _cutSceneRequested = true;
            BeginEvent();
            RunCue(() => CutSceneManager.Instance.StampProfile(StoryRules.StampOf(CurrentChapterRecord), EndEvent));
        });

        _story.BindExternalFunction("HideProfile", () => {
            Debug.Log("HideProfile called");
            _cutSceneRequested = true;
            BeginEvent();
            RunCue(() => CutSceneManager.Instance.HideProfile(EndEvent));
        });

        // 브리핑의 반응 대사를 가를 때 읽는 값. 심문 씬을 떠난 뒤에도, 불러온 뒤에도 같은 값이 나오도록 세이브에서 읽는다.
        //   GetLastObjectiveState : 방금 끝난 심문에서 포로의 마지막 상태. "GREEN" / "YELLOW" / "RED" (GetObjectiveState 와 같은 표기)
        //   GetChapterStamp       : 이 챕터에 찍힐 도장. "RED" / "BLACK" / "FADED"
        //   GetRedStampCount      : 지난 챕터까지 쌓인 붉은 도장 개수. 이 챕터의 도장은 브리핑이 끝나야 더해진다
        _story.BindExternalFunction("GetLastObjectiveState", () => {
            InterrogationRecord last = CurrentChapterRecord?.LastInterrogation;
            if (last == null) Debug.LogWarning("GetLastObjectiveState: 이 챕터에 끝낸 심문이 없습니다. GREEN 으로 답합니다.");
            return (last?.finalState ?? InkStatusManager.ObjectiveState.GREEN).ToString().ToUpper();
        });

        _story.BindExternalFunction("GetChapterStamp", () => {
            return StoryRules.StampOf(CurrentChapterRecord).ToString().ToUpper();
        });

        _story.BindExternalFunction("GetRedStampCount", () => {
            return StoryRules.CountStamps(DataManager.Instance.CurrentSaveData, EStamp.Red);
        });

        _story.BindExternalFunction("SetNextDialogue", (string key) => {
            Debug.Log($"다음 대화 키 지정: {key}");
            //_pendingNextDialogueKey = key;
        });
    }
    
    /// <summary>
    /// 지금 챕터의 기록. 아직 없으면 null. 읽기만 하는 쪽에서 쓴다 (GameSaveData.CurrentChapterRecord 는 없으면 빈 기록을 만들어 붙인다).
    /// </summary>
    private static ChapterRecord CurrentChapterRecord
    {
        get
        {
            GameSaveData save = DataManager.Instance.CurrentSaveData;
            return save?.FindChapterRecord(save.cursor.chapterId);
        }
    }

    /// <summary>캐릭터를 등장시키거나 퇴장시킨다. 끝날 때까지 다음 대사를 잠근다.</summary>
    private void ChangeCharacter(string id, bool onStage)
    {
        if (DialogueStage.Current == null)
        {
            Debug.LogError($"이 씬에는 DialogueStage 가 없어 캐릭터 {id} 을(를) 바꿀 수 없습니다.");
            return;
        }

        BeginEvent();
        RunCue(() => CutSceneManager.Instance.RunInOrder(DialogueStage.Current.ChangeCharacter(id, onStage), EndEvent));
    }

    /// <summary>
    /// Ink 가 부른 연출 하나를 실행한다. 앞에 ~Wait 가 있었으면 그 시간만큼 늦춘다.
    ///
    /// Ink 는 대사 한 줄이 나올 때까지 그 앞의 함수들을 한꺼번에 실행해 버리므로, Wait 로 Ink 자체를 멈출 수는 없다.
    /// 그래서 Wait 는 시간만 쌓아 두고, 그 뒤에 불린 연출들이 각자 쌓인 시간 뒤에 실행된다.
    /// 기다리는 동안에는 이벤트 잠금을 걸어 다음 대사와 입력을 막는다.
    /// </summary>
    private void RunCue(Action cue)
    {
        if (_cueDelay <= 0f)
        {
            cue?.Invoke();
            return;
        }

        BeginEvent();
        _delayedCues.Add(StartCoroutine(RunCueAfter(_cueDelay, cue)));
    }

    private IEnumerator RunCueAfter(float delay, Action cue)
    {
        yield return new WaitForSeconds(delay);
        cue?.Invoke();
        EndEvent();
    }

    public void PlayDialogue()
    {
        if (_story == null)
        {
            Debug.LogWarning("Ink 스토리가 초기화되지 않았습니다. 대화를 시작할 수 없습니다.");
            return;
        }
        //_playerSpeechPanel.SetActive(true);
        SubscribeInput();
        
        IsDialoguePlaying = true;
        _isAtDialogueStart = true;
        _dialogueCoroutine = StartCoroutine(ContinueStory());
    }
    
    IEnumerator ContinueStory()
    {
        // 텍스트 출력
        while (_story.canContinue)
        {
            _cutSceneRequested = false;
            _cueDelay = 0f;
            _delayedCues.Clear(); // 앞줄의 연출은 이벤트 잠금이 풀리기 전에 모두 끝났다

            string text = _story.Continue();
            _processedText = text.Trim();

            ProcessTags(_story.currentTags);

            // 이 대화의 첫 줄을 막 읽었다. Ink 가 첫 대사 전에 PlayCutScene 을 불렀다면 방금의 Continue 안에서 실행됐다.
            //   불렀다   → 이 대화가 화면을 직접 다룬다 (앞 대화가 덮어 둔 화면을 이어받는 경우 포함). 손대지 않는다.
            //   안 불렀다 → 앞 대화가 남긴 컷씬이 있으면 걷고 나서 첫 대사를 시작한다.
            if (_isAtDialogueStart)
            {
                _isAtDialogueStart = false;
                if (!_cutSceneRequested) ReleaseLeftoverCutScenes();
            }
            
            yield return null;
            yield return new WaitUntil(() => _isEventPlaying == false); // 대기 시간 적용 여부 확인

            // 빈 문자열(엔터 등)일 경우 클릭 대기를 건너뛰고 바로 다음으로 진행
            if (string.IsNullOrEmpty(_processedText))
            {
                continue; 
            }

            // 타이핑 시작
            // 타이핑이 끝날 때까지  대기
            yield return StartCoroutine(TypeText(_processedText));

            _isWaitingForAdvance = true;
            yield return new WaitUntil(() => !_isWaitingForAdvance && !_isEventPlaying); // 대기 시간 적용 여부 확인
        }
        
        // 대사 한 줄 없이 곧바로 선택지로 시작하는 대화도 남은 컷씬은 걷고 시작한다.
        if (_isAtDialogueStart)
        {
            _isAtDialogueStart = false;
            ReleaseLeftoverCutScenes();
            yield return new WaitUntil(() => _isEventPlaying == false);
        }

        // 선택지 표시
        bool choicesAvailable = DisplayChoices();

        if (!choicesAvailable)
        {
            EndDialogue();
        }
    }

    /// <summary>
    /// 앞 대화가 남긴 화면 상태를 정리한다. 새 대화가 컷씬을 직접 다루지 않고 시작할 때 불린다.
    ///   - 글자색 : 컷씬이 바꿔 둔 기본 글자색을 원래대로. (씬이 바뀌어 컷씬은 사라졌는데 색만 남는 경우도 여기서 풀린다)
    ///   - 컷씬   : 화면에 남아 있으면 서서히 걷는다. 다 걷힐 때까지 대사 진행과 입력을 잠근다.
    /// 왜 대화가 끝날 때가 아니라 시작할 때 하는지는 CutSceneManager 의 "대화 경계에서의 정리" 주석 참고.
    /// </summary>
    private void ReleaseLeftoverCutScenes()
    {
        _defaultTextColor = _baseTextColor;

        if (!CutSceneManager.HasShowingCutScene) return;

        BeginEvent();
        CutSceneManager.Instance.DismissAllInOrder(EndEvent); // 첫 줄에서 부른 캐릭터 등장이 있으면 그것부터 끝낸다
    }

    void SkipLine()
    {
        if (_isTyping)
        {
            CompleteTypingText();
        }
        else if (_isWaitingForAdvance)
        {
            _isWaitingForAdvance = false;

            if (_pendingPopupAfterAdvance.HasValue)
            {
                ETutorialPopupType popupType = _pendingPopupAfterAdvance.Value;
                _pendingPopupAfterAdvance = null;
                BeginEvent();
                TutorialPopupManager.Instance.ShowPopup(popupType, OnPopupClosed);
            }
        }
    }

    private void CompleteTypingText()
    {
        TextMeshProUGUI target = TextBoxRouter.Instance.GetTextBox(_textBoxIndex);
        if (target != null)
        {
            target.text = _processedText;
            target.ForceMeshUpdate();
            target.maxVisibleCharacters = target.textInfo.characterCount;
        }

        _isTyping = false;
        _textBoxIndex = 0;
        _nextTextColor = Color.clear;
    }

    IEnumerator TypeText(string text)
    {
        _isTyping = true;

        //ITextBoxTarget target = TextBoxRouter.GetTextBox(_speakerIndex);
        TextMeshProUGUI target = TextBoxRouter.Instance.GetTextBox(_textBoxIndex);
        if (target == null)
        {
            Debug.LogError($"textBox {_textBoxIndex}에 등록된 텍스트박스가 없습니다.");
            _isTyping = false;
            yield break;
        }

        //target.BubbleInit();
        target.text = text;
        target.ForceMeshUpdate();
        target.maxVisibleCharacters = 0;
        if (_nextTextColor == Color.clear) 
        {
            //target.SetTextColor(_defaultTextColor); // 기본 색상 설정
            target.color = _defaultTextColor; // 기본 색상 설정
        }
        else 
        {
            //target.SetTextColor(_nextTextColor);
            target.color = _nextTextColor;
            _nextTextColor = Color.clear; // 텍스트 색상 초기화
        }

        int totalVisibleCharacters = target.textInfo.characterCount;
        for (int i = 0; i <= totalVisibleCharacters; i++)
        {
            target.maxVisibleCharacters = i;

            // 설정의 텍스트 출력 속도(배율)를 글자마다 읽는다. 출력 도중에 설정을 바꿔도 바로 반영된다.
            DataManager data = DataManager.Instance;   // 게임 종료 중에는 null
            float speedScale = data != null ? data.CurrentSettings.TextSpeedScale : 1f;
            yield return new WaitForSeconds(_textSpeed / speedScale);

            if (!_isTyping)
            {
                yield break;
            }
        }
        _isTyping = false;
        _textBoxIndex = 0; // 스피커 인덱스 초기화
        _nextTextColor = Color.clear; // 텍스트 색상 초기화
    }
    
    void ProcessTags(List<string> tags)
    {
        if (tags == null) return;

        foreach (string tag in tags)
        {
            string[] parts = tag.Split(':');
            if (parts.Length == 2)
            {
                string key = parts[0].Trim();
                string value = parts[1].Trim();
                
                // 태그 처리 로직
                HandleTag(key, value);
            }
        }
    }
    
    void HandleTag(string key, string value)
    {
        switch (key)
        {
            case "speaker":
                // 화자 변경
                //_speakerIndex = int.Parse(value);
                _textBoxIndex = 0; // 현재는 단일 말풍선만 사용하므로 항상 0으로 설정
                break;
            case "name":
                // 화자 이름 변경
                break;
            case "emotion":
                // 표정 변경
                break;
            case "language":
                // 대사 색상 변경
                switch(value)
                {
                    case "Osten":
                        _nextTextColor = Color.red;
                        break;
                    case "Valeska":
                        _nextTextColor = Color.blue;
                        break;
                    default:
                        _nextTextColor = Color.clear;
                        break;
                }
                break;
            case "popupAfter":
                // 현재 대사를 출력한 뒤 다음 입력에서 팝업 표시
                if (Enum.TryParse(value, true, out ETutorialPopupType popupAfterType))
                {
                    _pendingPopupAfterAdvance = popupAfterType;
                }
                else
                {
                    Debug.LogWarning($"알 수 없는 팝업 타입: {value}");
                }
                break;
            default:
                Debug.LogWarning($"알 수 없는 태그: {key}:{value}");
                break;
        }
    }
    
    bool DisplayChoices()
    {
        //ClearChoices();
        if (!EnsureChoiceButtons(_story.currentChoices.Count))
        {
            return false;
        }

        // 새 선택지는 아무것도 강조되지 않은 채로 뜬다. 지난 선택지에서 밀려나 있던 모습이 남지 않게 바로 되돌린다.
        SetChoiceFocus(-1, byKey: false, instant: true);

        foreach (Choice choice in _story.currentChoices)
        {
            int choiceIndex = choice.index;
            //GameObject choiceButton = Instantiate(choiceButtonPrefab, choiceContainer);
            // NOTE: 버튼이 3개를 넘지 않는다는 가정하의 코드
            ProcessTags(choice.tags);

            ChoiceButton choicebtn = _currentChoices[choiceIndex].GetComponent<ChoiceButton>();
            choicebtn.gameObject.SetActive(true);

            choicebtn.SetText(choice.text);
            // language 태그가 있으면 그 언어의 색으로, 없으면 프리팹의 원래 색으로 보여 준다.
            // (_nextTextColor 가 Color.clear 인 채로 칠하면 글자가 투명해져 보이지 않는다)
            if (_nextTextColor == Color.clear) choicebtn.ResetTextColor();
            else choicebtn.SetTextColor(_nextTextColor);

            choicebtn.GetComponent<Button>().onClick.AddListener(() => {
                OnChoiceSelected(choiceIndex);
            });
            choicebtn.OnHoverChanged = isHovered => HandleChoiceHover(choiceIndex, isHovered);

            //currentChoices.Add(choiceButton);
            
            _nextTextColor = Color.clear; // 선택지 색상 초기화
        }

        if (_story.currentChoices.Count == 0) return false;

        FadeChoiceDim(_choiceDimAlpha, _choiceDimInTime); // 선택지와 함께 화면이 서서히 어두워진다
        return true;
    }

    /// <summary>
    /// 화면을 덮는 막의 농도를 서서히 바꾼다. 돌고 있던 전환은 멈추고 지금 농도에서 이어 간다.
    /// 끝날 때까지 기다리려면 돌려받은 코루틴을 yield return 한다.
    /// </summary>
    private Coroutine FadeChoiceDim(float alpha, float duration)
    {
        if (_choiceDimFade != null) StopCoroutine(_choiceDimFade);
        _choiceDimFade = null;

        if (_choiceDim == null) return null;

        _choiceDim.FitToScreen();
        _choiceDimFade = StartCoroutine(_choiceDim.FadeTo(alpha, duration));
        return _choiceDimFade;
    }

    private bool EnsureChoiceButtons(int requiredCount)
    {
        GameObject choiceContainer = GameObject.Find("PlayerChoices");

        if (choiceContainer == null)
        {
            Debug.LogError("PlayerChoices GameObject를 찾을 수 없습니다.");
            return false;
        }

        RaiseChoicesAboveImage(choiceContainer);

        // 씬이 바뀌면 막도 함께 사라지므로, 없으면 이 씬의 컨테이너에 새로 만든다.
        if (_choiceDim == null) 
        {
            _choiceDim = ChoiceDim.Create(choiceContainer.transform);
            _currentChoices.Clear(); // 씬이 바뀌면 기존 선택지 버튼은 모두 사라진다->MissingReferenceException 방지
        }

        // 현재 선택지 버튼 수가 부족하면 새로 생성
        if (_currentChoices.Count < requiredCount && !_choiceButtonHandle.IsValid())
        {
            // 씬이 바뀌어도 핸들은 유지해 참조 카운트 누수를 막고, 인스턴스만 다시 만든다.
            _choiceButtonHandle = Addressables.LoadAssetAsync<GameObject>(_choiceButtonPrefabPath);
            _choiceButtonHandle.WaitForCompletion();
        }

        while (_currentChoices.Count < requiredCount)
        {
            GameObject newChoiceButton = Instantiate(_choiceButtonHandle.Result, choiceContainer.transform); // 새로 생성된 버튼
            newChoiceButton.SetActive(false); // 초기에는 비활성화

            _currentChoices.Add(newChoiceButton);
        }

        return true;
    }

    // 이미지 컷씬(10)보다 위, 페이드(20)보다 아래.
    private const int ChoiceSortingOrder = 15;

    /// <summary>
    /// 선택지가 이미지 컷씬 위에 보이고 눌리게 한다. 선택지는 대화창과 같은 캔버스에 있어 그대로 두면 그림에 가려진다.
    /// 씬마다 따로 설정하지 않아도 되도록, 전용 캔버스가 없으면 여기서 붙인다.
    /// </summary>
    private static void RaiseChoicesAboveImage(GameObject choiceContainer)
    {
        if (choiceContainer.GetComponent<Canvas>() != null) return;

        Canvas parentCanvas = choiceContainer.GetComponentInParent<Canvas>();
        Canvas canvas = choiceContainer.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = ChoiceSortingOrder;
        if (parentCanvas != null) canvas.additionalShaderChannels = parentCanvas.additionalShaderChannels; // TMP 글자에 필요

        choiceContainer.AddComponent<GraphicRaycaster>(); // 캔버스가 나뉘면 클릭 판정도 따로 있어야 한다
    }

    private void OnPopupClosed()
    {
        EndEvent(); // 다시 클릭으로 대사 진행 가능

        SkipLine();
    }
    
    void OnChoiceSelected(int choiceIndex)
    {
        _isWaitingForAdvance = false;
        _story.ChooseChoiceIndex(choiceIndex);
        ClearChoices();

        // InterruptDialogue 가 멈출 수 있게 _dialogueCoroutine 에 담아 둔다.
        _dialogueCoroutine = StartCoroutine(ContinueAfterChoice());
    }

    /// <summary>선택지를 고른 뒤. 어두워졌던 화면이 다 밝아지고 나서 다음 대사를 이어 간다.</summary>
    IEnumerator ContinueAfterChoice()
    {
        BeginEvent(); // 밝아지는 동안에는 입력을 받지 않는다
        yield return FadeChoiceDim(0f, _choiceDimOutTime);
        EndEvent();

        yield return ContinueStory();
    }
    
    void ClearChoices()
    {
        foreach (GameObject choice in _currentChoices)
        {
            if (choice == null) continue;
            
            //Destroy(choice);
            choice.SetActive(false);
            choice.GetComponent<Button>().onClick.RemoveAllListeners();
            choice.GetComponent<ChoiceButton>().OnHoverChanged = null;
        }
        //currentChoices.Clear();

        _focusedChoice = -1;
        _isChoiceFocusedByKey = false;
    }
    
    void EndDialogue(bool endedNormally = true)
    {
        Debug.Log($"대화 종료 (콜백 호출: {endedNormally})");

        UnsubscribeInput();

        // 루프 소리는 그 대화의 것이다. Ink 가 StopLoop 를 빠뜨려도 다음 대화까지 이어지지 않게 한다.
        // 콜백 안에서 다음 대화가 루프를 새로 켤 수 있으므로 콜백보다 먼저 멈춘다.
        SoundManager.Instance.StopAllLoops();
        
        // 콜백을 먼저 꺼내고 필드를 비운 뒤에 호출한다.
        // 콜백 안에서 곧바로 다음 대화를 시작하며 OnDialogueEnd 에 새 콜백을 꽂는 경우가 있는데
        // (StoryDirector 가 같은 씬에서 다음 항목을 틀 때, 탐색 NPC 가 시간대를 끝낼 때),
        // 호출 뒤에 null 을 대입하면 그 새 콜백이 지워져 다음 대화가 끝나도 진행이 멈춘다.
        Action onEnd = OnDialogueEnd;
        OnDialogueEnd = null;

        // 콜백보다 먼저 내린다. 콜백 안에서 다음 대화를 바로 시작하면 PlayDialogue 가 다시 true 로 올린다.
        IsDialoguePlaying = false;

        if (endedNormally) onEnd?.Invoke(); // 대화 종료 시 액션 호출
    }

    // 외부에서 "지금 대화를 강제로 멈춰야 한다"고 판단될 때 호출하는 진입점
    public void InterruptDialogue()
    {
        if (_dialogueCoroutine != null)
            StopCoroutine(_dialogueCoroutine);
        /*
        if (_isTyping)
            StopAllCoroutines(); // TypeText 등 하위 코루틴까지 정리하고 싶다면
        */
        _isTyping = false;
        _isWaitingForAdvance = false;
        _pendingPopupAfterAdvance = null;

        foreach (Coroutine cue in _delayedCues)
        {
            if (cue != null) StopCoroutine(cue); // Wait 뒤에 예약된 연출이 나중에 실행되지 않게 한다
        }
        _delayedCues.Clear();

        _pendingEvents = 0;   // 강제 중단이므로 남아 있던 이벤트 잠금을 전부 푼다
        ClearChoices();

        // 선택지가 떠 있던 중이었다면 어두워진 화면을 바로 되돌린다.
        if (_choiceDimFade != null) StopCoroutine(_choiceDimFade);
        _choiceDimFade = null;
        if (_choiceDim != null) _choiceDim.Alpha = 0f;

        EndDialogue(endedNormally: false); // 액션은 호출하지 않고 구독만 정리
    }
    
    public void JumpToKnot(string knotName)
    {
        _isWaitingForAdvance = false;
        _story.ChoosePathString(knotName);
        StartCoroutine(ContinueStory());
    }

    protected override void OnDestroy()
    {
        // 캐싱해 둔 선택지 프리팹 핸들이 유효할 때만 1회 해제해 Addressables 누수를 막는다.
        if (_choiceButtonHandle.IsValid())
        {
            Addressables.Release(_choiceButtonHandle);
        }

        base.OnDestroy();
    }
}
