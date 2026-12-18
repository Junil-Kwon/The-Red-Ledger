using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================================
//  ChoiceDim
//
//  선택지가 떠 있는 동안 화면을 조금 어둡게 덮는 검은 막.
//  선택지 컨테이너("PlayerChoices")의 맨 앞 자식으로 만들어지므로, 선택지보다는 뒤에 그려지고
//  컨테이너가 덮는 것(배경, 캐릭터, 대화창, 이미지 컷씬)보다는 앞에 그려진다.
//
//  씬에 미리 놓아 둘 필요가 없다. DialogueManager 가 선택지를 처음 띄울 때 Create 로 만든다.
//  언제 어두워지고 밝아지는지도 DialogueManager 가 정한다. 여기서는 막을 만들고 농도를 바꾸는 일만 한다.
// =====================================================================================
public class ChoiceDim : MonoBehaviour
{
    private Image _image;

    /// <summary>지금 농도. 0 이면 보이지 않는다.</summary>
    public float Alpha
    {
        get => _image.color.a;
        set
        {
            _image.color = new Color(0f, 0f, 0f, value);
            _image.enabled = value > 0f; // 안 보일 때는 그리지도 않는다
        }
    }

    public static ChoiceDim Create(Transform choiceContainer)
    {
        var gameObject = new GameObject("ChoiceDim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
        gameObject.layer = choiceContainer.gameObject.layer;
        gameObject.transform.SetParent(choiceContainer, false);
        gameObject.transform.SetAsFirstSibling(); // 선택지보다 뒤에 그려진다

        // 컨테이너의 레이아웃 그룹이 이 막을 선택지처럼 줄 세우지 않게 한다.
        gameObject.GetComponent<LayoutElement>().ignoreLayout = true;

        ChoiceDim dim = gameObject.AddComponent<ChoiceDim>();
        dim._image = gameObject.GetComponent<Image>();
        dim._image.raycastTarget = false; // 뒤에 있는 버튼(일시정지 등)을 가리지 않는다
        dim.Alpha = 0f;
        dim.FitToScreen();
        return dim;
    }

    /// <summary>화면 전체를 덮도록 크기를 맞춘다. 컨테이너가 화면보다 작아도 화면 끝까지 덮는다.</summary>
    public void FitToScreen()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return;

        var screen = (RectTransform)canvas.rootCanvas.transform;
        var parent = (RectTransform)transform.parent;
        var rect = (RectTransform)transform;

        var corners = new Vector3[4];
        screen.GetWorldCorners(corners); // 왼쪽 아래부터 시계 방향
        Vector3 min = parent.InverseTransformPoint(corners[0]);
        Vector3 max = parent.InverseTransformPoint(corners[2]);

        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = max - min;
        rect.localPosition = (min + max) * 0.5f;
    }

    /// <summary>
    /// duration 초에 걸쳐 농도를 target 으로 바꾼다.
    /// 부르는 쪽의 코루틴으로 돌린다. (yield return dim.FadeTo(...) 또는 StartCoroutine(dim.FadeTo(...)))
    /// 그래야 이 오브젝트가 꺼져 있어도 멈추지 않는다.
    /// </summary>
    public IEnumerator FadeTo(float target, float duration)
    {
        float start = Alpha;

        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            if (this == null) yield break; // 도중에 씬이 바뀌어 사라졌다

            Alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, time / duration));
            yield return null;
        }

        if (this != null) Alpha = target;
    }
}
