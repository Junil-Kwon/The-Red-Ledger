using System.Collections;
using UnityEngine;

/// <summary>
/// 심문 무대에 서는 캐릭터 한 명. 캐릭터 프리팹의 최상위에 붙인다.
///
/// 캐릭터마다 Assets/Prefabs/Character.prefab 의 Variant 를 만들어 ID 와 그림(나중에는 Animator)을 넣는다.
/// 어디에 설지와 언제 등장할지는 DialogueData 가 정한다.
/// </summary>
public class StageCharacter : MonoBehaviour
{
    [Tooltip("Ink 에서 부르는 이름. 영문 대문자와 밑줄로 쓴다 (예: YERKO). 바꾸면 Ink 도 함께 고쳐야 한다")]
    [SerializeField] private string _id;

    public string Id => _id;

    /// <summary>무대에 서 있는가. 등장을 시작하면 true, 퇴장을 시작하면 false 다.</summary>
    public bool IsOnStage { get; private set; }

    private SpriteRenderer[] _renderers;
    private float[] _baseAlphas; // 프리팹에서 정한 투명도. 페이드는 여기에 곱한다
    private float _visibility = 1f;
    private int _changeCount; // 페이드 도중 무대를 다시 차리면 앞의 페이드를 멈추기 위한 번호

    private void Awake()
    {
        _renderers = GetComponentsInChildren<SpriteRenderer>(true);
        _baseAlphas = new float[_renderers.Length];
        for (int i = 0; i < _renderers.Length; i++) _baseAlphas[i] = _renderers[i].color.a;
    }

    /// <summary>연출 없이 바로 세우거나 치운다.</summary>
    public void SetOnStage(bool onStage)
    {
        _changeCount++;
        IsOnStage = onStage;
        SetVisibility(onStage ? 1f : 0f);
        gameObject.SetActive(onStage);
    }

    /// <summary>서서히 나타나거나 사라진다.</summary>
    public IEnumerator FadeOnStage(bool onStage, float duration)
    {
        int change = ++_changeCount;
        IsOnStage = onStage;
        gameObject.SetActive(true);

        float target = onStage ? 1f : 0f;
        while (!Mathf.Approximately(_visibility, target))
        {
            SetVisibility(Mathf.MoveTowards(_visibility, target, Time.deltaTime / Mathf.Max(duration, 0.01f)));
            yield return null;
            if (change != _changeCount) yield break;
        }

        gameObject.SetActive(onStage);
    }

    private void SetVisibility(float visibility)
    {
        _visibility = visibility;
        for (int i = 0; i < _renderers.Length; i++)
        {
            Color color = _renderers[i].color;
            color.a = _baseAlphas[i] * visibility;
            _renderers[i].color = color;
        }
    }
}
