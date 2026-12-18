using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>심문 무대의 출연진 한 명. 대화 도중에 등장하는 캐릭터도 미리 적어 둔다.</summary>
[Serializable]
public struct CharacterPlacement
{
    [Tooltip("캐릭터 프리팹 (Assets/Prefabs/Characters). ID 와 그림은 프리팹에 들어 있다")]
    public StageCharacter prefab;

    [Tooltip("스프라이트 피벗이 놓일 위치. 화면 가운데가 (0, 0) 이고 세로는 -5 ~ 5 다")]
    public Vector2 position;

    [Tooltip("켜면 처음에는 보이지 않는다. Ink 에서 ~ShowCharacter(\"ID\") 를 부르면 등장한다")]
    public bool entersLater;
}

[CreateAssetMenu(fileName = "NewDialogueData", menuName = "Scriptable Objects/Story/DialogueData")]
public class DialogueData : ScriptableObject
{
    [Header("Ink 데이터")]
    public TextAsset inkJSON; // 실행할 Ink 파일

    [Header("배경 이미지")]
    [Tooltip("비워 두면 씬에 놓인 기본 배경을 쓴다. 내러티브 씬은 기본 배경이 없어 검은 화면이 된다")]
    public Sprite backgroundImage; // 배경 이미지

    [Header("심문 무대의 출연진(기본 좌측부터)")]
    [Tooltip("이 대화에 나오는 캐릭터 전원. 비워 두면 아무도 없다. 겹치면 뒤에 적은 캐릭터가 앞에 보인다")]
    public List<CharacterPlacement> characters = new();
    
    [Header("사운드")]
    [Tooltip("대화를 시작할 때 재생할 BGM 의 ID. SoundTable 에 등록된 것을 쓴다. 비워 두면 앞 대화의 BGM 을 이어 간다")]
    public string bgmId;
}