using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 슬라이더 옆의 숫자 입력칸. 슬라이더와 같은 값을 숫자로 보여 주고, 직접 적어 넣을 수도 있다.
/// 입력칸 오브젝트에 붙이고 짝이 되는 슬라이더를 연결한다.
///
/// 값의 주인은 슬라이더다. 입력칸은 슬라이더의 value 만 바꾸고, 그 뒤의 일(설정 반영)은 슬라이더의 onValueChanged 를 듣는 쪽이 한다.
/// 범위도 슬라이더의 minValue ~ maxValue 를 그대로 쓴다. 범위를 벗어난 숫자를 적으면 가까운 끝 값으로 바뀐다.
///
/// 슬라이더 값을 SetValueWithoutNotify 로 넣었다면 알림이 오지 않으므로 Sync() 를 직접 불러 줄 것. (SettingsPopup.Refresh 가 그렇게 한다)
/// </summary>
[RequireComponent(typeof(TMP_InputField))]
public class SliderNumberField : MonoBehaviour
{
    [SerializeField] private Slider _slider;

    [Tooltip("숫자를 보여 줄 형식. 0.00 = 소수 둘째 자리까지")]
    [SerializeField] private string _format = "0.00";

    private TMP_InputField _field;

    private void Awake()
    {
        _field = GetComponent<TMP_InputField>();

        _slider.onValueChanged.AddListener(Show);
        _field.onEndEdit.AddListener(OnEndEdit);   // Enter, 다른 곳 클릭, Esc(이때는 원래 글자로 되돌아온 채로) 모두 여기로 온다
    }

    /// <summary>슬라이더의 현재 값을 입력칸에 다시 적는다.</summary>
    public void Sync()
    {
        if (_field == null) _field = GetComponent<TMP_InputField>();   // 꺼진 채로 불릴 수 있다
        Show(_slider.value);
    }

    private void Show(float value)
    {
        _field.SetTextWithoutNotify(value.ToString(_format, CultureInfo.InvariantCulture));
    }

    private void OnEndEdit(string text)
    {
        // 소수점을 쉼표로 쓰는 지역의 입력도 받는다.
        text = text.Trim().Replace(',', '.');

        if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            _slider.value = Mathf.Clamp(value, _slider.minValue, _slider.maxValue);

        // 숫자가 아니었거나(빈칸 등) 값이 그대로여도, 적힌 글자는 실제 값으로 되돌려 놓는다.
        Show(_slider.value);
    }
}
