using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// StoryStep 의 종류. StoryDirector 가 이 값을 보고 "무엇을 어떻게 재생할지"와
/// "끝났을 때 무엇을 기록할지"를 결정한다.
/// </summary>
public enum EStoryStepKind
{
    /// <summary>
    /// 고정 이벤트. DialogueData 하나(= Ink 파일 하나)를 재생하고 끝난다.
    /// 프롤로그 씬, 1일차 오전 베라 대면, 컷씬, 하루 마무리 독백 등.
    /// </summary>
    FixedEvent,

    /// <summary>
    /// 자유 탐색. 맵 씬을 띄운 뒤 StoryDirector 는 손을 뗀다.
    /// 시간대가 소모되면(즉시소모형 상호작용, 누적소모 N회, 수동 스킵)
    /// 탐색 쪽 코드가 StoryDirector.EndExplorationSlot() 을 불러 이 항목을 끝낸다.
    /// </summary>
    FreeExploration,

    /// <summary>
    /// 통역 파트의 심문. 재생 방식은 FixedEvent 와 같지만,
    /// 끝났을 때 InkStatusManager 가 들고 있던 심문 결과(정보 점수, 창역 사용 횟수)를
    /// 현재 챕터의 ChapterRecord 에 접어 넣는다.
    /// </summary>
    Interrogation,

    /// <summary>
    /// 베크만 브리핑. 재생 방식은 FixedEvent 와 같지만,
    /// 끝났을 때 이 챕터의 도장을 판정해 ChapterRecord.sealedStamp 에 봉인한다.
    /// </summary>
    Briefing,
}

/// <summary>
/// 챕터를 이루는 재생 단위 하나. (지난 설계 논의에서 "Beat"라 부르던 것)
///
/// StoryChapter.steps 에 순서대로 들어가며, StoryDirector 는 위에서 아래로 훑으면서
/// condition 을 통과하는 항목만 재생한다. 평소에는 "순서 있는 목록"처럼 흐르고,
/// jumpToStepId 가 채워진 항목에서만 그래프처럼 점프한다.
///
/// 저장은 이 항목의 id 만 기억하면 된다 (ProgressCursor.lastCompletedStepId).
/// 그래서 id 는 한 번 정하면 바꾸지 않는다. 항목을 중간에 끼워 넣거나 순서를 바꿔도
/// 기존 세이브는 깨지지 않는다.
/// </summary>
[Serializable]
public class StoryStep
{
    [Header("식별")]
    [Tooltip("세이브가 가리키는 고정 ID. 예: CH01_D1_AM_VERA. 한 번 정하면 바꾸지 말 것")]
    public string id;

    [Tooltip("에디터 / 세이브 로그 표시용 이름. 저장 로직에는 쓰이지 않는다")]
    public string displayName;

    [Tooltip("재생 방식과 종료 시 기록 방식을 결정한다")]
    public EStoryStepKind kind = EStoryStepKind.FixedEvent;

    [Header("시간 위치 (0 = 현재 커서 유지)")]
    [Tooltip("이 항목이 몇 일차에 일어나는가. 0 이면 커서의 일차를 바꾸지 않는다")]
    public int day = 0;

    [Tooltip("이 항목이 어느 시간대에 일어나는가. day 가 0 이면 무시된다")]
    public ETimeSlot timeSlot = ETimeSlot.Morning;

    [Header("재생 조건")]
    [Tooltip("비어 있으면 항상 재생. 같은 자리에 조건이 다른 항목을 여럿 두면 분기가 된다")]
    public StoryCondition condition = new StoryCondition();

    [Header("재생할 것")]
    [Tooltip("재생할 대화 (Ink 파일 + 배경 + 캐릭터). FreeExploration 에서는 비워 둔다")]
    public DialogueData dialogue;

    [Tooltip("이 항목을 재생할 씬. 비어 있으면 현재 씬을 그대로 쓴다")]
    public string sceneName;

    [Header("끝났을 때")]
    [Tooltip("끝나면 해금되는 기능. 목록은 StoryIds.Unlock 에 정의한다. 해금을 세이브 파일에 남기려면 autoSaveAfter 도 켤 것")]
    [UnlockId] public List<string> unlocksOnComplete = new List<string>();

    [Tooltip("끝나면 시간대를 한 칸 넘긴다. 즉시소모형 이벤트 / 자유 탐색 슬롯은 true")]
    public bool consumesTimeSlot = false;

    [Tooltip("끝나면 오토세이브(검은 글씨)를 남긴다. 시간대 전환, 통역 직전, 브리핑 직후에 켠다")]
    public bool autoSaveAfter = false;

    [Tooltip("막다른 길. 배드엔딩 등. 끝나면 다음 항목으로 가지 않고 게임오버 처리로 빠진다")]
    public bool isGameOver = false;

    [Tooltip("끝난 뒤 다음 항목 대신 이 ID 의 항목으로 점프. 비어 있으면 그냥 다음 항목")]
    public string jumpToStepId;

    /// <summary>
    /// 현재 세이브 상태에서 이 항목을 재생해도 되는가.
    /// </summary>
    public bool IsPlayable(GameSaveData save) => condition == null || condition.IsMet(save);

    /// <summary>
    /// 이 종류의 항목이 DialogueData 재생을 필요로 하는가.
    /// </summary>
    public bool NeedsDialogue => kind != EStoryStepKind.FreeExploration;

    public override string ToString() => string.IsNullOrEmpty(displayName) ? id : $"{id} ({displayName})";
}
