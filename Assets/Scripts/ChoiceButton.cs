using UnityEngine;
using TMPro;
using System;
public class ChoiceButton : MonoBehaviour
{
    private TextMeshProUGUI frontText;
    private TextMeshProUGUI backText;

    // 프리팹에 지정된 원래 글자색. 색 지정이 없는 선택지는 이 색으로 되돌린다.
    private Color frontDefaultColor;
    private Color backDefaultColor;
    
    //private Action onTextChanged;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Awake()
    {
        backText = transform.GetChild(0).GetComponent<TextMeshProUGUI>();
        frontText = transform.GetChild(1).GetComponent<TextMeshProUGUI>();

        frontDefaultColor = frontText.color;
        backDefaultColor = backText.color;
    }

    public void SetText(string text)
    {
        frontText.text = text;
        backText.text = text;
    }

    public void SetTextColor(Color color)
    {
        frontText.color = color;
        backText.color = color;
    }

    /// <summary>
    /// 글자색을 프리팹의 원래 색으로 되돌린다.
    /// 버튼은 재사용되므로, 색 지정이 없는 선택지를 띄울 때마다 불러야 지난 선택지의 색이 남지 않는다.
    /// </summary>
    public void ResetTextColor()
    {
        frontText.color = frontDefaultColor;
        backText.color = backDefaultColor;
    }
}
