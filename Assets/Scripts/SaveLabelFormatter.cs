using System.Collections.Generic;
using UnityEngine.Localization.Settings;

/// <summary>
/// 세이브 로그 한 줄("챕터 1 · 3일차 · 오후")을 **표시하는 순간에** 현재 언어로 조립한다.
///
/// 세이브 파일에는 문장을 저장하지 않는다. 재료(chapterId, dayIndex, timeSlot)만 ProgressCursor 에 있고,
/// 사람이 읽는 글자는 전부 Localization 테이블에서 꺼낸다. 그래서 언어를 바꾸면 옛 세이브의 줄도 함께 바뀐다.
///
/// 쓰는 테이블과 키 (Assets/Localization 에 생성됨)
///   UI    / TimeSlot.Morning, TimeSlot.Afternoon, TimeSlot.Night, TimeSlot.Dawn
///   UI    / SaveLog.Format   — Smart String. "{chapter} · {day}일차 · {slot}"
///   UI    / SaveLog.Empty    — 빈 슬롯
///   Story / Chapter.*        — StoryChapter.localizedName 이 가리키는 항목
///
/// 키를 바꾸면 이 파일의 상수도 같이 바꿀 것. (오타는 플레이 중 "No translation found" 문구로 드러난다)
/// </summary>
public static class SaveLabelFormatter
{
    public const string UiTable = "UI";
    public const string FormatKey = "SaveLog.Format";
    public const string EmptyKey = "SaveLog.Empty";
    private const string TimeSlotKeyPrefix = "TimeSlot.";

    /// <summary>
    /// 커서 하나를 로그 한 줄로. database 는 chapterId 를 StoryChapter 로 되찾아 번역된 챕터 이름을 얻는 데 쓴다.
    /// database 가 null 이거나 챕터를 못 찾으면 chapterId 가 그대로 보인다.
    /// </summary>
    public static string Format(ProgressCursor cursor, StoryDatabase database)
    {
        if (cursor == null) return "";

        StoryChapter chapter = database != null ? database.GetChapter(cursor.chapterId, logIfMissing: false) : null;
        string chapterName = ChapterName(chapter, cursor.chapterId);

        // 프롤로그처럼 일차 개념이 없는 챕터는 이름만 보여 준다.
        if (chapter == null || chapter.dayCount <= 0)
            return chapterName;

        // Smart String 인자. 테이블의 "{chapter}", "{day}", "{slot}" 자리에 들어간다.
        var args = new List<object>
        {
            new { chapter = chapterName, day = cursor.dayIndex, slot = TimeSlotName(cursor.timeSlot) }
        };
        return LocalizationSettings.StringDatabase.GetLocalizedString(UiTable, FormatKey, args);
    }

    /// <summary>
    /// 플레이어에게 보이는 챕터 이름. StoryChapter.localizedName 이 비어 있으면 chapterId 로 대신한다.
    /// </summary>
    public static string ChapterName(StoryChapter chapter, string fallbackId)
    {
        if (chapter != null && chapter.localizedName != null && !chapter.localizedName.IsEmpty)
            return chapter.localizedName.GetLocalizedString();

        return string.IsNullOrEmpty(fallbackId) ? "" : fallbackId;
    }

    /// <summary>시간대 이름. 테이블 UI 의 TimeSlot.{enum 이름} 항목.</summary>
    public static string TimeSlotName(ETimeSlot slot) =>
        LocalizationSettings.StringDatabase.GetLocalizedString(UiTable, TimeSlotKeyPrefix + slot);

    /// <summary>빈 슬롯 표시 문구.</summary>
    public static string EmptySlot() =>
        LocalizationSettings.StringDatabase.GetLocalizedString(UiTable, EmptyKey);
}
