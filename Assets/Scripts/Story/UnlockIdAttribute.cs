using UnityEngine;

/// <summary>
/// 해금 ID 를 담는 string 필드(또는 string 목록)에 붙인다.
/// 인스펙터에서 직접 타이핑하는 대신 StoryIds.Unlock 에 정의된 상수 중에서 고르게 되어 오타가 생기지 않는다.
/// (그리는 쪽은 Editor/UnlockIdDrawer)
/// </summary>
public class UnlockIdAttribute : PropertyAttribute { }
