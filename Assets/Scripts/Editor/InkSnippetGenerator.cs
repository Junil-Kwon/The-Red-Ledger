#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ink 에서 부르는 함수와 그 인자를 자동 완성으로 고를 수 있게, VS Code 스니펫 파일을 만든다.
///
/// 함수 목록은 Generate() 의 snippets 다. 필요 없는 함수는 그 줄을 지우거나 주석 처리하고 메뉴를 한 번 실행한다.
/// DialogueManager.BindExternalFunctions 에 함수를 추가하면 여기에도 한 줄 추가한다.
///
/// CutSceneImageTable, SoundTable, 캐릭터 프리팹을 저장하면 저절로 실행되므로, ID 가 늘어도 손댈 것이 없다.
/// 파일이 지워졌을 때는 메뉴 "Red Ledger / Generate Ink Snippets" 로 다시 만든다.
/// 결과 파일(.vscode/ink.code-snippets)은 매번 통째로 새로 쓰므로 직접 고치지 않는다.
/// </summary>
public class InkSnippetGenerator : AssetPostprocessor
{
    private const string OutputPath = ".vscode/ink.code-snippets"; // 프로젝트 폴더 기준
    private const string CharacterFolder = "Assets/Prefabs/Characters";

    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (string path in imported)
        {
            System.Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
            bool isCharacter = type == typeof(GameObject) && AssetDatabase.LoadAssetAtPath<StageCharacter>(path) != null;
            if (type != typeof(CutSceneImageTable) && type != typeof(SoundTable) && !isCharacter) continue;

            Generate();
            return;
        }
    }

    [MenuItem("Red Ledger/Generate Ink Snippets")]
    public static void Generate()
    {
        List<string> images = Load<CutSceneImageTable>().SelectMany(table => table.entries).Select(entry => entry.id).ToList();
        List<string> sounds = Load<SoundTable>().SelectMany(table => table.entries).Select(entry => entry.id).ToList();
        List<string> characters = AssetDatabase.FindAssets("t:Prefab", new[] { CharacterFolder })
            .Select(guid => AssetDatabase.LoadAssetAtPath<StageCharacter>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(character => character != null).Select(character => character.Id).ToList();

        var snippets = new List<string>
        {
            // 컷씬
            Snippet("ShowImage", TextChoice(images)),
            Snippet("HideImage"),
            Snippet("PlayCutScene", TextChoice(System.Enum.GetNames(typeof(CutSceneType)))),
            Snippet("Wait", "${1:1}"),

            // 심문 캐릭터
            Snippet("ShowCharacter", TextChoice(characters)),
            Snippet("HideCharacter", TextChoice(characters)),

            // 사운드
            Snippet("PlayBGM", TextChoice(sounds)),
            Snippet("PlaySFX", TextChoice(sounds)),
            Snippet("PlayLoop", TextChoice(sounds)),
            Snippet("StopLoop", TextChoice(sounds)),

            // 심문, 스토리 진행
            Snippet("AddIntel", "${1:1}"),
            Snippet("AddCreativeFlagCount"),
            Snippet("UpdateStatusRecoveryCount", "${1|true,false|}"),
            Snippet("TriggerStoryFlag", "\"${1:FLAG_ID}\""),
            Snippet("GetObjectiveState", isValue: true),

            // 브리핑 (프로파일 그림도 CutSceneImageTable 에 등록한다)
            Snippet("ShowProfile", TextChoice(images)),
            Snippet("StampProfile"),
            Snippet("HideProfile"),
            Snippet("GetLastObjectiveState", isValue: true),
            Snippet("GetChapterStamp", isValue: true),
            Snippet("GetRedStampCount", isValue: true),
        };

        var json = new StringBuilder();
        json.Append("// 자동 생성된 파일입니다. 직접 고치지 마세요. (InkSnippetGenerator.cs)\n{\n");
        json.Append(string.Join(",\n", snippets));
        json.Append("\n}\n");

        string content = json.ToString();
        if (File.Exists(OutputPath) && File.ReadAllText(OutputPath).Replace("\r\n", "\n") == content) return;

        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        File.WriteAllText(OutputPath, content);
        Debug.Log($"[InkSnippetGenerator] {OutputPath} 갱신. 이미지 {images.Count}개, 사운드 {sounds.Count}개, 캐릭터 {characters.Count}개.");
    }

    /// <summary>
    /// 함수 하나의 스니펫. argument 는 괄호 안에 들어갈 VS Code 스니펫 문법이며, 인자가 없으면 비워 둔다.
    /// isValue 는 값을 돌려받아 조건이나 대입에 쓰는 함수다. 줄 앞에 ~ 를 붙이지 않는다.
    /// </summary>
    private static string Snippet(string function, string argument = "", bool isValue = false)
    {
        // prefix 에도 ~ 를 넣는다. 빼면 ~ 를 먼저 치고 고른 경우 ~~ShowImage 가 된다.
        string name = isValue ? function : $"~{function}";

        return $"  \"{function}\": {{\n" +
               $"    \"scope\": \"ink\",\n" +
               $"    \"prefix\": \"{name}\",\n" +
               $"    \"body\": \"{EscapeJson($"{name}({argument})")}\"\n" +
               $"  }}";
    }

    /// <summary>따옴표로 감싼 선택 목록. 고를 것이 없으면 직접 적는 자리로 둔다.</summary>
    private static string TextChoice(IEnumerable<string> ids)
    {
        // 선택 목록에서 특별한 뜻을 가진 글자는 앞에 \ 를 붙여야 한다.
        var choices = ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().Select(id => Regex.Replace(id, @"[\\,|]", @"\$0")).ToList();
        return choices.Count > 0 ? $"\"${{1|{string.Join(",", choices)}|}}\"" : "\"${1:ID}\"";
    }

    private static string EscapeJson(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"");

    private static IEnumerable<T> Load<T>() where T : Object =>
        AssetDatabase.FindAssets($"t:{typeof(T).Name}")
            .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(asset => asset != null);
}
#endif
