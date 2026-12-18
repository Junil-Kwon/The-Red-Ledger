using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

/// <summary>
/// 설정 값(GameSettings)을 엔진에 실제로 반영한다. 해상도와 언어처럼 "값을 읽는 쪽"이 따로 없는 항목이 대상이다.
/// DataManager 가 설정을 불러왔을 때와 설정이 바뀔 때마다 부른다. 이미 같은 상태면 아무것도 하지 않으므로 여러 번 불러도 된다.
///
/// 여기서 다루지 않는 항목
///   음량            : SoundManager 가 매 프레임 CurrentSettings 를 읽는다
///   텍스트 출력 속도 : DialogueManager / TutorialPopupManager 가 글자를 찍을 때마다 읽는다
///   대화창 투명도    : TextBoxBackground 가 DataManager.SettingsChanged 를 받아 반영한다
/// </summary>
public static class GameSettingsApplier
{
    public static void Apply(GameSettings settings)
    {
        if (settings == null) return;

        ApplyResolution(settings);
        ApplyLanguage(settings.LocaleCode);
    }

    // ---------------------------------------------------------------------------------
    //  해상도
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// 창 모드에서 고를 수 있는 창 크기. 큰 것부터 적는다 (설정 창의 목록에 이 순서 그대로 나온다).
    /// 설정 창의 해상도 목록은 맨 위 "전체화면" + 이 배열이다.
    /// </summary>
    public static readonly Vector2Int[] WindowSizes =
    {
        new Vector2Int(1920, 1080),
        new Vector2Int(1600, 900),
        new Vector2Int(1280, 720),
    };

    private static void ApplyResolution(GameSettings settings)
    {
        // 에디터의 Game 뷰에는 전체화면도 창 크기도 없다.
        if (Application.isEditor) return;

        if (settings.FullScreen)
        {
            // 전체화면은 "테두리 없는 창" 방식으로 모니터 해상도를 그대로 쓴다. 화면 모드를 바꾸지 않아 Alt+Tab 이 빠르다.
            if (Screen.fullScreenMode != FullScreenMode.FullScreenWindow)
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        }
        else
        {
            bool sameSize = Screen.width == settings.WindowWidth && Screen.height == settings.WindowHeight;
            if (Screen.fullScreenMode != FullScreenMode.Windowed || !sameSize)
                Screen.SetResolution(settings.WindowWidth, settings.WindowHeight, FullScreenMode.Windowed);
        }
    }

    // ---------------------------------------------------------------------------------
    //  언어
    // ---------------------------------------------------------------------------------

    private static void ApplyLanguage(string localeCode)
    {
        // 고른 적이 없으면 Localization 의 시작 언어 규칙(시스템 언어 → 프로젝트 기본 언어)에 맡긴다.
        if (string.IsNullOrEmpty(localeCode)) return;

        Locale locale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(localeCode));
        if (locale == null)
        {
            Debug.LogWarning($"[GameSettingsApplier] 설정에 저장된 언어 '{localeCode}' 가 프로젝트에 없습니다. 무시합니다.");
            return;
        }

        if (LocalizationSettings.SelectedLocale != locale) LocalizationSettings.SelectedLocale = locale;
    }

    /// <summary>고를 수 있는 언어 목록.</summary>
    public static IReadOnlyList<Locale> AvailableLocales => LocalizationSettings.AvailableLocales.Locales;

    /// <summary>지금 적용된 언어.</summary>
    public static Locale CurrentLocale => LocalizationSettings.SelectedLocale;

    /// <summary>
    /// 언어를 그 언어 자신의 말로 쓴 이름 ("한국어", "English"). 언어 선택지는 번역하지 않는다.
    /// 지금 언어를 못 읽는 사람도 자기 언어를 찾을 수 있어야 하기 때문이다.
    /// </summary>
    public static string NativeName(Locale locale)
    {
        if (locale == null) return "";

        System.Globalization.CultureInfo culture = locale.Identifier.CultureInfo;
        return culture != null ? culture.NativeName : locale.LocaleName;
    }
}
