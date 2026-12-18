using UnityEngine;

/// <summary>
/// 최종 엔딩 종류.
/// </summary>
public enum EEnding
{
    Normal,
    True,
    Bad,
}

/// <summary>
/// 문서(SystemDesign v1.8)의 수치 규칙을 코드로 옮긴 곳.
///
/// 전부 "세이브 데이터를 읽기만 하는 순수 함수"다. 상태를 바꾸지 않으므로
/// 어디서 몇 번 불러도 같은 답이 나오고, 유닛 테스트로 규칙을 검증하기 쉽다.
/// 기획 수치가 바뀌면 이 파일만 고치면 된다.
/// (AdvanceTimeSlot 만 예외로 커서를 바꾼다. 시간대 순서 규칙을 한곳에 두기 위해서다)
/// </summary>
public static class StoryRules
{
    // ---- 도장 판정 수치 (6. 베크만 평가 시스템) ----
    private const int FadedMaxInfoScore         = 4;  // 정보점수 4점 이하 → 흐린 도장
    private const int FadedMinRecoveryFails     = 2;  // 수습 실패 2회 이상 → 흐린 도장
    private const int RedMinInfoScore           = 7;  // 붉은 도장: 정보점수 7점 이상
    private const int RedMinCorrectClues        = 2;  // 붉은 도장: 올바른 단서 수습 성공 2회 이상
    private const int RedMinExplorationCreative = 1;  // 붉은 도장: 탐색 기반 창역 1회 이상

    // ---- 엔딩 판정 수치 (6. 엔딩 분기 수치 확정) ----
    private const int TrueEndingMinRedStamps    = 3;  // 붉은 도장 3개 이상 → 트루
    private const int BadEndingMinFadedStamps   = 2;  // 흐린 도장 2개 이상 → 배드

    // ---- 즉시 발각 (5. 즉시 발각 수습 시스템) ----
    private const int GeneralDetectionLimit     = 2;  // 일반 창역 즉시발각 2회 누적 → 배드엔딩 (챕터1 이후)

    /// <summary>
    /// 챕터 기록 하나로 도장을 판정한다.
    /// 판정 순서는 문서대로: 흐린 도장 조건 → 붉은 도장 조건 → 나머지는 검은 도장.
    /// </summary>
    public static EStamp JudgeStamp(ChapterRecord record)
    {
        if (record == null) return EStamp.Black;

        // 1) 흐린 도장 먼저
        if (record.InfoScore <= FadedMaxInfoScore || record.recoveryFailCount >= FadedMinRecoveryFails)
            return EStamp.Faded;

        // 2) 붉은 도장
        if (record.ExplorationCreativeUsed >= RedMinExplorationCreative &&
            record.InfoScore >= RedMinInfoScore &&
            record.correctClueRecovered >= RedMinCorrectClues)
            return EStamp.Red;

        // 3) 그 외 전부 검은 도장
        //    (탐색 기반 창역 0회 + 정보점수 5~8점인 경우도 여기로 온다)
        return EStamp.Black;
    }

    /// <summary>
    /// 이 챕터에 찍힐(찍힌) 도장. 봉인됐으면 그 도장을, 아직이면 지금 기록으로 판정한 도장을 돌려준다.
    /// 브리핑은 끝나야 봉인되므로, 브리핑 도중에 도장을 보여 주거나 반응 대사를 가를 때 이것을 쓴다.
    /// 같은 기록으로 판정하므로 브리핑 도중에 본 도장과 끝나고 봉인되는 도장은 항상 같다.
    /// </summary>
    public static EStamp StampOf(ChapterRecord record) =>
        record != null && record.IsSealed ? record.sealedStamp : JudgeStamp(record);

    /// <summary>
    /// 봉인된 도장 중 특정 종류의 개수. 진행 중인 챕터(None)는 세지 않는다.
    /// </summary>
    public static int CountStamps(GameSaveData save, EStamp stamp)
    {
        if (save == null) return 0;
        int count = 0;
        foreach (ChapterRecord record in save.chapters)
            if (record.sealedStamp == stamp) count++;
        return count;
    }

    /// <summary>
    /// 봉인된 도장들로 최종 엔딩을 판정한다. 챕터 1~4 기준.
    /// </summary>
    public static EEnding JudgeEnding(GameSaveData save)
    {
        int red = CountStamps(save, EStamp.Red);
        int faded = CountStamps(save, EStamp.Faded);

        if (faded >= BadEndingMinFadedStamps) return EEnding.Bad;
        if (red >= TrueEndingMinRedStamps) return EEnding.True;
        return EEnding.Normal;
    }

    /// <summary>
    /// 일반 창역 즉시발각이 누적 한도에 닿았는가 (수습 기회 없이 즉시 배드엔딩).
    /// 프롤로그는 튜토리얼이라 최대 1회만 발동되므로 이 규칙을 적용하지 않는다.
    /// </summary>
    public static bool IsDetectionLimitReached(ChapterRecord record, bool isPrologue)
    {
        if (record == null || isPrologue) return false;
        return record.generalDetectionCount >= GeneralDetectionLimit;
    }

    /// <summary>
    /// 남은 날짜(D-day) 표시용. 5일 챕터의 1일차는 D-5, 5일차는 D-1.
    /// 일차 개념이 없는 챕터(dayCount 0)는 0.
    /// </summary>
    public static int RemainingDays(StoryChapter chapter, ProgressCursor cursor)
    {
        if (chapter == null || chapter.dayCount <= 0) return 0;
        return Mathf.Max(0, chapter.dayCount - cursor.dayIndex + 1);
    }

    /// <summary>
    /// 시간대를 한 칸 넘긴다. 밤 다음은 다음 날 오전이다.
    /// 새벽은 이벤트 전용 슬롯이므로 자동 진행 순서에는 끼지 않는다. 새벽에서 넘기면 다음 날 오전.
    /// 날이 바뀌면 true 를 돌려준다 (하루 마무리 처리, metToday 초기화 등에 쓴다).
    /// </summary>
    public static bool AdvanceTimeSlot(ProgressCursor cursor)
    {
        cursor.slotActionCount = 0;
        switch (cursor.timeSlot)
        {
            case ETimeSlot.Morning:
                cursor.timeSlot = ETimeSlot.Afternoon;
                return false;
            case ETimeSlot.Afternoon:
                cursor.timeSlot = ETimeSlot.Night;
                return false;
            case ETimeSlot.Night:
            case ETimeSlot.Dawn:
            default:
                cursor.timeSlot = ETimeSlot.Morning;
                cursor.dayIndex++;
                return true;
        }
    }

    // 사람이 읽는 글자("오전", "챕터 1 · 3일차 · 오후")는 규칙이 아니라 표시의 문제이므로
    // 여기 두지 않는다. SaveLabelFormatter 가 Localization 테이블에서 현재 언어로 꺼낸다.
}
