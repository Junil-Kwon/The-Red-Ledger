using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// =====================================================================================
//  InputManager
//
//  입력 액션(PlayActions)의 유일한 주인. 어떤 액션 맵을 켤지도 여기서만 정한다.
//
//  액션 맵은 동시에 여러 개가 켜진다.
//    Common      : 마우스 위치, 뒤로(Esc).       로딩 중만 빼고 항상
//    Dialogue    : 클릭, 대사 넘기기, 선택지.    탐색/심문 공용. 일시정지 중에는 끔
//    Exploration : 커서 이동, 말 걸기(E).        탐색 씬에서 잠금이 없을 때만 (ExplorationField 가 알려 준다)
//    MenuUI      : 메뉴 전용 키.                 일시정지 중에만
//
//  맵을 직접 Enable()/Disable() 하지 말 것. 바깥에서는 "지금 어떤 상태인가"만 알려 주고(Set~),
//  맵은 RefreshActionMaps() 가 상태 전체를 보고 매번 새로 정한다.
//  그래야 "대화 중에 일시정지했다가 풀었더니 탐색 이동까지 켜졌다" 같은 일이 생기지 않는다.
//
//  키를 추가할 때는 동시에 켜지는 맵끼리 키가 겹치지 않게 한다. 겹치면 한 번 눌러도 양쪽이 다 반응한다.
// =====================================================================================
public class InputManager
{
    private static PlayActions _input;

    public static PlayActions Input
    {
        get { EnsureInitialized(); return _input; }
    }

    private static bool _isShutdown = false;

    private static bool _isLoading = false;
    private static bool _isExplorationActive = false;

    /// <summary>일시정지 중인가.</summary>
    public static bool IsPaused { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureInitialized()
    {
        if (_input != null || _isShutdown) return;

        _input = new PlayActions();
        _input.Dialogue.Click.performed += PerformInteraction;
        RefreshActionMaps();

        Application.quitting += Shutdown;
    }

    private static void Shutdown()
    {
        if (_input == null) return;
        _isShutdown = true;
        _input.Dialogue.Click.performed -= PerformInteraction;
        _input.Dispose();
        _input = null;
    }

    // =================================================================================
    //  상태 알리기
    // =================================================================================

    /// <summary>씬 로딩의 시작과 끝을 알린다. 로딩 중에는 모든 맵이 꺼진다.</summary>
    public static void SetLoading(bool isLoading)
    {
        _isLoading = isLoading;
        RefreshActionMaps();
    }

    /// <summary>탐색 커서를 조작할 수 있는 상태인지 알린다. ExplorationField 가 부른다.</summary>
    public static void SetExplorationActive(bool isActive)
    {
        _isExplorationActive = isActive;
        RefreshActionMaps();
    }

    /// <summary>
    /// 일시정지를 켜고 끈다. 입력 맵만 바꾸며, 화면 표시는 일시정지 UI 가 맡는다.
    /// 일시정지 창(PausePopup)과 설정 창(SettingsPopup)이 떠 있는 동안 켜 둔다.
    /// UI 를 숨긴 동안(UIHideTarget)에도 켜 둔다.
    /// Esc(Common/Back) 가 무엇을 하는지는 PausePopup.OnBackKey 가 정한다.
    /// </summary>
    public static void SetPaused(bool isPaused)
    {
        IsPaused = isPaused;
        RefreshActionMaps();

        if (isPaused)
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto); // 기본 커서로 변경
        }
        /*
        else
        {
            // ★ Resources.Load는 최초 1회만 실행되도록 캐싱 처리
            if (crosshair == null)
            {
                crosshair = Resources.Load<Texture2D>("Crosshair");
            }

            if (crosshair != null)
            {
                Cursor.SetCursor(crosshair, new Vector2(crosshair.width / 2f, crosshair.height / 2f), CursorMode.Auto);
            }
        }
        */
    }

    // =================================================================================
    //  액션 맵
    // =================================================================================

    /// <summary>현재 상태를 보고 각 맵을 켤지 끌지 정한다. 맵을 켜고 끄는 곳은 여기뿐이다.</summary>
    private static void RefreshActionMaps()
    {
        EnsureInitialized();
        if (_input == null) return;

        bool isPlayable = !_isLoading && !IsPaused;

        SetMapEnabled(_input.Common, !_isLoading);
        SetMapEnabled(_input.Dialogue, isPlayable);
        SetMapEnabled(_input.Exploration, isPlayable && _isExplorationActive);
        SetMapEnabled(_input.MenuUI, !_isLoading && IsPaused);
    }

    private static void SetMapEnabled(InputActionMap map, bool enabled)
    {
        if (map.enabled == enabled) return;

        if (enabled) map.Enable();
        else map.Disable();
    }

    // =================================================================================
    //  마우스
    // =================================================================================

    static readonly List<RaycastResult> s_results = new();
    static PointerEventData s_eventData;

    public static bool IsPointerOverUI()
    {
        s_eventData ??= new PointerEventData(EventSystem.current);
        s_eventData.position = _input.Common.Point.ReadValue<Vector2>();

        s_results.Clear();
        EventSystem.current.RaycastAll(s_eventData, s_results);
        
        foreach (var result in s_results) // 이미 앞에서부터 정렬됨
        {
            var go = result.gameObject;
            if (go.CompareTag("NoneFunctionalUI") || go.CompareTag("DialogueTextBox"))
                continue;

            return true; // 처음 만난 "의미 있는" UI가 최상단 → 이것이 클릭을 받는다
        }
        return false;
    }

    // 월드 공간 클릭 시 상호작용 수행
    private static void PerformInteraction(InputAction.CallbackContext ctx)
    {
        if (IsPointerOverUI()) return; // UI 위에서 클릭한 경우 대화 진행 방지

        // 사용자가 월드 공간을 클릭함 -> 레이캐스트로 아이템 탐색
        Vector2 mousePosition = _input.Common.Point.ReadValue<Vector2>();
        Debug.Log($" 클릭 감지! 좌표: {mousePosition}");
        Ray ray = Camera.main.ScreenPointToRay(mousePosition);

        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            /*
            // 맞은 물체에서 IInteractable 인터페이스를 가져옴
            IInteractable interactable = hit.collider.GetComponent<IInteractable>();

            if (interactable != null)
            {
                interactable.OnInteract(); // 해당 오브젝트가 구현한 로직이 알아서 실행됨!
            }
            */
        }
    }
}
