using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 프로젝트의 모든 StoryChapter 를 모아 두는 목록.
///
/// 세이브 파일에는 chapterId 문자열만 들어 있으므로, 로드할 때 그 문자열을
/// 실제 StoryChapter 에셋으로 되돌릴 "전화번호부"가 필요하다. 그 역할을 한다.
/// StoryDirector 가 인스펙터로 이 에셋 하나를 참조한다.
///
/// 새 챕터 에셋을 만들면 반드시 chapters 에 등록할 것.
/// (등록 누락은 에디터 메뉴 "Red Ledger/Validate Story Data" 가 잡아 준다)
/// </summary>
[CreateAssetMenu(fileName = "StoryDatabase", menuName = "Scriptable Objects/Story/StoryDatabase")]
public class StoryDatabase : ScriptableObject
{
    [Tooltip("새 게임을 시작할 때 진입하는 챕터. 보통 프롤로그")]
    public StoryChapter startingChapter;

    [Tooltip("게임에 존재하는 모든 챕터. 순서는 상관없다 (ID 로 찾는다)")]
    public List<StoryChapter> chapters = new List<StoryChapter>();

    // 매 조회마다 리스트를 훑지 않도록 첫 조회 때 사전을 만든다.
    private Dictionary<string, StoryChapter> _lookup;

    /// <summary>
    /// chapterId 로 챕터 에셋을 찾는다. 없으면 null.
    /// logIfMissing 이 true 면(기본) 못 찾았을 때 에러 로그를 남긴다.
    /// 세이브 라벨 생성처럼 "없어도 되는" 조회는 false 로 부른다.
    /// </summary>
    public StoryChapter GetChapter(string chapterId, bool logIfMissing = true)
    {
        if (_lookup == null)
        {
            _lookup = new Dictionary<string, StoryChapter>();
            foreach (StoryChapter chapter in chapters)
            {
                if (chapter == null || string.IsNullOrEmpty(chapter.chapterId)) continue;
                if (_lookup.ContainsKey(chapter.chapterId))
                {
                    Debug.LogError($"[StoryDatabase] chapterId 중복: {chapter.chapterId}");
                    continue;
                }
                _lookup.Add(chapter.chapterId, chapter);
            }
        }

        if (!string.IsNullOrEmpty(chapterId) && _lookup.TryGetValue(chapterId, out StoryChapter found))
            return found;

        if (logIfMissing)
            Debug.LogError($"[StoryDatabase] 챕터를 찾을 수 없습니다: {chapterId}. StoryDatabase.chapters 에 등록했는지 확인하세요.");
        return null;
    }

    // 에디터에서 목록을 고치면 캐시를 버린다.
    private void OnValidate() => _lookup = null;
}
