using PrimeTween;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public struct FadeConfig
{
    public bool isFade;
    public bool isWhite;
}

public class FadeCutScene : ACutScene
{
    [SerializeField] private List<GameObject> _textBoxes = new();
    [SerializeField] private float _fadeDuration = 1f;
    [SerializeField] private Image _backgroundImage;

    [SerializeField] private FadeConfig[] _modeConfigs = new FadeConfig[]
    {
        new FadeConfig { isWhite = false, isFade = true, },   // Mode 0
        new FadeConfig { isWhite = false, isFade = false,  }, // Mode 1
        new FadeConfig { isWhite = true,  isFade = true, },   // Mode 2
        new FadeConfig { isWhite = true,  isFade = false,  }, // Mode 3
    };

    private Color? _dialogueTextColor;
    public override Color? DialogueTextColor => _dialogueTextColor;

    private TextBoxLayer _layer;
    private Sequence _fadeSequence;

    public override bool IsShowing => _layer != null;

    // 프리팹이 만들어진 직후부터 첫 Show 까지 검은 화면이 먼저 보이지 않게 한다.
    void Awake()
    {
        GetComponent<CanvasGroup>().alpha = 0f;
    }

    // Mode 0 = 서서히, Mode 1 = 즉시 (_modeConfigs 참고)
    public override void Dismiss(bool immediate, Action<ACutScene> onComplete = null) => Hide(immediate ? 1 : 0, onComplete);

    public override void Show(int mode, Action<ACutScene> onComplete = null)
    {
        FadeConfig config = _modeConfigs[mode];
        _dialogueTextColor = config.isWhite ? Color.black : Color.white;

        // 이미 덮여 있는 화면을 이어받는 경우에도 색은 요청대로 맞춘다.
        // (앞 대화가 검은 화면으로 끝났는데 이번 대화가 흰 화면을 요청하는 경우 등)
        _backgroundImage.color = config.isWhite ? Color.white : Color.black;

        if (_layer != null)
        {
            Debug.LogWarning("FadeCutScene is already active. Show() called again without Hide().");
            onComplete?.Invoke(this);
            return;
        }

        gameObject.SetActive(true);

        _layer = TextBoxRouter.Instance.BeginLayer("FadeCutScene");

        _fadeSequence.Stop();

        int boxIndex = 0;
        foreach (var box in _textBoxes)
        {
            TextBoxRouter.Instance.RegisterTextBox(boxIndex, box.GetComponent<TextMeshProUGUI>());
            boxIndex++;
        }

        if (config.isFade)
        {
            // 페이드 아웃이 필요할 때만 시퀀스를 깔끔하게 딱 1번 생성해서 등록
            // 시작 알파는 트윈이 아니라 직접 대입한다. 0초 트윈을 같은 Group 에 넣으면 다음 트윈의 시작값에 반영되지 않는다.
            GetComponent<CanvasGroup>().alpha = 0f;
            var seq = Sequence.Create();
            seq.Group(Tween.Alpha(GetComponent<CanvasGroup>(), 1f, _fadeDuration, Ease.Linear));
            seq.OnComplete(() => onComplete?.Invoke(this)); // 페이드 아웃 완료 후 이벤트 진행 중임을 알림
            
            _fadeSequence = seq;
        }
        else
        {
            // 즉시 표시일 때는 트윈 시스템을 전혀 쓰지 않음
            GetComponent<CanvasGroup>().alpha = 1f; 
            onComplete?.Invoke(this);

            _fadeSequence = default; // 또는 null 처리 (구조에 따라 지정)
        }
    }

    public override void Hide(int mode, Action<ACutScene> onComplete = null)
    {
        FadeConfig config = _modeConfigs[mode];
        _dialogueTextColor = null;   // 숨기면 오버라이드 해제

        if (_layer == null)
        {
            Debug.LogWarning("FadeCutScene is not active. Hide() called without Show().");
            onComplete?.Invoke(this);
            return;
        }

        _fadeSequence.Stop();

        if (config.isFade)
        {
            // 페이드 인이 필요할 때만 시퀀스를 깔끔하게 딱 1번 생성해서 등록
            var seq = Sequence.Create();
            seq.Group(Tween.Alpha(GetComponent<CanvasGroup>(), 1f, 0f, Ease.Linear)); // 초기 알파값 설정
            seq.Group(Tween.Alpha(GetComponent<CanvasGroup>(), 0f, _fadeDuration, Ease.Linear));
            seq.OnComplete(() => {
                gameObject.SetActive(false);
                onComplete?.Invoke(this);
            }); // 페이드 인 완료 후 비활성화
            
            _fadeSequence = seq;
        }
        else
        {
            // 즉시 표시일 때는 트윈 시스템을 전혀 쓰지 않음
            GetComponent<CanvasGroup>().alpha = 0f;
            gameObject.SetActive(false);
            onComplete?.Invoke(this);
            _fadeSequence = default; // 또는 null 처리 (구조에 따라 지정)
        }

        TextBoxRouter.Instance?.RemoveLayer(_layer); // 모든 인덱스가 한 번에 원상복귀
        _layer = null;
    }

    void OnDisable()
    {
        _fadeSequence.Stop();
        
        foreach (var box in _textBoxes)
        {
            if (box != null)
            {
                var tmp = box.GetComponent<TextMeshProUGUI>();
                if (tmp != null)
                {
                    tmp.text = ""; // 말풍선 초기화
                }
            }
        }

        if (_layer != null)
        {
            TextBoxRouter.Instance?.RemoveLayer(_layer);
            _layer = null;
        }
    }
}