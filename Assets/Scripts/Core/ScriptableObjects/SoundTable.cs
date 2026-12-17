using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class SoundEntry
{
    [Tooltip("Ink 와 코드에서 부르는 이름. 영문 대문자와 밑줄로 쓴다 (예: BOOTS_STEP). 바꾸면 Ink 도 함께 고쳐야 한다")]
    public string id;

    [Tooltip("에디터에서만 보는 메모. 어떤 소리인지 적어 둔다")]
    public string memo;

    [Tooltip("재생할 클립. 비어 있으면 경고만 남기고 소리 없이 넘어간다")]
    public AudioClip clip;

    [Tooltip("이 소리만의 크기. 설정창의 볼륨과 곱해진다")]
    [Range(0f, 1f)] public float volume = 1f;
}

/// <summary>
/// 사운드 ID 와 오디오 클립을 짝지은 표. 게임 전체에 하나만 둔다.
///
/// BGM / 효과음 / 루프를 나누지 않는다. 어떻게 재생할지는 부르는 함수(PlayBGM, PlaySFX, PlayLoop)가 정한다.
/// SoundManager 가 Addressables 주소로 불러오므로 씬마다 연결할 필요가 없다.
/// Ink 에 적은 ID 가 이 표에 있는지는 "Red Ledger / Validate Story Data" 로 검사한다.
/// </summary>
[CreateAssetMenu(fileName = "SoundTable", menuName = "Scriptable Objects/Sound/SoundTable")]
public class SoundTable : ScriptableObject
{
    public List<SoundEntry> entries = new();

    /// <summary>ID 로 항목을 찾는다. 없으면 null.</summary>
    public SoundEntry Find(string id)
    {
        foreach (SoundEntry entry in entries)
        {
            if (entry != null && entry.id == id) return entry;
        }
        return null;
    }
}
