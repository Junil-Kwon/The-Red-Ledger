using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;
using PrimeTween;

/// <summary>
/// 시스템(튜토리얼) 팝업의 종류. 팝업의 정체는 이 enum 하나로만 정의한다.
///
///  - Ink 에서는 태그 "# popupAfter: ImmedDetected" 처럼 이 이름으로 띄운다 (DialogueManager.HandleTag).
///  - "게임 전체 1회" 규칙도 이 이름 문자열을 세이브(Ledger.oneTimePopupsShown)에 적어 처리한다.
///    그래서 항목 이름을 바꾸면 기존 세이브의 "이미 봤음" 기록과 Ink 태그가 함께 깨진다. 이름은 한 번 정하면 유지할 것.
///  - 순서를 바꾸거나 중간에 끼워 넣는 것은 괜찮다 (정수가 아니라 이름으로 저장하므로).
/// </summary>
public enum ETutorialPopupType
{
    /// <summary>첫 심문 안내. 직역/의역/창역 설명 (문서 2. 핵심 선택 시스템)</summary>
    FirstInterrogation,

    /// <summary>즉시 발각 나레이션. 최초 1회 (문서 5. 즉시 발각 시스템 나레이션)</summary>
    ImmedDetected,

    /// <summary>
    /// 탐색 기반 창역 안내. 탐색에서 모은 단서로 창역을 처음 활성화할 때 게임 전체 1회
    /// (문서 7. 탐색 기반 창역 시스템 → 시스템 팝업). 옛 이름 FlagCreatTrans.
    /// </summary>
    ExplorationCreativeIntro,
}

public class TutorialPopupManager : MonoBehaviour
{
    /// <summary>
    /// 게임 전체에서 딱 한 번만 뜨는 팝업. 여기 포함된 종류는 ShowPopup 이 세이브를 확인해
    /// 이미 본 것이면 띄우지 않고 콜백만 바로 부른다. 새 팝업을 추가할 때 1회성이면 여기에도 넣는다.
    /// </summary>
    private static readonly HashSet<ETutorialPopupType> _showOnce = new HashSet<ETutorialPopupType>
    {
        ETutorialPopupType.FirstInterrogation,
        ETutorialPopupType.ImmedDetected,
        ETutorialPopupType.ExplorationCreativeIntro,
    };

    [Header("UI References")]
    [SerializeField] private Image _outerBackground; // 팝업 배경 이미지
    [SerializeField] private GameObject _popupUI;
    private TextMeshProUGUI _popupText; // 팝업 텍스트 컴포넌트
    
    [Header("Settings")]
    private float _typingSpeed = 0.05f; // 글자 출력 속도
    private float _outerBGAlpha = 220 / 255f; // 배경 투명도 (0~1)
    private float _textBoxLocationY = -260f; // 텍스트 박스 위치 Y 좌표

    private Action _onPopupCloseCallback;
    private string[] _sentences;
    private int _currentSentenceIndex = 0;
    
    private bool _isOpen = false; // 팝업이 화면에 떠 있는지 (나타나고 사라지는 연출 포함)
    private bool _isTyping = false; // 현재 텍스트 연출 중인지 체크
    private Coroutine _typingCoroutine;

    private static TutorialPopupManager _instance;

    /// <summary>팝업이 떠 있는가. Instance 와 달리 매니저가 없는 씬에서 새로 만들지 않는다.</summary>
    public static bool IsPopupOpen => _instance != null && _instance._isOpen;

    public static TutorialPopupManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<TutorialPopupManager>();
                if (_instance == null)
                {
                    Debug.Log("TutorialPopupManager가 씬에 없습니다. 새로 생성합니다.");
                    _instance = new GameObject("TutorialPopupManager").AddComponent<TutorialPopupManager>();
                }
            }
            return _instance;
        }
    }

    // ---------------------------------------------------------------------------------
    //  문장 데이터
    //
    //  팝업 문장은 코드에 두지 않고 Localization 문자열 테이블 "Tutorial" 에서 읽는다.
    //    키 규칙 : "{ETutorialPopupType 이름}.{순번}"   예) ImmedDetected.1, ImmedDetected.2 ...
    //    순번은 1 부터 시작하고, 없는 순번을 만나면 그 팝업의 문장이 끝난 것으로 본다.
    //  문구 편집은 Window > Asset Management > Localization Tables 에서 한다. 코드 수정과 재컴파일이 필요 없다.
    //  <color=...> 같은 리치 텍스트 태그는 테이블 값 안에 그대로 쓸 수 있다.
    //
    //  현재 언어에 값이 없으면(예: en 열이 비어 있음) 프로젝트 기본 언어(ko)의 값으로 폴백한다.
    //  Localization 설정에 기대지 않고 여기서 직접 두 테이블을 보므로, 설정이 바뀌어도 팝업이 빈 채로 뜨지 않는다.
    // ---------------------------------------------------------------------------------
    private const string TableName = "Tutorial";
    private const int MaxSentencesPerPopup = 64;   // 무한 루프 방지용 상한

    /// <summary>
    /// 테이블에서 해당 팝업의 문장들을 순번대로 모아 돌려준다. 하나도 없으면 빈 배열.
    /// </summary>
    private static string[] LoadSentences(ETutorialPopupType type)
    {
        StringTable current = LocalizationSettings.StringDatabase.GetTable(TableName);
        StringTable fallback = null;
        Locale projectLocale = LocalizationSettings.ProjectLocale;
        if (projectLocale != null && (current == null || current.LocaleIdentifier != projectLocale.Identifier))
            fallback = LocalizationSettings.StringDatabase.GetTable(TableName, projectLocale);

        var sentences = new List<string>();
        for (int i = 1; i <= MaxSentencesPerPopup; i++)
        {
            string key = $"{type}.{i}";
            string value = GetValue(current, key) ?? GetValue(fallback, key);
            if (value == null) break;                 // 다음 순번이 없다 → 끝
            sentences.Add(value);
        }
        return sentences.ToArray();
    }

    /// <summary>테이블에서 키의 값을 읽는다. 테이블이 없거나, 항목이 없거나, 값이 비어 있으면 null.</summary>
    private static string GetValue(StringTable table, string key)
    {
        if (table == null) return null;
        StringTableEntry entry = table.GetEntry(key);
        if (entry == null || string.IsNullOrEmpty(entry.Value)) return null;
        return entry.GetLocalizedString();   // Smart String 이면 여기서 처리된다
    }

    public void ShowPopup(ETutorialPopupType type, Action onCloseCallback = null)
    {
        // 1회성 팝업이면 세이브에 "봤음"을 적으면서 확인한다. 이미 봤으면 띄우지 않고 닫힘 콜백만 바로 부른다.
        // (호출한 쪽은 팝업이 떴다 닫힌 것과 똑같이 진행된다. DialogueManager 는 이 콜백으로 잠금을 푼다)
        // 세이브가 없는 테스트 씬에서는 DataManager 가 항상 true 를 돌려주므로 매번 뜬다.
        if (_showOnce.Contains(type) && !DataManager.Instance.TryConsumeOneTimePopup(type.ToString()))
        {
            Debug.Log($"[TutorialPopupManager] {type} 은(는) 이미 본 팝업이라 건너뜁니다.");
            onCloseCallback?.Invoke();
            return;
        }

        _sentences = LoadSentences(type);
        if (_sentences.Length == 0)
        {
            Debug.LogWarning($"[TutorialPopupManager] 테이블 {TableName} 에 {type}.1 항목이 없습니다. 팝업을 건너뜁니다.");
            onCloseCallback?.Invoke();   // 문장이 없어도 호출한 쪽이 영원히 잠기지 않게 한다
            return;
        }
        
        _isOpen = true;
        _outerBackground.gameObject.SetActive(true);
        _popupUI.SetActive(true);

        var showSequence = Sequence.Create();
        showSequence.Group(Tween.Alpha(_outerBackground, 0f, _outerBGAlpha, 0.5f, Ease.Linear));
        showSequence.Group(Tween.LocalPositionY(_popupUI.transform, -1000f, _textBoxLocationY, 0.5f, Ease.OutBack));
        showSequence.OnComplete(() =>
        {
            _currentSentenceIndex = 0;
            _onPopupCloseCallback = onCloseCallback;
            
            InputManager.Input.Dialogue.Click.performed += HandleClick; // 입력 이벤트 등록
            InputManager.Input.Dialogue.Advance.performed += HandleAdvance; // 입력 이벤트 등록

            ShowNextSentence();
        });
    }

    private void HandleClick(InputAction.CallbackContext ctx)
    {
        if (InputManager.IsPointerOverUI()) return; // UI 위에서 클릭한 경우 대화 진행 방지

        Advance();
    }

    private void HandleAdvance(InputAction.CallbackContext ctx) => Advance();

    private void Advance()
    {
        if (_isTyping)
        {
            StopCoroutine(_typingCoroutine);
            _popupText.maxVisibleCharacters = 99999; // 스킵 시 모든 글자 표시 (충분히 큰 수 할당)
            _isTyping = false;
        }
        else
        {
            _currentSentenceIndex++;
            ShowNextSentence();
        }
    }

    private void ShowNextSentence()
    {
        // 출력할 문장이 남아있는 경우
        if (_currentSentenceIndex < _sentences.Length)
        {
            if (_typingCoroutine != null) StopCoroutine(_typingCoroutine);
            _typingCoroutine = StartCoroutine(TypeSentence(_sentences[_currentSentenceIndex]));
        }
        // 모든 문장을 다 출력한 경우
        else
        {
            ClosePopup();

            InputManager.Input.Dialogue.Click.performed -= HandleClick; // 입력 이벤트 해제
            InputManager.Input.Dialogue.Advance.performed -= HandleAdvance; // 입력 이벤트 해제
        }
    }

    private IEnumerator TypeSentence(string sentence)
    {
        _isTyping = true;
        _popupText.text = sentence; // 텍스트 전체를 한 번에 할당
        _popupText.ForceMeshUpdate(); // 텍스트 정보 업데이트를 강제하여 글자 수를 정확히 계산

        // 실제 화면에 보이는 글자 수 (리치 텍스트 태그 제외)
        int totalVisibleCharacters = _popupText.textInfo.characterCount;
        _popupText.maxVisibleCharacters = 0; // 처음엔 아무것도 안 보이게 설정

        for (int i = 0; i <= totalVisibleCharacters; i++)
        {
            _popupText.maxVisibleCharacters = i; // 한 글자씩 보이게 처리

            // 설정의 텍스트 출력 속도(배율)를 대사와 똑같이 따른다.
            DataManager data = DataManager.Instance;   // 게임 종료 중에는 null
            float speedScale = data != null ? data.CurrentSettings.TextSpeedScale : 1f;
            yield return new WaitForSeconds(_typingSpeed / speedScale);
        }
        
        _isTyping = false;
    }

    private void ClosePopup()
    {
        var closeSequence = Sequence.Create();
        closeSequence.Group(Tween.Alpha(_outerBackground, _outerBGAlpha, 0f, 0.5f, Ease.Linear));
        closeSequence.Group(Tween.LocalPositionY(_popupUI.transform, _textBoxLocationY, -1000f, 0.5f, Ease.InBack));
        closeSequence.OnComplete(() =>
        {
            _outerBackground.gameObject.SetActive(false);
            _popupUI.gameObject.SetActive(false);
            _popupText.text = "";

            _sentences = null; // 데이터 초기화
            _isOpen = false;

            // DialogueManager의 잠금을 해제하는 콜백 실행
            _onPopupCloseCallback?.Invoke(); 
            _onPopupCloseCallback = null; 
        });
    }

    // ============== Lifecycle Methods ==============
    void Awake()
    {
        _popupText = _popupUI.GetComponentInChildren<TextMeshProUGUI>();
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
