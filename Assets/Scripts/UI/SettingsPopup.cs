using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// 설정 창. 메인메뉴와 인게임이 같은 창을 쓴다.
///
/// 씬에 놓지 않는다. 어디서든 SettingsPopup.Open() 을 부르면 프리팹을 한 번 만들어 씬이 바뀌어도 유지한다.
/// (LoadingSceneController 와 같은 방식. 프리팹은 자기 Canvas 를 갖고 있고 EventSystem 은 각 씬의 것을 쓴다)
///
/// 떠 있는 동안 게임 입력을 막는다 (일시정지)
///   - 키보드/게임 클릭 : InputManager.SetPaused 로 Dialogue / Exploration 액션 맵을 끈다. 대사 넘기기, 선택지 키, 탐색 조작이 모두 멈춘다
///   - UI 클릭          : 화면 전체를 덮는 Backdrop 이 창 바깥의 클릭을 받아 삼킨다
///   설정 창 자신의 버튼과 슬라이더, 숫자 입력칸은 EventSystem 이 처리하므로 액션 맵이 꺼져 있어도 동작한다.
///   Time.timeScale 은 건드리지 않는다. 입력만 멈추고 진행 중이던 연출(글자 출력, 페이드)은 끝까지 간다.
///
/// 값은 바뀌는 즉시 반영하고(DataManager.NotifySettingsChanged), 파일에는 창이 닫힐 때 한 번 쓴다.
/// 항목을 해금에 따라 숨기거나 잠그려면 그 항목의 줄에 UnlockGate 를 붙인다.
/// </summary>
public class SettingsPopup : MonoBehaviour
{
    // Addressables 주소. 프리팹을 옮기거나 이름을 바꾸면 여기와 Addressables Groups 창의 주소를 함께 고칠 것.
    private const string PrefabAddress = "Assets/Prefabs/SettingsPopup.prefab";

    // 해상도 목록의 글자. Localization 테이블 UI 의 키.
    private const string UiTable = "UI";
    private const string FullScreenKey = "Settings.FullScreen";            // "전체화면"
    private const string WindowedKey = "Settings.Resolution.Windowed";     // "{0} x {1} (창)"

    [Header("창")]
    [SerializeField] private Button _closeButton;

    [Header("사운드")]
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private Slider bgmVolumeSlider;
    [SerializeField] private Slider sfxVolumeSlider;

    [Header("텍스트")]
    [Tooltip("0 = 원래 모습, 1 = 대화창 배경이 완전히 사라짐")]
    [SerializeField] private Slider _textBoxTransparencySlider;
    [Tooltip("범위는 GameSettings.Min/MaxTextSpeedScale 로 맞춰진다")]
    [SerializeField] private Slider _textSpeedSlider;

    [Header("화면 / 언어")]
    [Tooltip("누르면 목록이 펼쳐진다. 맨 위가 전체화면, 그 아래는 창 크기 (GameSettingsApplier.WindowSizes, 큰 것부터)")]
    [SerializeField] private TMP_Dropdown _resolutionDropdown;
    [Tooltip("누르면 언어 목록이 펼쳐진다. 항목은 프로젝트의 Locale 목록에서 채운다")]
    [SerializeField] private TMP_Dropdown _languageDropdown;

    private static SettingsPopup _instance;
    private Action _onClosed;

    // 슬라이더 옆의 숫자 입력칸들. 슬라이더와 짝은 각 입력칸이 알고 있다.
    private SliderNumberField[] _numberFields;
    private TMP_InputField[] _inputFields;

    /// <summary>설정 창이 떠 있는가. 창을 만든 적이 없으면 새로 만들지 않고 false.</summary>
    public static bool IsOpen => _instance != null && _instance.gameObject.activeSelf;

    /// <summary>
    /// 설정 창을 연다. 메인메뉴의 설정 버튼, 인게임 일시정지 창(PausePopup)의 설정 버튼이 모두 이것을 부른다.
    /// onClosed 는 창이 닫힐 때 한 번 불린다.
    /// </summary>
    public static void Open(Action onClosed = null)
    {
        if (_instance == null)
        {
            GameObject popup = Addressables.InstantiateAsync(PrefabAddress).WaitForCompletion();
            if (popup == null)
            {
                Debug.LogError($"[SettingsPopup] 프리팹을 불러오지 못했습니다: {PrefabAddress}");
                return;
            }

            _instance = popup.GetComponent<SettingsPopup>();
            DontDestroyOnLoad(popup);
        }

        _instance._onClosed = onClosed;
        _instance.OpenPopup();
    }

    /// <summary>설정 창이 떠 있으면 닫는다.</summary>
    public static void Close()
    {
        if (IsOpen) _instance.ClosePopup();
    }

    /// <summary>
    /// Esc(Common/Back) 를 눌렀다 (PausePopup 이 알려 준다). 설정 창을 닫는다.
    /// 단 목록이 펼쳐져 있거나 숫자를 적는 중이면 그 조작만 취소되어야 하므로 창은 그대로 둔다
    /// (목록 닫기와 입력 취소는 드롭다운과 입력칸이 스스로 한다).
    /// </summary>
    public static void HandleCancelKey()
    {
        if (!IsOpen || _instance.IsEditingControl()) return;
        _instance.ClosePopup();
    }

    private bool IsEditingControl()
    {
        if (_resolutionDropdown.IsExpanded || _languageDropdown.IsExpanded) return true;

        foreach (TMP_InputField field in _inputFields)
            if (field.isFocused) return true;

        return false;
    }

    // =================================================================================
    //  열기 / 닫기
    // =================================================================================

    public void OpenPopup()
    {
        gameObject.SetActive(true);   // OnEnable 에서 일시정지
        Refresh();
    }

    /// <summary>닫기 버튼이 부른다.</summary>
    public void ClosePopup()
    {
        DataManager data = DataManager.Instance;   // 게임 종료 중에는 null
        if (data != null) data.SaveSettings();

        gameObject.SetActive(false);  // OnDisable 에서 일시정지 해제

        Action onClosed = _onClosed;
        _onClosed = null;
        onClosed?.Invoke();
    }

    private void OnEnable()
    {
        InputManager.SetPaused(true);
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    private void OnDisable()
    {
        InputManager.SetPaused(false);
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private void Awake()
    {
        _numberFields = GetComponentsInChildren<SliderNumberField>(true);
        _inputFields = GetComponentsInChildren<TMP_InputField>(true);

        _closeButton.onClick.AddListener(ClosePopup);

        masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
        bgmVolumeSlider.onValueChanged.AddListener(OnBgmVolumeChanged);
        sfxVolumeSlider.onValueChanged.AddListener(OnSfxVolumeChanged);

        _textBoxTransparencySlider.minValue = 0f;
        _textBoxTransparencySlider.maxValue = 1f;
        _textBoxTransparencySlider.onValueChanged.AddListener(OnTextBoxTransparencyChanged);

        _textSpeedSlider.minValue = GameSettings.MinTextSpeedScale;
        _textSpeedSlider.maxValue = GameSettings.MaxTextSpeedScale;
        _textSpeedSlider.onValueChanged.AddListener(OnTextSpeedChanged);

        _resolutionDropdown.onValueChanged.AddListener(OnResolutionChanged);

        BuildLanguageOptions();
        _languageDropdown.onValueChanged.AddListener(OnLanguageChanged);
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    // =================================================================================
    //  현재 값 보여 주기
    // =================================================================================

    /// <summary>
    /// 각 조작부에 현재 설정 값을 채운다. ~WithoutNotify 로 넣어 "값이 바뀌었다"로 처리되지 않게 한다.
    /// </summary>
    private void Refresh()
    {
        GameSettings settings = DataManager.Instance.CurrentSettings;

        masterVolumeSlider.SetValueWithoutNotify(settings.MasterVolume);
        bgmVolumeSlider.SetValueWithoutNotify(settings.BgmVolume);
        sfxVolumeSlider.SetValueWithoutNotify(settings.SfxVolume);
        _textBoxTransparencySlider.SetValueWithoutNotify(settings.TextBoxTransparency);
        _textSpeedSlider.SetValueWithoutNotify(settings.TextSpeedScale);
        BuildResolutionOptions();
        _languageDropdown.SetValueWithoutNotify(LanguageIndex());

        // ~WithoutNotify 로 넣은 값은 입력칸에 알림이 가지 않으므로 직접 맞춘다.
        foreach (SliderNumberField field in _numberFields) field.Sync();
    }

    // =================================================================================
    //  값이 바뀌었을 때
    // =================================================================================

    private static void Change(Action<GameSettings> change)
    {
        DataManager data = DataManager.Instance;
        change(data.CurrentSettings);
        data.NotifySettingsChanged();
    }

    public void OnMasterVolumeChanged(float value) => Change(s => s.SetMasterVolume(value));
    public void OnBgmVolumeChanged(float value) => Change(s => s.SetBgmVolume(value));
    public void OnSfxVolumeChanged(float value) => Change(s => s.SetSfxVolume(value));
    private void OnTextBoxTransparencyChanged(float value) => Change(s => s.SetTextBoxTransparency(value));
    private void OnTextSpeedChanged(float value) => Change(s => s.SetTextSpeedScale(value));

    // =================================================================================
    //  해상도 목록 : 0 번 = 전체화면, 1 번부터 = GameSettingsApplier.WindowSizes (큰 것부터)
    // =================================================================================

    /// <summary>
    /// 해상도 목록을 지금 언어로 다시 채우고 현재 값을 고른다. "전체화면", "(창)" 이 번역 대상이라 언어가 바뀌면 다시 부른다.
    /// </summary>
    private void BuildResolutionOptions()
    {
        var options = new List<string> { LocalizationSettings.StringDatabase.GetLocalizedString(UiTable, FullScreenKey) };
        foreach (Vector2Int size in GameSettingsApplier.WindowSizes)
            options.Add(LocalizationSettings.StringDatabase.GetLocalizedString(UiTable, WindowedKey, new object[] { size.x, size.y }));

        _resolutionDropdown.ClearOptions();
        _resolutionDropdown.AddOptions(options);
        _resolutionDropdown.SetValueWithoutNotify(ResolutionIndex(DataManager.Instance.CurrentSettings));
    }

    /// <summary>설정 값에 해당하는 목록 번호. 목록에 없는 창 크기(파일을 손으로 고친 경우)면 그보다 크지 않은 첫 항목.</summary>
    private static int ResolutionIndex(GameSettings settings)
    {
        if (settings.FullScreen) return 0;

        Vector2Int[] sizes = GameSettingsApplier.WindowSizes;
        for (int i = 0; i < sizes.Length; i++)
            if (sizes[i].x <= settings.WindowWidth) return i + 1;

        return sizes.Length;   // 가장 작은 크기
    }

    private void OnResolutionChanged(int index)
    {
        if (index <= 0)
        {
            Change(s => s.SetFullScreen(true));
            return;
        }

        Vector2Int size = GameSettingsApplier.WindowSizes[index - 1];
        Change(s =>
        {
            s.SetFullScreen(false);
            s.SetWindowSize(size.x, size.y);
        });
    }

    // =================================================================================
    //  언어 목록 : 프로젝트의 Locale 목록 순서 그대로
    // =================================================================================

    /// <summary>언어 목록을 채운다. 언어 이름은 번역하지 않으므로(각 언어 자신의 표기) 한 번만 채우면 된다.</summary>
    private void BuildLanguageOptions()
    {
        var options = new List<string>();
        foreach (Locale locale in GameSettingsApplier.AvailableLocales)
            options.Add(GameSettingsApplier.NativeName(locale));

        _languageDropdown.ClearOptions();
        _languageDropdown.AddOptions(options);
    }

    private static int LanguageIndex()
    {
        IReadOnlyList<Locale> locales = GameSettingsApplier.AvailableLocales;
        for (int i = 0; i < locales.Count; i++)
            if (locales[i] == GameSettingsApplier.CurrentLocale) return i;

        return 0;
    }

    private void OnLanguageChanged(int index)
    {
        IReadOnlyList<Locale> locales = GameSettingsApplier.AvailableLocales;
        if (index < 0 || index >= locales.Count) return;

        string code = locales[index].Identifier.Code;
        Change(s => s.SetLocaleCode(code));
    }

    /// <summary>언어가 바뀌었다. 줄 이름들은 각자의 LocalizeStringEvent 가 바꾸고, 여기서는 코드로 채운 해상도 목록만 다시 채운다.</summary>
    private void OnLocaleChanged(Locale locale)
    {
        BuildResolutionOptions();
    }
}
