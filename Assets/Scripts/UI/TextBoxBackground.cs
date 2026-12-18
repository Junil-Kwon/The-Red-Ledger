using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 대화창의 배경. 설정의 "텍스트 박스 투명도"를 따라 배경만 옅어진다 (글자는 그대로).
/// 대화창 배경 이미지(글자의 부모 패널)에 붙인다. 씬의 대화창과 이미지 컷씬의 대화창이 대상이다.
///
/// 씬/프리팹에 정해 둔 원래 알파를 기준으로 삼는다. 투명도 0 이면 원래 모습 그대로다.
/// </summary>
[RequireComponent(typeof(Graphic))]
public class TextBoxBackground : MonoBehaviour
{
    private Graphic _graphic;
    private float _baseAlpha;

    private void Awake()
    {
        _graphic = GetComponent<Graphic>();
        _baseAlpha = _graphic.color.a;
    }

    private void OnEnable()
    {
        DataManager.SettingsChanged += Apply;
        Apply();
    }

    private void OnDisable()
    {
        DataManager.SettingsChanged -= Apply;
    }

    private void Apply()
    {
        DataManager data = DataManager.Instance;   // 게임 종료 중에는 null
        if (data == null) return;

        Color color = _graphic.color;
        color.a = _baseAlpha * (1f - data.CurrentSettings.TextBoxTransparency);
        _graphic.color = color;
    }
}
