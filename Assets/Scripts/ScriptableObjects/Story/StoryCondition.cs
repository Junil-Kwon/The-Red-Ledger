using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "이 항목을 지금 재생해도 되는가"를 판정하는 조건 묶음.
///
/// 스토리 분기는 전부 이 조건으로 표현한다.
///  - 같은 자리에 조건이 다른 StoryStep을 여러 개 두면, 조건이 맞는 첫 번째 것만 재생되고
///    나머지는 건너뛴다. (예: 정보원 NPC 등장 / 미등장, 하루 마무리 이벤트 변주)
///  - 챕터 끝에서 다음 챕터를 고를 때도 같은 조건을 쓴다. (예: 붉은 도장 3개 이상 → 트루 루트)
///
/// 조건의 재료(플래그, 단서, 도장)는 전부 GameSaveData 안에 있으므로,
/// 세이브를 로드한 뒤 같은 조건을 다시 평가해도 반드시 같은 길로 간다.
///
/// 모든 조건은 AND 로 묶인다. 비워 둔 항목은 검사하지 않는다.
/// 정수 조건은 0 이면 "검사 안 함" 이다.
///   - 인스펙터의 + 버튼으로 목록 항목을 추가하면 C# 의 기본값(-1 같은 것)이 아니라 0 으로 채워진다.
///     그래서 "안 적은 것"을 0 으로 약속해야 새로 추가한 항목이 뜻하지 않게 막히지 않는다.
///   - 0 은 어차피 문턱으로서 의미가 없다 (도장 0개 이상 = 항상 참, 일차는 1 부터 시작).
/// </summary>
[Serializable]
public class StoryCondition
{
    [Header("플래그 조건")]
    [Tooltip("여기 적힌 플래그가 전부 있어야 통과. 창역 플래그(기억의 부채) 등")]
    public List<string> requiredFlags = new List<string>();

    [Tooltip("여기 적힌 플래그가 하나라도 있으면 실패")]
    public List<string> forbiddenFlags = new List<string>();

    [Header("단서 / 인물 조건")]
    [Tooltip("탐색 파트에서 획득한 단서 ID. 전부 있어야 통과")]
    public List<string> requiredClues = new List<string>();

    [Tooltip("이전 챕터에서 위기를 모면한 인물 ID. 정보원 NPC 등장 조건에 사용")]
    public List<string> requiredSparedCharacters = new List<string>();

    [Header("도장 조건 (0 = 검사 안 함)")]
    [Tooltip("봉인된 붉은 도장이 이 수 이상이어야 통과. 트루 루트 진입은 3. 0 이면 검사하지 않는다")]
    public int minRedStamps = 0;

    [Tooltip("봉인된 흐린 도장이 이 수 이하여야 통과. 예: 1 이면 흐린 도장 2개부터 막힌다. 0 이면 검사하지 않는다")]
    public int maxFadedStamps = 0;

    [Header("일차 조건 (0 = 검사 안 함)")]
    [Tooltip("현재 일차가 이 값 이상이어야 통과. 4일차부터 등장하는 단순 등장형 단서에 사용. 0 이면 검사하지 않는다")]
    public int minDay = 0;

    [Tooltip("현재 일차가 이 값 이하여야 통과. D-1에는 신규 진입 불가 같은 제한에 사용. 0 이면 검사하지 않는다")]
    public int maxDay = 0;

    /// <summary>
    /// 아무 조건도 적혀 있지 않은가. 비어 있으면 항상 통과한다.
    /// </summary>
    public bool IsEmpty =>
        requiredFlags.Count == 0 && forbiddenFlags.Count == 0 &&
        requiredClues.Count == 0 && requiredSparedCharacters.Count == 0 &&
        minRedStamps <= 0 && maxFadedStamps <= 0 && minDay <= 0 && maxDay <= 0;

    /// <summary>
    /// 현재 세이브 상태로 이 조건을 통과하는가.
    /// 순수 함수다. 세이브를 바꾸지 않고 읽기만 한다.
    /// </summary>
    public bool IsMet(GameSaveData save)
    {
        if (save == null) return IsEmpty;

        // 1) 플래그
        foreach (string flag in requiredFlags)
            if (!save.ledger.HasFlag(flag)) return false;

        foreach (string flag in forbiddenFlags)
            if (save.ledger.HasFlag(flag)) return false;

        // 2) 단서 / 인물
        foreach (string clue in requiredClues)
            if (!save.ledger.clueIds.Contains(clue)) return false;

        foreach (string character in requiredSparedCharacters)
            if (!save.ledger.sparedCharacters.Contains(character)) return false;

        // 3) 도장. 봉인된 챕터 기록만 센다 (진행 중인 챕터는 아직 도장이 없다). 0 은 검사 안 함.
        if (minRedStamps > 0 && StoryRules.CountStamps(save, EStamp.Red) < minRedStamps) return false;
        if (maxFadedStamps > 0 && StoryRules.CountStamps(save, EStamp.Faded) > maxFadedStamps) return false;

        // 4) 일차. 0 은 검사 안 함.
        if (minDay > 0 && save.cursor.dayIndex < minDay) return false;
        if (maxDay > 0 && save.cursor.dayIndex > maxDay) return false;

        return true;
    }
}
