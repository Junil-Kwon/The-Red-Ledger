using System;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

// =====================================================================================
//  ImageCutScene
//
//  직접 그린 그림 한 장을 화면에 띄우는 컷씬. 그림마다 클래스를 만들지 않고 이것 하나로 전부 처리한다.
//  그림은 CutSceneImageTable 에 ID 로 등록하고, Ink 에서 ~ShowImage("ID") / ~HideImage() 로 부른다.
//
//  화면 비율 : 그림 전체가 보이도록 맞추고 남는 자리는 검게 채운다 (Image.preserveAspect). 찌그러지거나 잘리지 않는다.
//  그림 교체 : 이미 떠 있을 때 다시 부르면 앞 그림 위로 새 그림이 서서히 나타난다 (크로스페이드).
//  대사      : 그림 위 전용 텍스트 박스에 나온다. 글자가 없는 동안에는 박스를 숨기므로 그림만 보여 줄 수도 있다.
//
//  화면 순서는 대화창(0) < 이 컷씬(10) < 선택지(15) < 페이드(20) < 팝업(50) 이다.
//    - 선택지는 그림 위에 나온다. (DialogueManager.RaiseChoicesAboveImage)
//    - 페이드로 덮인 화면 뒤에서 ShowImage 를 불렀다면 FadeOut 전에는 대사를 넣지 않는다.
//      대사는 나중에 올라온 이 컷씬의 텍스트 박스로 가는데, 그 박스가 아직 페이드에 가려져 있다.
// =====================================================================================
public class ImageCutScene : ACutScene
{
    public const int ModeFade = 0;
    public const int ModeImmediate = 1;

    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private Image _previousImage; // 교체되는 동안 아래에 깔리는 앞 그림
    [SerializeField] private Image _currentImage;
    [SerializeField] private Image _textPanel;
    [SerializeField] private TextMeshProUGUI _textBox;

    [SerializeField] private float _fadeDuration = 1f;
    [SerializeField] private float _crossFadeDuration = 1f;

    private TextBoxLayer _layer;
    private Sequence _sequence;

    // 화면에 쓰는 동안 그림을 붙잡아 두는 핸들. 다 쓰면 놓아 메모리에서 내린다.
    private AsyncOperationHandle<Sprite> _previousHandle;
    private AsyncOperationHandle<Sprite> _currentHandle;
    private AsyncOperationHandle<Sprite> _nextHandle;

    public override bool IsShowing => _layer != null;

    // 프리팹이 만들어진 직후부터 첫 Show 까지, 그림을 불러오는 동안 빈 화면이 보이지 않게 한다.
    protected virtual void Awake()
    {
        _canvasGroup.alpha = 0f;
    }

    public override void Dismiss(bool immediate, Action<ACutScene> onComplete = null) =>
        Hide(immediate ? ModeImmediate : ModeFade, onComplete);

    /// <summary>다음 Show 에서 보여 줄 그림을 정한다. 불러온 핸들을 넘겨받아 해제까지 맡는다.</summary>
    public void SetNextImage(AsyncOperationHandle<Sprite> handle)
    {
        Release(ref _nextHandle);
        _nextHandle = handle;
    }

    public override void Show(int mode, Action<ACutScene> onComplete = null)
    {
        if (!_nextHandle.IsValid())
        {
            Debug.LogWarning("ImageCutScene: 보여 줄 그림이 없습니다. SetNextImage() 를 먼저 부르세요.");
            onComplete?.Invoke(this);
            return;
        }

        _sequence.Stop();
        ClearPreviousImage();

        bool isSwap = IsShowing;
        bool isFade = mode == ModeFade;

        if (isSwap)
        {
            _previousImage.sprite = _currentImage.sprite;
            _previousImage.enabled = true;
            SetAlpha(_previousImage, 1f);
            _previousHandle = _currentHandle;
        }
        else
        {
            Release(ref _currentHandle); // 사라지는 도중에 다시 불린 경우 앞 그림이 남아 있다
            gameObject.SetActive(true);
            _layer = TextBoxRouter.Instance.BeginLayer("ImageCutScene");
            _layer.Set(0, _textBox);
        }

        _currentHandle = _nextHandle;
        _nextHandle = default;
        _currentImage.sprite = _currentHandle.Result;
        _textBox.text = ""; // 앞 그림의 대사가 새 그림 위에 남지 않게 한다

        if (!isFade)
        {
            _canvasGroup.alpha = 1f;
            SetAlpha(_currentImage, 1f);
            ClearPreviousImage();
            onComplete?.Invoke(this);
            return;
        }

        _sequence = Sequence.Create();
        if (isSwap)
        {
            _canvasGroup.alpha = 1f;
            SetAlpha(_currentImage, 0f);
            _sequence.Group(Tween.Alpha(_currentImage, 1f, _crossFadeDuration, Ease.Linear));

            // 모양이 같으면 앞 그림은 그대로 둔다. 함께 흐려지면 중간에 검은 배경이 비쳐 어두워진다.
            // 모양이 다르면 새 그림 밖으로 앞 그림의 가장자리가 남으므로 함께 사라지게 한다.
            if (!HasSameAspect(_previousImage.sprite, _currentImage.sprite))
                _sequence.Group(Tween.Alpha(_previousImage, 0f, _crossFadeDuration, Ease.Linear));
        }
        else
        {
            SetAlpha(_currentImage, 1f);
            _canvasGroup.alpha = 0f;
            _sequence.Group(Tween.Alpha(_canvasGroup, 1f, _fadeDuration, Ease.Linear));
        }

        _sequence.OnComplete(() =>
        {
            ClearPreviousImage();
            onComplete?.Invoke(this);
        });
    }

    public override void Hide(int mode, Action<ACutScene> onComplete = null)
    {
        if (!IsShowing)
        {
            Debug.LogWarning("ImageCutScene is not active. Hide() called without Show().");
            onComplete?.Invoke(this);
            return;
        }

        _sequence.Stop();
        RemoveTextLayer();

        if (mode != ModeFade)
        {
            gameObject.SetActive(false); // 나머지는 OnDisable 이 정리한다
            onComplete?.Invoke(this);
            return;
        }

        _sequence = Sequence.Create()
            .Group(Tween.Alpha(_canvasGroup, 0f, _fadeDuration, Ease.Linear))
            .OnComplete(() =>
            {
                gameObject.SetActive(false);
                onComplete?.Invoke(this);
            });
    }

    /// <summary>대사 박스. 박스를 움직이는 연출을 더하는 쪽(ProfileCutScene)이 쓴다.</summary>
    protected RectTransform TextPanelRect => _textPanel.rectTransform;

    /// <summary>지금 대사 박스를 보일 것인가. 대사가 있을 때만 보인다.</summary>
    protected virtual bool ShowsTextPanel => !string.IsNullOrEmpty(_textBox.text);

    // 오브젝트를 끄지 않고 배경만 감추는 이유: 꺼진 TMP 는 글자 수를 계산하지 못해 DialogueManager 의 타이핑이 바로 끝나 버린다.
    void LateUpdate()
    {
        _textPanel.enabled = ShowsTextPanel;
    }

    protected virtual void OnDisable()
    {
        _sequence.Stop();
        RemoveTextLayer();

        _textBox.text = "";
        _textPanel.enabled = false;

        ClearPreviousImage();
        _currentImage.sprite = null;
        Release(ref _currentHandle);
    }

    void OnDestroy()
    {
        Release(ref _nextHandle);
    }

    private void RemoveTextLayer()
    {
        if (_layer == null) return;

        TextBoxRouter.Instance.RemoveLayer(_layer);
        _layer = null;
    }

    private void ClearPreviousImage()
    {
        _previousImage.enabled = false;
        _previousImage.sprite = null;
        Release(ref _previousHandle);
    }

    private static void Release(ref AsyncOperationHandle<Sprite> handle)
    {
        if (handle.IsValid()) Addressables.Release(handle);
        handle = default;
    }

    private static void SetAlpha(Image image, float alpha)
    {
        Color color = image.color;
        color.a = alpha;
        image.color = color;
    }

    private static bool HasSameAspect(Sprite a, Sprite b) =>
        Mathf.Abs(a.rect.width / a.rect.height - b.rect.width / b.rect.height) < 0.01f;
}
