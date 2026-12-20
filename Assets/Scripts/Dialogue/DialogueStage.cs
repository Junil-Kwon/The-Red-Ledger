using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// =====================================================================================
//  DialogueStage
//
//  대화 씬의 "무대". DialogueData 를 받아 배경과 캐릭터를 배치한다. 씬에 하나만 둔다.
//  심문 씬과 내러티브 씬이 함께 쓴다. 내러티브 씬은 출연진 없이 배경만 바꾸는 데 쓴다.
//  씬 하나를 여러 대화가 돌려 쓰므로, 대화를 시작할 때마다 무대를 처음부터 다시 차린다.
//
//  화면에 보이기 전에 준비가 끝나는 이유
//    - 씬을 새로 불러온 경우 : 로딩 화면이 덮고 있는 동안 Apply 가 불린다.
//    - 같은 씬에서 이어지는 경우 : 로딩 화면이 없다. 무대가 달라지면 StoryDirector 가 Cover 로 화면을 먼저 덮는다.
//      앞 대화가 컷씬으로 화면을 덮은 채 끝났다면 그 뒤에서 바꾸면 되므로 덮지 않는다.
//
//  대화 도중의 등장과 퇴장은 Ink 가 ~ShowCharacter("ID") / ~HideCharacter("ID") 로 부른다.
//
//  무대는 DialogueData 만으로 정해진다. 앞 대화의 배경이나 캐릭터는 남지 않는다.
//  그래서 세이브를 불러와 중간부터 시작해도 같은 화면이 나온다.
// =====================================================================================
[DefaultExecutionOrder(-100)] // DialogueTESTER 가 Awake 에서 대화를 준비하므로 그보다 먼저 깨어나야 한다
public class DialogueStage : MonoBehaviour
{
    /// <summary>지금 씬의 무대. 탐색 씬처럼 무대가 없는 씬에서는 null.</summary>
    public static DialogueStage Current { get; private set; }

    [Header("무대")]
    [SerializeField] private SpriteRenderer _background;
    [SerializeField] private Transform _characterRoot;
    [Tooltip("대화 도중 등장하거나 퇴장할 때 걸리는 시간")]
    [SerializeField] private float _characterFadeDuration = 0.5f;

    [Header("가림막 (로딩 화면 없이 무대를 바꿀 때)")]
    [SerializeField] private CanvasGroup _cover;
    [SerializeField] private float _coverFadeDuration = 0.5f;

    // 겹쳐 선 캐릭터는 목록의 뒤쪽일수록 앞에 보인다.
    private const float CharacterDepthStep = 0.01f;

    // 대화가 첫 화면을 준비하는 동안 가림막을 걷지 않고 기다리는 최대 시간
    private const float HoldCoverMaxSeconds = 3f;

    private readonly Dictionary<StageCharacter, StageCharacter> _instances = new(); // 프리팹 → 만들어 둔 캐릭터(인스턴스). 숨겨 두었다가 다시 쓴다
    private readonly Dictionary<string, StageCharacter> _cast = new();               // ID → 지금 대화의 출연진
    private Sprite _defaultBackground;
    private Vector3 _defaultBackgroundScale;
    //private bool _defaultBackgroundFlipX;
    private bool _isSet; // 한 번이라도 무대를 차렸는가

    private void Awake()
    {
        Current = this;
        _defaultBackground = _background.sprite;
        _defaultBackgroundScale = _background.transform.localScale;
        //_defaultBackgroundFlipX = _background.flipX;
        _cover.alpha = 0f;
        _cover.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    // =================================================================================
    //  배치
    // =================================================================================

    /// <summary>배경과 캐릭터를 data 대로 다시 차린다. 배경이 비어 있으면 씬에 놓인 기본 배경을 쓴다.</summary>
    public void Apply(DialogueData data)
    {
        _isSet = true;
        SetBackground(BackgroundOf(data)); // 배경 이미지 배치

        // 캐릭터 배치 초기화
        foreach (StageCharacter character in _instances.Values) character.SetOnStage(false);
        _cast.Clear();
        
        // 캐릭터 배치
        for (int i = 0; i < data.characters.Count; i++)
        {
            CharacterPlacement placement = data.characters[i];
            if (placement.prefab == null)
            {
                Debug.LogError($"[DialogueStage] {data.name} 의 캐릭터 {i} 에 프리팹이 없습니다.", data);
                continue;
            }
            if (_cast.ContainsKey(placement.prefab.Id))
            {
                Debug.LogError($"[DialogueStage] {data.name} 의 캐릭터 {i}: ID {placement.prefab.Id} 이(가) 겹쳐 세우지 않습니다.", data);
                // 동일인물이 여럿 나오는 특수한 경우는 수정 필요
                continue;
            }

            // 나중에 등장할 캐릭터도 지금 만들어 둔다. 등장하는 순간에 만들면 화면이 끊길 수 있다.
            StageCharacter character = GetInstance(placement.prefab);
            character.transform.localPosition = PositionOf(data, i);
            character.SetOnStage(!placement.entersLater);
            _cast.Add(character.Id, character);
        }
    }

    private static Vector3 PositionOf(DialogueData data, int index)
    {
        Vector2 position = data.characters[index].position;
        return new Vector3(position.x, position.y, -index * CharacterDepthStep);
    }

    private Sprite BackgroundOf(DialogueData data) =>
        data.backgroundImage != null ? data.backgroundImage : _defaultBackground;

    /// <summary>
    /// 배경을 바꾼다. 그림마다 해상도가 다르므로 화면을 꽉 채우도록 크기를 맞춘다 (비율이 다르면 넘치는 쪽이 잘린다).
    /// 씬에 놓인 기본 배경만은 씬에서 정한 크기와 좌우 반전을 그대로 쓴다.
    /// </summary>
    private void SetBackground(Sprite sprite)
    {
        _background.sprite = sprite;

        if (sprite == null || sprite == _defaultBackground)
        {
            _background.transform.localScale = _defaultBackgroundScale;
            //_background.flipX = _defaultBackgroundFlipX;
            return;
        }

        Camera cam = Camera.main;
        float height = cam.orthographicSize * 2f;
        float width = height * cam.aspect;
        float scale = Mathf.Max(width / sprite.bounds.size.x, height / sprite.bounds.size.y);
        _background.transform.localScale = new Vector3(scale, scale, 1f);
        //_background.flipX = false;
    }

    private StageCharacter GetInstance(StageCharacter prefab)
    {
        if (!_instances.TryGetValue(prefab, out StageCharacter character))
        {
            character = Instantiate(prefab, _characterRoot);
            character.name = prefab.name;
            _instances.Add(prefab, character);
        }
        return character;
    }

    // =================================================================================
    //  등장과 퇴장
    // =================================================================================

    /// <summary>
    /// 출연진 한 명을 등장시키거나 퇴장시킨다. 이미 그 상태면 아무 일도 하지 않는다.
    /// 컷씬이나 가림막이 화면을 덮고 있으면 그 뒤에서 바로 바꾼다.
    /// </summary>
    public IEnumerator ChangeCharacter(string id, bool onStage)
    {
        if (!_cast.TryGetValue(id, out StageCharacter character))
        {
            Debug.LogError($"[DialogueStage] 이 대화의 출연진에 없는 캐릭터입니다: {id}. DialogueData 의 characters 를 확인하세요.");
            yield break;
        }
        if (character.IsOnStage == onStage) yield break; // 이미 그 상태면 아무 일도 하지 않는다

        bool isCovered = CutSceneManager.HasShowingCutScene || _cover.alpha >= 1f;
        if (isCovered) character.SetOnStage(onStage); // 가림막이 있다면 즉시 등장/퇴장
        else yield return character.FadeOnStage(onStage, _characterFadeDuration); // 가림막이 없으면 서서히 등장/퇴장
    }

    // =================================================================================
    //  가림막
    // =================================================================================

    /// <summary>
    /// data 로 바꾸는 모습이 플레이어에게 보이는가.
    /// 아직 아무것도 차리지 않았거나(= 방금 불러온 씬)(_isSet), 컷씬이 덮고 있거나(HasShowingCutScene), 무대가 그대로면(AlreadyLooksLike) 보이지 않는다.
    /// 앞 대화 도중에 등장하거나 퇴장한 캐릭터가 있을 수 있으므로, 앞 대화의 데이터가 아니라 지금 무대와 비교한다.
    /// </summary>
    public bool NeedsCover(DialogueData data) =>
        _isSet && !CutSceneManager.HasShowingCutScene && !AlreadyLooksLike(data);

    private bool AlreadyLooksLike(DialogueData data)
    {
        if (_background.sprite != BackgroundOf(data)) return false; // 배경 불일치

        int expected = 0;
        for (int i = 0; i < data.characters.Count; i++)
        {
            CharacterPlacement placement = data.characters[i];
            if (placement.prefab == null || placement.entersLater) continue;

            if (!_instances.TryGetValue(placement.prefab, out StageCharacter character) || !character.IsOnStage) return false; // 등장해야 하는 캐릭터가 없거나 무대에 없으면 불일치
            if (character.transform.localPosition != PositionOf(data, i)) return false; // 등장해야 하는 캐릭터가 있지만 위치가 다르면 불일치
            expected++;
        }

        int standing = 0;
        foreach (StageCharacter character in _instances.Values)
        {
            if (character.IsOnStage) standing++; 
        }
        return standing == expected; // 무대에 서 있는 캐릭터 수가 등장해야 하는 캐릭터 수와 다르면 불일치
    }

    /// <summary>
    /// 화면을 덮고, 다 덮이면 onCovered 를 부르고, 다시 걷는다.
    /// onCovered 에서 시작한 대화가 컷씬으로 시작하면 그 컷씬이 올라온 다음에 걷는다. (로딩 화면과 같은 규칙)
    /// </summary>
    public void Cover(Action onCovered)
    {
        StopAllCoroutines(); // 이 컴포넌트의 코루틴은 가림막뿐이다
        StartCoroutine(CoverRoutine(onCovered));
    }

    private IEnumerator CoverRoutine(Action onCovered)
    {
        _cover.gameObject.SetActive(true);
        yield return FadeCover(1f);

        // 여기서 예외가 새어 나가면 코루틴이 멈춰 화면이 덮인 채로 남는다.
        try { onCovered?.Invoke(); }
        catch (Exception e) { Debug.LogException(e, this); }

        yield return null; // 배치하느라 길어진 프레임을 넘긴다

        float waited = 0f;
        while (DialogueManager.Instance.IsEventPlaying && waited < HoldCoverMaxSeconds)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        yield return FadeCover(0f);
        _cover.gameObject.SetActive(false);
    }

    private IEnumerator FadeCover(float target)
    {
        while (!Mathf.Approximately(_cover.alpha, target))
        {
            float step = Time.unscaledDeltaTime / Mathf.Max(_coverFadeDuration, 0.01f);
            _cover.alpha = Mathf.MoveTowards(_cover.alpha, target, step);
            yield return null;
        }
    }
}
