using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

[Serializable]
public class CutSceneImageEntry
{
    [Tooltip("Ink 에서 부르는 이름. 영문 대문자와 밑줄로 쓴다 (예: TOY_SOLDIER). 바꾸면 Ink 도 함께 고쳐야 한다")]
    public string id;

    [Tooltip("에디터에서만 보는 메모. 어떤 장면인지 적어 둔다")]
    public string memo;

    [Tooltip("보여 줄 그림. 화면 비율이 달라도 찌그러지지 않고, 남는 자리는 검게 채워진다")]
    public AssetReferenceSprite image;
}

/// <summary>
/// 이미지 컷씬의 ID 와 그림을 짝지은 표. 게임 전체에 하나만 둔다.
///
/// 그림을 직접 참조하지 않고 AssetReference 로 둔다. 전체 화면 그림은 용량이 커서,
/// 직접 참조하면 표를 불러오는 순간 모든 그림이 한꺼번에 메모리에 올라간다.
///
/// 이 표를 저장하면 InkSnippetGenerator 가 VS Code 의 ID 자동 완성 목록을 새로 만든다.
/// Ink 에 적은 ID 가 이 표에 있는지는 "Red Ledger / Validate Story Data" 로 검사한다.
/// </summary>
[CreateAssetMenu(fileName = "CutSceneImageTable", menuName = "Scriptable Objects/CutScene/CutSceneImageTable")]
public class CutSceneImageTable : ScriptableObject
{
    public List<CutSceneImageEntry> entries = new();

    /// <summary>ID 로 항목을 찾는다. 없으면 null.</summary>
    public CutSceneImageEntry Find(string id)
    {
        foreach (CutSceneImageEntry entry in entries)
        {
            if (entry != null && entry.id == id) return entry;
        }
        return null;
    }
}
