using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "전체 UI 숨기기"의 대상. 이것이 붙은 UI 덩어리는 숨기기가 켜지면 보이지 않고 눌리지도 않는다.
/// 게임 화면의 UI 캔버스(대화창, 버튼)나 이미지 컷씬의 대화창처럼 "그림을 가리는 것"에 붙인다.
/// 배경/캐릭터/컷씬 그림 자체에는 붙이지 않는다.
///
/// 오브젝트를 끄지 않고 CanvasGroup 으로 숨긴다. DialogueManager 가 "DialogueTextBox" 태그의 활성 오브젝트를 찾기 때문에
/// 오브젝트를 꺼 버리면 숨긴 동안 대화창을 잃어버린다. (ExplorationHUD 와 같은 이유)
///
/// 이 컴포넌트가 붙은 오브젝트의 CanvasGroup 은 이 컴포넌트 전용이다. 다른 스크립트가 알파를 건드리는 CanvasGroup 과 같은 오브젝트에 두지 말 것.
///
/// 숨기는 조작은 화면의 UI 숨기기 버튼(UIHideButton)이, 되돌리는 조작은 화면 아무 곳 클릭(UIHideButton)과 Esc(PausePopup)가 한다.
/// 숨긴 동안에는 게임 입력을 막는다 (InputManager.SetPaused). 대사가 안 보이는 채로 넘어가거나 탐색 커서가 움직이지 않게 하기 위해서다.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class UIHideTarget : MonoBehaviour
{
    private static readonly List<UIHideTarget> _targets = new List<UIHideTarget>();

    /// <summary>지금 UI 가 숨겨져 있는가.</summary>
    public static bool IsHidden { get; private set; }

    /// <summary>숨김 상태가 바뀌었다. 되돌릴 클릭을 받는 쪽(UIHideButton)이 듣는다.</summary>
    public static event Action HiddenChanged;

    /// <summary>모든 대상을 숨기거나 되돌린다. 이미 그 상태면 아무 일도 하지 않는다.</summary>
    public static void SetAllHidden(bool hidden)
    {
        if (IsHidden == hidden) return;

        IsHidden = hidden;
        foreach (UIHideTarget target in _targets) target.Apply();

        InputManager.SetPaused(hidden);
        HiddenChanged?.Invoke();
    }

    // 에디터에서 도메인 리로드를 끄고 플레이해도 지난 플레이의 "숨김" 상태가 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsHidden = false;
        HiddenChanged = null;
        _targets.Clear();
    }

    private CanvasGroup _group;
    private bool _blocksRaycastsWhenShown;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _blocksRaycastsWhenShown = _group.blocksRaycasts;
    }

    private void OnEnable()
    {
        _targets.Add(this);
        Apply();   // 숨긴 도중에 새로 나타난 UI 도 숨긴 채로 시작한다
    }

    private void OnDisable()
    {
        _targets.Remove(this);
    }

    private void Apply()
    {
        _group.alpha = IsHidden ? 0f : 1f;
        _group.blocksRaycasts = !IsHidden && _blocksRaycastsWhenShown;
    }
}
