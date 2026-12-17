using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class TextBoxRouter
{
    private static TextBoxRouter _instance;
    public static TextBoxRouter Instance
    {
        get
        {
            if (_instance == null)
            {
                Debug.Log("TextBoxRouter 인스턴스가 없습니다. 새로 생성합니다.");
                _instance = new TextBoxRouter();
            }
            return _instance;
        }
    }

    private readonly List<TextBoxLayer> _layers = new(); // 아래(0)→위(끝) 순서, base 제외

    private TextBoxLayer TopLayer => _layers.Count > 0 ? _layers[_layers.Count - 1] : null;

    private TextBoxLayer _baseLayer;

    /// <summary>
    /// 맨 아래에 깔리는 기본 레이어. 씬의 평소 대화창이 여기에 등록된다. 없으면 만들어 맨 아래에 끼운다.
    ///
    /// 대화를 시작할 때마다 레이어를 새로 쌓지 않고 이 레이어 하나를 다시 쓴다.
    /// 그래야 (1) 대화 횟수만큼 레이어가 끝없이 늘지 않고,
    ///        (2) 앞 대화가 남긴 컷씬 레이어가 계속 위에 있어서, 덮인 화면을 이어받은 대화의 글자가 컷씬 쪽 텍스트박스로 간다.
    /// </summary>
    public TextBoxLayer BaseLayer
    {
        get
        {
            if (_baseLayer == null || !_layers.Contains(_baseLayer))
            {
                _baseLayer = new TextBoxLayer("baseLayer");
                _layers.Insert(0, _baseLayer);
            }
            return _baseLayer;
        }
    }

    public void RegisterTextBox(int index, TextMeshProUGUI target)
    {
        if (_layers.Count == 0) 
        {
            Debug.LogWarning($"TextBoxRouter: No active layer. Creating a default layer.");
            BeginLayer("DefaultLayer");
        }
        //_baseLayer.Set(index, target);
        TopLayer.Set(index, target); // 현재 최상단 레이어에 등록
    }

    public void DeRegisterTextBox(int index)
    {
        if (_layers.Count == 0)
        {
            Debug.LogError($"TextBoxRouter: No active layer. method will be ignored.");
            return;
        }
        TopLayer.Remove(index);
    }

    /// 여러 인덱스를 한 레이어로 묶어서 push (원자적)
    public TextBoxLayer PushLayer(TextBoxLayer layer)
    {
        _layers.Add(layer);
        return layer;
    }

    /// 새 레이어를 만들어서 바로 push (체이닝용)
    public TextBoxLayer BeginLayer(string name = "")
    {
        var layer = new TextBoxLayer(name);
        _layers.Add(layer);
        return layer;
    }

    // DEPRECATED: PopLayer()는 더 이상 사용되지 않음. 대신 RemoveLayer(layer)를 사용하세요.
    public void PopLayer()
    {
        if (_layers.Count > 0)
        {
            _layers.RemoveAt(_layers.Count - 1); // 가장 최근에 push된 레이어 제거
        }
    }

    public bool RemoveLayer(TextBoxLayer layer)
    {
        if (layer == null)
        {
            Debug.LogWarning("TextBoxRouter: Attempted to remove a null layer.");
            return false;
        }
        
        bool isRemoved = _layers.Remove(layer);
    
        if (isRemoved)
        {
            Debug.Log($"TextBoxRouter: Layer '{layer.Name}' removed successfully.");
        }
        else
        {
            Debug.LogWarning($"TextBoxRouter: Layer '{layer.Name}' not found in the list.");
        }

        return isRemoved;
    }

    public TextMeshProUGUI GetTextBox(int index)
    {
        if (TopLayer != null && TopLayer.TryGet(index, out var target) && target != null)
        {
            return target;
        }

        Debug.LogWarning($"TextBoxRouter: TextBox not found at index {index}.");
        return null;
    }

    // 디버그 메소드
    public void PrintLayers()
    {
        Debug.Log("Current TextBox Layers:");
        foreach (var layer in _layers)
        {
            Debug.Log($"Layer: {layer.Name}");
        }
    }
}