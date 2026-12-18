#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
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
///   SoundTable    : 에셋 누락 / 여러 개, ID 비어 있음 / 중복, 클립이 연결되지 않은 ID
///   Ink           : PlayBGM / PlaySFX / PlayLoop / StopLoop 에 적은 ID 가 SoundTable 에 없음
///   CutSceneImageTable : 에셋 누락 / 여러 개, ID 비어 있음 / 중복, 그림이 연결되지 않은 ID
///   Ink           : ShowImage / ShowProfile 에 적은 ID 가 CutSceneImageTable 에 없음
///   DialogueData  : 출연진에 프리팹이 없음, 캐릭터 ID 가 비어 있음 / 중복
///   Ink           : ShowCharacter / HideCharacter 에 적은 ID 가 그 대화의 출연진에 없음
///   DialogueData  : bgmId 가 SoundTable 에 없음 (비어 있으면 앞 대화의 BGM 을 이어 가는 것이므로 정상)
/// </summary>
public static class StoryValidator
{
    private const string InkFolder = "Assets/InkDialogues";

    // ~PlaySFX("BOOTS_STEP") 같은 줄에서 ID 를 꺼낸다. 변수로 넘긴 ID 는 실행해 봐야 알 수 있으므로 검사하지 않는다.
    private static readonly Regex SoundCall = new(@"\b(PlayBGM|PlaySFX|PlayLoop|StopLoop)\s*\(\s*""([^""]*)""\s*\)");
    private static readonly Regex ImageCall = new(@"\b(ShowImage|ShowProfile)\s*\(\s*""([^""]*)""\s*\)");

    private static readonly Regex CharacterCall = new(@"\b(ShowCharacter|HideCharacter)\s*\(\s*""([^""]*)""\s*\)");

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

        // ---- 3) SoundTable 과 Ink 의 사운드 ID ----
        ValidateSounds(ref errors, ref warnings);

        // ---- 4) CutSceneImageTable 과 Ink 의 이미지 ID ----
        ValidateImages(ref errors, ref warnings);

        // ---- 5) DialogueData 의 출연진과 Ink 의 캐릭터 ID ----
        ValidateCharacters(ref errors);

        // ---- 결과 ----
        if (errors == 0 && warnings == 0)
            Debug.Log($"[StoryValidator] 통과. 챕터 {allChapters.Count}개, 항목 {globalStepIds.Count}개.");
        else
            Debug.Log($"[StoryValidator] 완료: 에러 {errors}개, 경고 {warnings}개.");
    }

    private static void ValidateSounds(ref int errors, ref int warnings)
    {
        List<SoundTable> tables = LoadAll<SoundTable>();
        if (tables.Count != 1)
        {
            Debug.LogError($"[StoryValidator] SoundTable 에셋은 하나여야 합니다. 현재 {tables.Count}개.");
            errors++;
            if (tables.Count == 0) return;
        }

        SoundTable table = tables[0];
        var ids = new HashSet<string>();
        var withoutClip = new List<string>();

        for (int i = 0; i < table.entries.Count; i++)
        {
            SoundEntry entry = table.entries[i];
            if (entry == null || string.IsNullOrWhiteSpace(entry.id))
            {
                Debug.LogError($"[StoryValidator] {table.name} entries[{i}]: id 가 비어 있습니다.", table);
                errors++;
                continue;
            }
            if (!ids.Add(entry.id))
            {
                Debug.LogError($"[StoryValidator] {table.name} entries[{i}]: id {entry.id} 이(가) 중복됩니다.", table);
                errors++;
            }
            if (entry.clip == null) withoutClip.Add(entry.id);
        }

        if (withoutClip.Count > 0)
        {
            Debug.LogWarning($"[StoryValidator] {table.name}: 클립이 연결되지 않은 ID {withoutClip.Count}개: {string.Join(", ", withoutClip)}", table);
            warnings++;
        }

        ValidateInkIds(SoundCall, ids, nameof(SoundTable), ref errors);

        foreach (DialogueData dialogue in LoadAll<DialogueData>())
        {
            if (string.IsNullOrEmpty(dialogue.bgmId) || ids.Contains(dialogue.bgmId)) continue;

            Debug.LogError($"[StoryValidator] {dialogue.name}: bgmId {dialogue.bgmId} 이(가) SoundTable 에 없습니다.", dialogue);
            errors++;
        }
    }

    private static void ValidateImages(ref int errors, ref int warnings)
    {
        List<CutSceneImageTable> tables = LoadAll<CutSceneImageTable>();
        if (tables.Count != 1)
        {
            Debug.LogError($"[StoryValidator] CutSceneImageTable 에셋은 하나여야 합니다. 현재 {tables.Count}개.");
            errors++;
            if (tables.Count == 0) return;
        }

        CutSceneImageTable table = tables[0];
        var ids = new HashSet<string>();
        var withoutImage = new List<string>();

        for (int i = 0; i < table.entries.Count; i++)
        {
            CutSceneImageEntry entry = table.entries[i];
            if (entry == null || string.IsNullOrWhiteSpace(entry.id))
            {
                Debug.LogError($"[StoryValidator] {table.name} entries[{i}]: id 가 비어 있습니다.", table);
                errors++;
                continue;
            }
            if (!ids.Add(entry.id))
            {
                Debug.LogError($"[StoryValidator] {table.name} entries[{i}]: id {entry.id} 이(가) 중복됩니다.", table);
                errors++;
            }
            if (entry.image == null || entry.image.editorAsset == null) withoutImage.Add(entry.id);
        }

        if (withoutImage.Count > 0)
        {
            Debug.LogWarning($"[StoryValidator] {table.name}: 그림이 연결되지 않은 ID {withoutImage.Count}개: {string.Join(", ", withoutImage)}", table);
            warnings++;
        }

        ValidateInkIds(ImageCall, ids, nameof(CutSceneImageTable), ref errors);
    }

    private static void ValidateCharacters(ref int errors)
    {
        foreach (DialogueData dialogue in LoadAll<DialogueData>())
        {
            var ids = new HashSet<string>();
            for (int i = 0; i < dialogue.characters.Count; i++)
            {
                StageCharacter prefab = dialogue.characters[i].prefab;
                string problem =
                    prefab == null                        ? "프리팹이 비어 있습니다." :
                    string.IsNullOrWhiteSpace(prefab.Id)  ? $"{prefab.name} 의 ID 가 비어 있습니다." :
                    !ids.Add(prefab.Id)                   ? $"ID {prefab.Id} 이(가) 중복됩니다." : null;
                if (problem == null) continue;

                Debug.LogError($"[StoryValidator] {dialogue.name} characters[{i}]: {problem}", dialogue);
                errors++;
            }

            // Ink 원본은 컴파일된 JSON 과 같은 폴더에 같은 이름으로 있다.
            string inkPath = Path.ChangeExtension(AssetDatabase.GetAssetPath(dialogue.inkJSON), ".ink");
            if (File.Exists(inkPath)) ValidateInkFile(inkPath, CharacterCall, ids, $"{dialogue.name} 의 출연진", ref errors);
        }
    }

    /// <summary>Ink 파일 전체에서 call 에 걸리는 호출을 찾아, 적힌 ID 가 표에 있는지 본다. (그룹 1 = 함수 이름, 그룹 2 = ID)</summary>
    private static void ValidateInkIds(Regex call, HashSet<string> ids, string tableName, ref int errors)
    {
        foreach (string path in Directory.GetFiles(InkFolder, "*.ink", SearchOption.AllDirectories))
            ValidateInkFile(path, call, ids, tableName, ref errors);
    }

    private static void ValidateInkFile(string path, Regex call, HashSet<string> ids, string tableName, ref int errors)
    {
        string[] lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            string code = lines[i].Split("//")[0]; // 주석 제외
            foreach (Match match in call.Matches(code))
            {
                string id = match.Groups[2].Value;
                if (ids.Contains(id)) continue;

                string assetPath = path.Replace('\\', '/');
                Debug.LogError($"[StoryValidator] {assetPath}:{i + 1}: {match.Groups[1].Value} 의 ID {id} 이(가) {tableName} 에 없습니다.",
                    AssetDatabase.LoadMainAssetAtPath(assetPath));
                errors++;
            }
        }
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
