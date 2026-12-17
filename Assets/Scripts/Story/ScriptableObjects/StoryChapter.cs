using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

/// <summary>
/// 챕터 끝에서 "다음 챕터를 어느 것으로 할지" 고르는 갈림길 한 갈래.
/// StoryChapter.nextChapters 에 순서대로 넣고, 조건을 통과하는 첫 번째 갈래가 선택된다.
///
/// 예) 챕터 4 의 nextChapters:
///   [0] condition: minRedStamps = 3  → chapter: CH_FINAL_TRUE   (베크만과의 공명 탈출)
///   [1] condition: (비움)            → chapter: CH_FINAL_NORMAL (데드맨 스위치 협상)
/// 마지막 갈래는 조건을 비워 두어 "그 외 전부"를 받게 하는 것이 안전하다.
/// </summary>
[Serializable]
public class ChapterBranch
{
    [Tooltip("이 갈래로 가기 위한 조건. 비어 있으면 항상 선택된다")]
    public StoryCondition condition = new StoryCondition();

    [Tooltip("조건 통과 시 진입할 챕터")]
    public StoryChapter chapter;
}

/// <summary>
/// 챕터 하나의 진행 설계도. (프롤로그, 챕터 1~4, 후반 노말/트루 루트 각각 하나씩)
///
/// steps 에 "5일 스켈레톤"을 그대로 옮겨 적는다고 생각하면 된다.
///   CH01_D1_AM_VERA      (FixedEvent, 1일차 오전)
///   CH01_D1_AM_SMOKING   (FixedEvent, 1일차 오전, consumesTimeSlot)
///   CH01_D1_PM_GRAUFEN   (FixedEvent, 1일차 오후, consumesTimeSlot, autoSaveAfter)
///   CH01_D2_PM_INFORMANT (FixedEvent, 2일차 오후, condition: requiredSparedCharacters = [YERKO])
///   CH01_D3_AM_EXPLORE   (FreeExploration, 3일차 오전, consumesTimeSlot, autoSaveAfter)
///   ...
///   CH01_INTERROGATION   (Interrogation, autoSaveAfter)
///   CH01_BRIEFING        (Briefing, autoSaveAfter)
///
/// 저장 데이터는 이 에셋을 직접 참조하지 않는다. chapterId 와 step id 문자열만 기억하고,
/// 로드할 때 StoryDatabase 에서 chapterId 로 이 에셋을 다시 찾는다.
/// </summary>
[CreateAssetMenu(fileName = "NewStoryChapter", menuName = "Scriptable Objects/Story/StoryChapter")]
public class StoryChapter : ScriptableObject
{
    [Header("식별")]
    [Tooltip("세이브가 기억하는 고정 ID. 예: PROLOGUE, CH01, CH_FINAL_TRUE. 한 번 정하면 바꾸지 말 것")]
    public string chapterId;

    [Tooltip("에디터에서 알아보기 위한 메모. 플레이어에게 보이지 않으므로 아무 언어로 적어도 된다")]
    public string displayName;

    [Tooltip("플레이어에게 보이는 챕터 이름. Localization 테이블 Story 의 항목(Chapter.01 등)을 연결한다. 비어 있으면 chapterId 가 대신 보인다")]
    public LocalizedString localizedName;

    [Header("시간 구조")]
    [Tooltip("이 챕터의 일수. D-day 표시는 (dayCount - 현재 일차 + 1) 로 계산한다. 프롤로그처럼 일차 개념이 없으면 0")]
    public int dayCount = 5;

    [Tooltip("누적소모형 상호작용이 몇 번 쌓이면 시간대가 넘어가는가 (문서 예시: 3회)")]
    public int actionsPerTimeSlot = 3;

    [Header("진행 목록")]
    [Tooltip("위에서 아래로 재생된다. 조건을 통과하지 못한 항목은 건너뛴다")]
    public List<StoryStep> steps = new List<StoryStep>();

    [Header("챕터 종료 후")]
    [Tooltip("순서대로 검사해 조건을 통과하는 첫 갈래의 챕터로 넘어간다. 전부 실패하거나 비어 있으면 게임이 끝난다(엔딩)")]
    public List<ChapterBranch> nextChapters = new List<ChapterBranch>();

    /// <summary>
    /// step id 로 목록 안의 위치를 찾는다. 없으면 -1.
    /// 세이브의 lastCompletedStepId 를 이 함수로 풀어서 "그 다음 항목"부터 재개한다.
    /// </summary>
    public int IndexOfStep(string stepId)
    {
        if (string.IsNullOrEmpty(stepId)) return -1;
        for (int i = 0; i < steps.Count; i++)
            if (steps[i] != null && steps[i].id == stepId) return i;
        return -1;
    }

    public StoryStep FindStep(string stepId)
    {
        int i = IndexOfStep(stepId);
        return i >= 0 ? steps[i] : null;
    }

    /// <summary>
    /// 현재 세이브 상태로 다음 챕터를 고른다. 갈 곳이 없으면 null (= 엔딩).
    /// </summary>
    public StoryChapter ResolveNextChapter(GameSaveData save)
    {
        foreach (ChapterBranch branch in nextChapters)
        {
            if (branch == null || branch.chapter == null) continue;
            if (branch.condition == null || branch.condition.IsMet(save))
                return branch.chapter;
        }
        return null;
    }

    public override string ToString() => string.IsNullOrEmpty(displayName) ? chapterId : $"{chapterId} ({displayName})";
}
