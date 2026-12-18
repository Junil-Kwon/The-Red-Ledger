using System;
using System.Collections.Generic;
using UnityEngine;

// =====================================================================================
//  세이브 데이터 구조
//
//  저장 데이터를 "언제 지워지느냐(수명)" 기준으로 층을 나눈다.
//
//    SaveMeta          로그 표시용.                  한 파일에 하나.
//    ProgressCursor    지금 어디에 서 있나.           매 저장마다 갱신.
//    Ledger            게임 끝까지 쌓이기만 하는 것.  절대 지우지 않는다.
//    ChapterRecord[]   챕터별 성적.                   챕터 종료 시 도장을 봉인하고 더는 안 건드린다.
//    ExplorationState  현재 챕터 탐색 파트의 상태.    챕터가 바뀌면 통째로 새로 만든다.
//
//  원칙
//   1) 결과가 아니라 재료를 저장한다.
//      엔딩, 베크만 반응 단계, 정보원 등장 여부 같은 "판정 결과"는 저장하지 않고
//      StoryRules / StoryCondition 이 매번 재료에서 계산한다. 규칙 수치가 바뀌어도 세이브는 유효하다.
//      예외는 ChapterRecord.sealedStamp 하나다. 수첩에 이미 찍혀 보인 도장이 나중에 바뀌면 안 되므로
//      브리핑 시점에 한 번 계산해 봉인한다.
//
//   2) 열린 집합(플래그, 단서, 이벤트, 챕터)은 문자열 ID 로, 닫힌 집합(시간대, 단계, 도장)은 enum 으로.
//      문자열은 항목을 끼워 넣거나 순서를 바꿔도 깨지지 않고, JSON 을 열어 보면 바로 읽힌다.
//      enum 은 JsonUtility 가 정수로 저장하므로 절대 중간에 항목을 끼워 넣지 말 것.
//      (여기 정의된 enum 은 전부 값을 명시해 두었다: Morning = 10, Afternoon = 20 ...)
//
//   3) JsonUtility 로 저장하므로 Dictionary / HashSet 은 쓸 수 없다. List 와 [Serializable] 클래스만 쓴다.
//      모든 List 는 선언과 동시에 new 해 둔다. null 이면 로드 후 NullReferenceException 이 난다.
// =====================================================================================

/// <summary>
/// 하루를 이루는 시간대. 새벽은 일반 탐색 슬롯이 아니라 고정/트리거 이벤트 전용이다.
/// 값을 명시해 두었으므로 중간에 항목을 추가해도 기존 세이브가 깨지지 않는다.
/// </summary>
public enum ETimeSlot
{
    None      = 0,  // 미지정. 인스펙터에서 새로 추가한 항목의 기본값. StoryStep.day 가 0 인 항목에서만 보인다
    Morning   = 10, // 오전
    Afternoon = 20, // 오후
    Night     = 30, // 밤
    Dawn      = 40, // 새벽 (이벤트 전용)
}

/// <summary>
/// 지금 게임이 어느 종류의 구간에 있는가. 로드 후 "무엇을 띄울지" 결정에 쓴다.
/// </summary>
public enum EStoryPhase
{
    Exploration   = 10, // 탐색 파트 (맵 자유 이동)
    Interrogation = 20, // 통역 파트 (심문)
    Briefing      = 30, // 베크만 브리핑
    Cutscene      = 40, // 그 외 고정 이벤트 / 컷씬
}

/// <summary>
/// 베크만 도장. None 은 "아직 판정 전(챕터 진행 중)".
/// </summary>
public enum EStamp
{
    None  = 0,
    Red   = 10, // 붉은 도장
    Black = 20, // 검은 도장
    Faded = 30, // 흐린 도장 (배드)
}

/// <summary>
/// JsonUtility 는 Dictionary 를 못 다루므로 "ID → 정수" 를 이 구조체의 List 로 표현한다.
/// </summary>
[Serializable]
public struct CounterEntry
{
    public string id;
    public int count;
}

// -------------------------------------------------------------------------------------
//  [1] SaveMeta — 세이브 로그 한 줄을 그리기 위한 정보
// -------------------------------------------------------------------------------------
[Serializable]
public class SaveMeta
{
    [Tooltip("저장 시각. ISO 8601 문자열. 로그 정렬용")]
    public string savedAtIso;

    [Tooltip("false = 오토세이브(검은 글씨, 잉크), true = 수동세이브(보라색 글씨, 자수정 압흔)")]
    public bool isManual;

    // NOTE: 로그에 보여 줄 문장("챕터 1 · 3일차 · 오후")은 여기 저장하지 않는다.
    //       저장해 두면 플레이어가 언어를 바꿔도 옛 세이브의 줄은 옛 언어로 남는다.
    //       재료(chapterId, dayIndex, timeSlot)는 ProgressCursor 에 있으니
    //       로그 UI 가 그릴 때 SaveLabelFormatter 가 현재 언어로 조립한다.

    [Tooltip("누적 플레이 시간(초)")]
    public float playTimeSeconds;

    public DateTime SavedAt =>
        DateTime.TryParse(savedAtIso, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime t)
            ? t : DateTime.MinValue;
}

// -------------------------------------------------------------------------------------
//  [2] ProgressCursor — 지금 어디에 서 있나. 로드 시 재개 지점을 정하는 유일한 근거.
// -------------------------------------------------------------------------------------
[Serializable]
public class ProgressCursor
{
    [Tooltip("현재 챕터 ID. StoryDatabase 에서 StoryChapter 에셋을 찾는 열쇠")]
    public string chapterId = "";

    [Tooltip("현재 일차. 1일차 = 1. D-day 는 StoryChapter.dayCount 에서 계산한다")]
    public int dayIndex = 1;

    [Tooltip("현재 시간대")]
    public ETimeSlot timeSlot = ETimeSlot.Morning;

    [Tooltip("현재 시간대에서 쌓인 누적소모형 상호작용 횟수. StoryChapter.actionsPerTimeSlot 에 닿으면 다음 시간대로")]
    public int slotActionCount = 0;

    [Tooltip("현재 구간 종류")]
    public EStoryPhase phase = EStoryPhase.Cutscene;

    [Tooltip("마지막으로 끝낸 StoryStep 의 ID. 로드하면 이 항목의 다음부터 재개한다. 비어 있으면 챕터 처음부터")]
    public string lastCompletedStepId = "";
}

// -------------------------------------------------------------------------------------
//  [3] Ledger — 게임이 끝날 때까지 쌓이기만 하는 것 (붉은 수첩 그 자체)
// -------------------------------------------------------------------------------------

/// <summary>
/// 창역 한 번의 기록. 수첩 자수정 탭에 보라색 글씨로 보여 주려면
/// 플래그 ID 만으로는 부족하고 "어느 지점에서 어떤 문장을 골랐는지"가 필요하다.
/// 실제 문장은 저장하지 않고 lineKey 로 Ink / 대사 테이블에서 다시 찾는다.
/// (문장을 저장하면 오탈자 수정이 기존 세이브에 반영되지 않는다)
/// </summary>
[Serializable]
public class CreativeRecord
{
    public string chapterId;   // 어느 챕터에서
    public string pointId;     // 어느 통역 지점에서
    public string lineKey;     // 어떤 창역 대사를 골랐나 (Ink 쪽 식별자)
    public string flagId;      // 함께 심어진 내용 플래그 (기억의 부채)
    public bool wasDetected;   // 그 자리에서 즉시 발각됐는가
}

[Serializable]
public class Ledger
{
    [Tooltip("스토리 플래그. 창역 플래그(기억의 부채) 포함. Ink 의 TriggerStoryFlag 가 여기 쌓인다")]
    public List<string> storyFlags = new List<string>();

    [Tooltip("수첩 보라색 기록. 창역을 고를 때마다 하나씩")]
    public List<CreativeRecord> creativeLog = new List<CreativeRecord>();

    [Tooltip("공황 상태 포로가 뱉은 말. 서사 분기에는 쓰지 않고 엔딩 크레딧 보라색 글씨 밀도에만 반영")]
    public List<string> creditFlags = new List<string>();

    [Tooltip("탐색에서 획득한 단서 ID. 올바른/잘못된 구분은 저장하지 않는다 (챕터 데이터 쪽이 안다)")]
    public List<string> clueIds = new List<string>();

    [Tooltip("데미안의 통역으로 위기를 모면한 포로/참고인 ID. 다음 챕터 정보원 NPC 등장 조건")]
    public List<string> sparedCharacters = new List<string>();

    [Tooltip("해금된 기능. StoryIds.Unlock 상수를 쓴다 (세이브/로드, 자수정, 단서 탭, 기록 탭)")]
    public List<string> unlocks = new List<string>();

    [Tooltip("게임 전체에서 딱 한 번만 뜨는 시스템 팝업 중 이미 본 것. ETutorialPopupType 의 이름 문자열이 들어간다 (TutorialPopupManager 가 관리)")]
    public List<string> oneTimePopupsShown = new List<string>();

    public bool HasFlag(string flagId) => !string.IsNullOrEmpty(flagId) && storyFlags.Contains(flagId);

    /// <summary>플래그를 추가한다. 이미 있으면 무시 (HashSet 처럼 동작). 새로 추가됐으면 true.</summary>
    public bool AddFlag(string flagId)
    {
        if (string.IsNullOrEmpty(flagId) || storyFlags.Contains(flagId)) return false;
        storyFlags.Add(flagId);
        return true;
    }

    public bool IsUnlocked(string unlockId) => unlocks.Contains(unlockId);

    /// <summary>해금을 추가한다. 이미 있으면 무시. 새로 추가됐으면 true.</summary>
    public bool Unlock(string unlockId)
    {
        if (string.IsNullOrEmpty(unlockId) || unlocks.Contains(unlockId)) return false;
        unlocks.Add(unlockId);
        return true;
    }

    /// <summary>
    /// 일회성 팝업을 띄워도 되는지 확인하고, 띄운 것으로 기록한다.
    /// true 를 돌려주면 "지금 띄워라", false 면 "이미 봤다".
    /// </summary>
    public bool TryConsumeOneTimePopup(string popupId)
    {
        if (oneTimePopupsShown.Contains(popupId)) return false;
        oneTimePopupsShown.Add(popupId);
        return true;
    }
}

// -------------------------------------------------------------------------------------
//  [4] ChapterRecord — 챕터별 성적. 도장 판정의 원재료. 브리핑 후 봉인.
// -------------------------------------------------------------------------------------

/// <summary>
/// 심문 한 번의 결과. 심문이 끝나는 순간 InkStatusManager 가 들고 있던 값을 그대로 옮겨 적는다.
/// InkStatusManager 는 심문 씬과 함께 사라지므로, 심문 뒤의 브리핑(과 불러오기)은 이 기록을 읽는다.
/// </summary>
[Serializable]
public class InterrogationRecord
{
    [Tooltip("이 심문을 재생한 StoryStep 의 ID")]
    public string stepId;

    [Tooltip("심문이 끝났을 때 포로의 상태")]
    public InkStatusManager.ObjectiveState finalState = InkStatusManager.ObjectiveState.GREEN;

    [Tooltip("이 심문에서 얻은 정보 점수. 통역 지점마다 0~2점")]
    public int infoScore;

    [Tooltip("이 심문에서 탐색 기반 창역을 사용한 횟수")]
    public int explorationCreativeUsed;
}

[Serializable]
public class ChapterRecord
{
    public string chapterId;

    [Tooltip("이 챕터에서 끝낸 심문들. 끝낸 순서대로 쌓인다. 정보 점수와 창역 횟수의 합계는 여기서 계산한다")]
    public List<InterrogationRecord> interrogations = new List<InterrogationRecord>();

    [Tooltip("일반 창역 즉시발각 누적 횟수. 챕터1 이후 2회면 즉시 배드엔딩")]
    public int generalDetectionCount;

    [Tooltip("탐색 기반 창역에서 올바른 단서를 고르고 수습까지 성공한 횟수. 붉은 도장 조건은 2 이상")]
    public int correctClueRecovered;

    [Tooltip("탐색 기반 창역 수습 실패 횟수 (흐린 도장 방향 카운트). 2 이상이면 흐린 도장 확정")]
    public int recoveryFailCount;

    [Tooltip("브리핑에서 확정된 도장. None 이면 아직 진행 중. 한 번 찍히면 바꾸지 않는다")]
    public EStamp sealedStamp = EStamp.None;

    public bool IsSealed => sealedStamp != EStamp.None;

    /// <summary>정보 획득 점수 합계. 통역 지점 6개 × 최대 2점 = 최대 12점.</summary>
    public int InfoScore
    {
        get
        {
            int total = 0;
            foreach (InterrogationRecord interrogation in interrogations) total += interrogation.infoScore;
            return total;
        }
    }

    /// <summary>탐색 기반 창역을 사용한 횟수 합계 (챕터당 지점 3개).</summary>
    public int ExplorationCreativeUsed
    {
        get
        {
            int total = 0;
            foreach (InterrogationRecord interrogation in interrogations) total += interrogation.explorationCreativeUsed;
            return total;
        }
    }

    /// <summary>가장 최근에 끝낸 심문. 아직 없으면 null. 브리핑이 포로의 마지막 상태를 읽을 때 쓴다.</summary>
    public InterrogationRecord LastInterrogation =>
        interrogations.Count > 0 ? interrogations[interrogations.Count - 1] : null;

    /// <summary>
    /// 심문 결과를 적는다. 같은 항목의 기록이 이미 있으면 지우고 맨 뒤에 다시 적는다.
    /// 그래서 같은 심문이 두 번 기록되어도 합계가 두 배가 되지 않는다.
    /// </summary>
    public void RecordInterrogation(InterrogationRecord result)
    {
        interrogations.RemoveAll(interrogation => interrogation.stepId == result.stepId);
        interrogations.Add(result);
    }
}

// -------------------------------------------------------------------------------------
//  [5] ExplorationState — 현재 챕터 탐색 파트에서만 의미 있는 변동 상태
// -------------------------------------------------------------------------------------
[Serializable]
public class ExplorationState
{
    [Tooltip("이번 챕터에서 끝낸 StoryStep / 고정 이벤트 ID. 수동 스킵 안전장치가 참고한다")]
    public List<string> completedEventIds = new List<string>();

    [Tooltip("상호작용 ID 별 횟수. 연속 방문형 단서의 1차 접촉 완료 판단 등에 쓴다")]
    public List<CounterEntry> interactionCounts = new List<CounterEntry>();

    [Tooltip("기호품 등 소지품 ID (미제 담배 같은 협상 재료)")]
    public List<string> inventory = new List<string>();

    [Tooltip("정보원이 확정해 준 통역 지점 ID (이 지점은 이 단서가 맞다)")]
    public List<string> informantHints = new List<string>();

    [Tooltip("오늘 마주친 인물 ID. 하루 마무리 이벤트 변주(베크만/베라/조용한 날) 선택용. 날이 바뀌면 비운다")]
    public List<string> metToday = new List<string>();

    public int GetInteractionCount(string id)
    {
        foreach (CounterEntry entry in interactionCounts)
            if (entry.id == id) return entry.count;
        return 0;
    }

    /// <summary>상호작용 횟수를 1 올리고 올린 뒤의 값을 돌려준다.</summary>
    public int IncrementInteraction(string id)
    {
        for (int i = 0; i < interactionCounts.Count; i++)
        {
            if (interactionCounts[i].id != id) continue;
            CounterEntry entry = interactionCounts[i];
            entry.count++;
            interactionCounts[i] = entry;   // struct 이므로 다시 넣어야 반영된다
            return entry.count;
        }
        interactionCounts.Add(new CounterEntry { id = id, count = 1 });
        return 1;
    }

    public void MarkCompleted(string eventId)
    {
        if (!string.IsNullOrEmpty(eventId) && !completedEventIds.Contains(eventId)) completedEventIds.Add(eventId);
    }

    public bool IsCompleted(string eventId) => completedEventIds.Contains(eventId);
}

// -------------------------------------------------------------------------------------
//  루트 — 파일 하나에 통째로 직렬화되는 단위
// -------------------------------------------------------------------------------------
[Serializable]
public class GameSaveData
{
    public SaveMeta meta = new SaveMeta();
    public ProgressCursor cursor = new ProgressCursor();
    public Ledger ledger = new Ledger();
    public List<ChapterRecord> chapters = new List<ChapterRecord>();
    public ExplorationState world = new ExplorationState();

    /// <summary>
    /// 새 게임용. 시작 챕터 ID 만 받는다. 나머지는 전부 기본값.
    /// </summary>
    public static GameSaveData CreateNew(string startingChapterId)
    {
        GameSaveData data = new GameSaveData();
        data.cursor.chapterId = startingChapterId ?? "";
        return data;
    }

    /// <summary>
    /// 해당 챕터의 기록을 찾는다. 없으면 null.
    /// </summary>
    public ChapterRecord FindChapterRecord(string chapterId)
    {
        foreach (ChapterRecord record in chapters)
            if (record.chapterId == chapterId) return record;
        return null;
    }

    /// <summary>
    /// 해당 챕터의 기록을 찾되, 없으면 새로 만들어 붙인다.
    /// 심문 결과를 접어 넣을 때 쓴다.
    /// </summary>
    public ChapterRecord GetOrCreateChapterRecord(string chapterId)
    {
        ChapterRecord record = FindChapterRecord(chapterId);
        if (record == null)
        {
            record = new ChapterRecord { chapterId = chapterId };
            chapters.Add(record);
        }
        return record;
    }

    /// <summary>
    /// 현재 커서가 가리키는 챕터의 기록. 없으면 만든다.
    /// </summary>
    public ChapterRecord CurrentChapterRecord => GetOrCreateChapterRecord(cursor.chapterId);

    /// <summary>
    /// 챕터가 바뀔 때 호출. 탐색 상태를 비우고 커서를 새 챕터 첫날 오전으로 맞춘다.
    /// Ledger 와 chapters 는 건드리지 않는다 (챕터를 넘어 살아남는 것들).
    /// </summary>
    public void BeginChapter(string chapterId)
    {
        cursor.chapterId = chapterId;
        cursor.dayIndex = 1;
        cursor.timeSlot = ETimeSlot.Morning;
        cursor.slotActionCount = 0;
        cursor.lastCompletedStepId = "";
        world = new ExplorationState();
    }

    /// <summary>
    /// 로드 직후 호출. 구버전 세이브나 손으로 고친 JSON 에서 null 이 된 List 를 복구한다.
    /// JsonUtility 는 빠진 필드를 기본값(null)으로 두므로 이 방어가 필요하다.
    /// </summary>
    public void EnsureNotNull()
    {
        meta ??= new SaveMeta();
        cursor ??= new ProgressCursor();
        ledger ??= new Ledger();
        chapters ??= new List<ChapterRecord>();
        world ??= new ExplorationState();

        ledger.storyFlags ??= new List<string>();
        ledger.creativeLog ??= new List<CreativeRecord>();
        ledger.creditFlags ??= new List<string>();
        ledger.clueIds ??= new List<string>();
        ledger.sparedCharacters ??= new List<string>();
        ledger.unlocks ??= new List<string>();
        ledger.oneTimePopupsShown ??= new List<string>();

        foreach (ChapterRecord record in chapters)
            record.interrogations ??= new List<InterrogationRecord>();

        world.completedEventIds ??= new List<string>();
        world.interactionCounts ??= new List<CounterEntry>();
        world.inventory ??= new List<string>();
        world.informantHints ??= new List<string>();
        world.metToday ??= new List<string>();
    }
}
