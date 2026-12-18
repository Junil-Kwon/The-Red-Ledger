using System;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================================
//  ProfileCutScene
//
//  브리핑에서 화면 전체를 덮는 피심문자 프로파일. 프로파일 그림 위에 베크만의 도장이 찍힌다.
//  그림을 띄우고 걷는 방식, 그림 위의 대사 박스는 ImageCutScene 그대로다. 여기에 도장만 더한다.
//
//  프로파일 그림은 다른 컷씬 그림과 같이 CutSceneImageTable 에 ID 로 등록하고, Ink 에서 부른다.
//
//      ~ShowProfile("ID")            프로파일이 올라온다. 도장도 대사 박스도 없는 상태다
//      ~StampProfile()               이 챕터의 도장이 찍힌다. 어떤 도장인지는 Ink 가 아니라 챕터 기록이 정한다.
//                                    다 찍히면 대사 박스가 아래에서 올라온다
//      (베크만의 반응 대사)            올라온 박스에 나온다
//      ~PlayCutScene("FadeInSTD")    암전하고 끝낸다. 다음 대화는 암전 뒤에서 배경을 바꾸고 화면을 밝히며 시작한다
//
//  암전 없이 끝내면 다음 대화가 시작하면서 프로파일을 서서히 걷는다. 대화 도중에 걷으려면 ~HideProfile() 을 부른다.
//
//  도장이 찍힐 자리는 프리팹(Profile Canvas)의 Stamp 오브젝트 위치다. 화면 가운데를 기준으로 놓여 있으므로
//  16:9 그림이면 화면 비율이 달라져도 그림의 같은 자리에 찍힌다.
// =====================================================================================
public class ProfileCutScene : ImageCutScene
{
    /// <summary>도장 종류별 모습. 그림을 비워 두면 프리팹에 놓인 도장 그림에 색만 입힌다.</summary>
    [Serializable]
    private struct StampLook
    {
        public Sprite sprite;
        public Color color;
    }

    [Header("도장")]
    [SerializeField] private Image _stamp;
    [SerializeField] private StampLook _redStamp = new() { color = new Color(0.72f, 0.08f, 0.08f, 0.9f) };
    [SerializeField] private StampLook _blackStamp = new() { color = new Color(0.08f, 0.08f, 0.08f, 0.9f) };
    [SerializeField] private StampLook _fadedStamp = new() { color = new Color(0.35f, 0.35f, 0.35f, 0.35f) };
    [Tooltip("찍기 전에 뜸을 들이는 시간(초)")]
    [SerializeField] private float _stampDelay = 0.6f;
    [Tooltip("도장이 내려와 찍히는 데 걸리는 시간(초)")]
    [SerializeField] private float _stampDuration = 0.15f;
    [Tooltip("내려오기 시작할 때의 크기. 찍히면 1 이 된다")]
    [SerializeField] private float _stampStartScale = 1.8f;
    [Tooltip("찍힌 뒤 다음으로 넘어가기 전에 머무는 시간(초)")]
    [SerializeField] private float _stampHold = 0.8f;

    [Header("대사 박스")]
    [Tooltip("도장이 찍힌 뒤 대사 박스가 아래에서 올라오는 데 걸리는 시간(초)")]
    [SerializeField] private float _textPanelRiseDuration = 0.4f;

    private Sequence _stampSequence;
    private Sprite _defaultStampSprite;
    private float _textPanelRestY;   // 프리팹에 놓인 대사 박스의 자리
    private bool _isTextPanelRaised; // 도장 뒤에 박스를 올렸는가. 올린 뒤로는 대사 사이에도 박스가 남는다

    // 도장을 찍지 않고 대사부터 쓴 경우에는 이미지 컷씬처럼 대사가 있을 때만 제자리에 보인다.
    protected override bool ShowsTextPanel => _isTextPanelRaised || base.ShowsTextPanel;

    protected override void Awake()
    {
        base.Awake();
        _defaultStampSprite = _stamp.sprite;
        _stamp.enabled = false;
        _textPanelRestY = TextPanelRect.anchoredPosition.y;
    }

    /// <summary>프로파일을 올린다. 다른 프로파일로 바꿀 때도 도장은 찍히지 않은 상태로 돌아간다.</summary>
    public override void Show(int mode, Action<ACutScene> onComplete = null)
    {
        ClearStamp();
        LowerTextPanel();
        base.Show(mode, onComplete);
    }

    /// <summary>
    /// 프로파일에 도장을 찍는다. 찍힌 뒤 잠깐 머물고, 대사 박스가 아래에서 올라온 다음 onComplete 를 부른다.
    /// 프로파일이 떠 있지 않으면 바로 부른다.
    /// </summary>
    public void Stamp(EStamp stamp, Action onComplete = null)
    {
        if (!IsShowing)
        {
            Debug.LogWarning("ProfileCutScene: 프로파일이 떠 있지 않아 도장을 찍을 수 없습니다. ShowProfile 을 먼저 부르세요.");
            onComplete?.Invoke();
            return;
        }

        StampLook look = stamp switch
        {
            EStamp.Red   => _redStamp,
            EStamp.Faded => _fadedStamp,
            _            => _blackStamp,
        };

        ClearStamp();
        _stamp.sprite = look.sprite != null ? look.sprite : _defaultStampSprite;

        Color transparent = look.color;
        transparent.a = 0f;

        // 시작값을 직접 넘긴다. 끝값만 넘기면 트윈을 만든 순간(뜸 들이기 전)의 값에서 출발한다.
        _stampSequence = Sequence.Create()
            .ChainDelay(_stampDelay)
            .ChainCallback(() => _stamp.enabled = true)
            .Chain(Tween.Scale(_stamp.transform, _stampStartScale, 1f, _stampDuration, Ease.InCubic))
            .Group(Tween.Color(_stamp, transparent, look.color, _stampDuration, Ease.OutQuad))
            .ChainDelay(_stampHold);

        // 이미 올라와 있으면 (도장을 다시 찍는 경우) 제자리에 둔다.
        if (_isTextPanelRaised)
        {
            SetTextPanelY(_textPanelRestY);
        }
        else
        {
            float hiddenY = -TextPanelRect.rect.height; // 박스 윗변이 화면 아랫변에 닿는 자리
            _stampSequence
                .ChainCallback(() =>
                {
                    SetTextPanelY(hiddenY);
                    _isTextPanelRaised = true;
                })
                .Chain(Tween.UIAnchoredPositionY(TextPanelRect, hiddenY, _textPanelRestY, _textPanelRiseDuration, Ease.OutCubic));
        }

        _stampSequence.OnComplete(() => onComplete?.Invoke());
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        ClearStamp();
        LowerTextPanel();
    }

    private void ClearStamp()
    {
        _stampSequence.Stop();
        _stamp.enabled = false;
    }

    /// <summary>대사 박스를 "아직 올리지 않은" 상태로 되돌린다. 자리는 제자리에 둔다 (도장 없이 대사를 쓰는 경우를 위해).</summary>
    private void LowerTextPanel()
    {
        _isTextPanelRaised = false;
        SetTextPanelY(_textPanelRestY);
    }

    private void SetTextPanelY(float y)
    {
        Vector2 position = TextPanelRect.anchoredPosition;
        position.y = y;
        TextPanelRect.anchoredPosition = position;
    }
}
