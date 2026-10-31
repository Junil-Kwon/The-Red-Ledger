#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 스토리 에셋 검증기. 메뉴 "Red Ledger / Validate Story Data" 로 실행한다.
///
/// 문자열 ID 를 쓰면 컴파일러가 오타를 못 잡으므로, 그 안전망을 여기서 대신 제공한다.
/// 결과는 콘솔에 에러/경고로 찍히며, 각 줄을 클릭하면 문제의 에셋이 선택된다.
///
/// 검사 항목
///   StoryDatabase : 시작 챕터 누락, 등록 안 된 챕터 에셋, 중복 등록
///   StoryChapter  : chapterId 비어 있음 / 중복, step id 비어 있음 / 중복,
///                   대화가 필요한 항목에 DialogueData 없음, day 가 dayCount 초과,
///                   jumpToStepId 가 없는 항목을 가리킴, nextChapters 에 빈 갈래,
///                   dayCount 가 있는데 Briefing 항목이 없음 (도장이 찍히지 않음)
/// </summary>
public static class StoryValidator
{
    [MenuItem("Red Ledger/Validate Story Data")]
    public static void Validate()
    {
        int errors = 0;
        int warnings = 0;

        List<StoryChapter> allChapters = LoadAll<StoryChapter>();
        List<StoryDatabase> databases = LoadAll<StoryDatabase>();

        // ---- 1) StoryDatabase ----
        if (databases.Count == 0)
        {
            Debug.LogError("[StoryValidator] StoryDatabase 에셋이 없습니다. Create > Scriptable Objects > Story > StoryDatabase 로 만드세요.");
            errors++;
        }

        foreach (StoryDatabase db in databases)
        {
            if (db.startingChapter == null)
            {
                Debug.LogError($"[StoryValidator] {db.name}: startingChapter 가 비어 있습니다.", db);
                errors++;
            }

            var registered = new HashSet<StoryChapter>();
            foreach (StoryChapter chapter in db.chapters)
            {
                if (chapter == null)
                {
                    Debug.LogWarning($"[StoryValidator] {db.name}: chapters 에 빈 칸이 있습니다.", db);
                    warnings++;
                    continue;
                }
                if (!registered.Add(chapter))
                {
                    Debug.LogWarning($"[StoryValidator] {db.name}: {chapter.name} 이(가) 두 번 등록돼 있습니다.", db);
                    warnings++;
                }
            }

            foreach (StoryChapter chapter in allChapters)
            {
                if (!registered.Contains(chapter))
                {
                    Debug.LogError($"[StoryValidator] {db.name}: 챕터 에셋 {chapter.name} 이(가) 등록돼 있지 않습니다. 세이브에서 찾을 수 없게 됩니다.", chapter);
                    errors++;
                }
            }
        }

        // ---- 2) StoryChapter ----
        var chapterIds = new Dictionary<string, StoryChapter>();
        var globalStepIds = new Dictionary<string, StoryChapter>();

        foreach (StoryChapter chapter in allChapters)
        {
            // chapterId
            if (string.IsNullOrWhiteSpace(chapter.chapterId))
            {
                Debug.LogError($"[StoryValidator] {chapter.name}: chapterId 가 비어 있습니다.", chapter);
                errors++;
            }
            else if (chapterIds.TryGetValue(chapter.chapterId, out StoryChapter other))
            {
                Debug.LogError($"[StoryValidator] chapterId {chapter.chapterId} 이(가) {other.name} 과(와) {chapter.name} 에서 중복됩니다.", chapter);
                errors++;
            }
            else
            {
                chapterIds.Add(chapter.chapterId, chapter);
            }

            // steps
            var localIds = new HashSet<string>();
            bool hasBriefing = false;

            for (int i = 0; i < chapter.steps.Count; i++)
            {
                StoryStep step = chapter.steps[i];
                string where = $"{chapter.name} steps[{i}]";

                if (step == null)
                {
                    Debug.LogError($"[StoryValidator] {where}: 빈 항목입니다.", chapter);
                    errors++;
                    continue;
                }

                if (string.IsNullOrWhiteSpace(step.id))
                {
                    Debug.LogError($"[StoryValidator] {where}: id 가 비어 있습니다. 세이브가 이 항목을 가리킬 수 없습니다.", chapter);
                    errors++;
                }
                else
                {
                    if (!localIds.Add(step.id))
                    {
                        Debug.LogError($"[StoryValidator] {where}: id {step.id} 이(가) 같은 챕터 안에서 중복됩니다.", chapter);
                        errors++;
                    }
                    if (globalStepIds.TryGetValue(step.id, out StoryChapter otherChapter) && otherChapter != chapter)
                    {
                        Debug.LogWarning($"[StoryValidator] {where}: id {step.id} 이(가) {otherChapter.name} 에도 있습니다. 챕터 접두어(CH01_ 등)를 붙이는 편이 안전합니다.", chapter);
                        warnings++;
                    }
                    else
                    {
                        globalStepIds[step.id] = chapter;
                    }
                }

                if (step.NeedsDialogue && step.dialogue == null)
                {
                    Debug.LogWarning($"[StoryValidator] {where} ({step.id}): {step.kind} 항목인데 DialogueData 가 없습니다. 실행 시 건너뛰어집니다.", chapter);
                    warnings++;
                }

                if (chapter.dayCount > 0 && step.day > chapter.dayCount)
                {
                    Debug.LogError($"[StoryValidator] {where} ({step.id}): day {step.day} 가 챕터 일수 {chapter.dayCount} 를 넘습니다.", chapter);
                    errors++;
                }

                if (!string.IsNullOrEmpty(step.jumpToStepId) && chapter.IndexOfStep(step.jumpToStepId) < 0)
                {
                    Debug.LogError($"[StoryValidator] {where} ({step.id}): jumpToStepId {step.jumpToStepId} 에 해당하는 항목이 이 챕터에 없습니다.", chapter);
                    errors++;
                }

                if (step.kind == EStoryStepKind.Briefing) hasBriefing = true;
            }

            if (chapter.dayCount > 0 && !hasBriefing)
            {
                Debug.LogWarning($"[StoryValidator] {chapter.name}: Briefing 항목이 없습니다. 이 챕터는 도장이 찍히지 않습니다 (프롤로그라면 정상).", chapter);
                warnings++;
            }

            // nextChapters
            for (int i = 0; i < chapter.nextChapters.Count; i++)
            {
                ChapterBranch branch = chapter.nextChapters[i];
                if (branch == null || branch.chapter == null)
                {
                    Debug.LogError($"[StoryValidator] {chapter.name} nextChapters[{i}]: 챕터가 비어 있습니다.", chapter);
                    errors++;
                }
                else if (branch.chapter == chapter)
                {
                    Debug.LogWarning($"[StoryValidator] {chapter.name} nextChapters[{i}]: 자기 자신을 가리킵니다. 의도한 것인지 확인하세요.", chapter);
                    warnings++;
                }
            }
        }

        // ---- 결과 ----
        if (errors == 0 && warnings == 0)
            Debug.Log($"[StoryValidator] 통과. 챕터 {allChapters.Count}개, 항목 {globalStepIds.Count}개.");
        else
            Debug.Log($"[StoryValidator] 완료: 에러 {errors}개, 경고 {warnings}개.");
    }

    private static List<T> LoadAll<T>() where T : Object
    {
        var list = new List<T>();
        foreach (string guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}"))
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset != null) list.Add(asset);
        }
        return list;
    }
}
#endif
