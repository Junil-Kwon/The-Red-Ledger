using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using System;

public class ChoiceButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    // 선택지의 글. 텍스트는 이것 하나뿐이고, 글자 뒤의 번짐은 ChoiceTMPEffect 가 이 텍스트에서 만들어 그린다.
    private TextMeshProUGUI text;
    private ChoiceTMPEffect effect;

    // 프리팹에 지정된 원래 글자색. 색 지정이 없는 선택지는 이 색으로 되돌린다.
    private Color defaultColor;

    /// <summary>
    /// 마우스가 올라오면 true, 벗어나면 false 로 불린다.
    /// 어느 선택지를 강조할지는 선택지 전체를 아는 DialogueManager 가 정하므로, 여기서는 알리기만 한다.
    /// </summary>
    public Action<bool> OnHoverChanged;

    void Awake()
    {
        text = GetComponentInChildren<TextMeshProUGUI>(true);
        effect = text.GetComponent<ChoiceTMPEffect>();

        defaultColor = text.color;
    }

    public void SetText(string value)
    {
        text.text = value;
    }

    public void SetTextColor(Color color)
    {
        text.color = color;
    }

    /// <summary>
    /// 글자색을 프리팹의 원래 색으로 되돌린다.
    /// 버튼은 재사용되므로, 색 지정이 없는 선택지를 띄울 때마다 불러야 지난 선택지의 색이 남지 않는다.
    /// </summary>
    public void ResetTextColor()
    {
        text.color = defaultColor;
    }

    /// <summary>
    /// 글자의 모습(기본 / 강조 / 밀려남)을 바꾼다. 각 모습이 어떻게 보이는지는 ChoiceTMPEffect 참고.
    /// instant 면 전환 없이 바로 바뀐다. 선택지를 새로 띄울 때 지난 모습이 남지 않게 하는 데 쓴다.
    /// </summary>
    public void SetState(ChoiceTextState state, bool instant = false)
    {
        if (effect != null) effect.SetState(state, instant);
    }

    public void OnPointerEnter(PointerEventData eventData) => OnHoverChanged?.Invoke(true);
    public void OnPointerExit(PointerEventData eventData) => OnHoverChanged?.Invoke(false);
}
