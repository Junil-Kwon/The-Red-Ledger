using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>선택지 글자의 모습. 어느 모습일지는 DialogueManager 가 선택지 전체를 보고 정한다.</summary>
public enum ChoiceTextState
{
    Idle,        // 아무 선택지도 강조되지 않았다. 모든 선택지가 흐릿하다.
    Focused,     // 이 선택지가 강조됐다. 또렷하다.
    PushedBack,  // 다른 선택지가 강조되어 뒤로 밀려났다. 거의 알아볼 수 없게 흐리다.
}

// =====================================================================================
//  ChoiceTMPEffect
//
//  선택지 글자의 연출. TMP 텍스트 하나에 붙이면 두 가지가 그려진다.
//    글자   : 텍스트 그 자체. 또렷하다.
//    번짐   : 같은 글자를 흐릿하게 번지게 해서 글자 뒤에 한 번 더 그린 것. 텍스트를 따로 둘 필요가 없다.
//  둘 다 한 글자씩 제각각 떨린다.
//
//  모습은 세 가지다. (ChoiceTextState)
//    기본   : 글자는 사라지고 번짐만 남아 느리고 크게 일렁인다.
//    강조   : 글자가 또렷하게 드러나고 약하게 떤다.
//    밀려남 : 번짐이 더 넓게 퍼져 거의 알아볼 수 없다.
//  모습 사이는 _transitionTime 동안 부드럽게 넘어간다.
//
//  번짐을 그리는 방법
//    TMP 가 만든 글자 메시를 복사해 별도의 CanvasRenderer 로 한 번 더 그린다.
//    머티리얼은 텍스트의 폰트 머티리얼을 복사해 가장자리를 부드럽게(_OutlineSoftness) 한 것이다.
//    이 CanvasRenderer 는 실행 중에 텍스트 바로 앞 형제로 만들어진다. (형제 순서가 앞이어야 글자 뒤에 그려진다)
//    그래서 프리팹과 씬에는 텍스트 하나만 있으면 되고, 에디터의 편집 화면에서는 번짐이 보이지 않는다.
//
//  더 넓게 번지게 하는 방법
//    가장자리를 부드럽게 하는 것만으로는 폰트 아틀라스의 여백만큼만 번진다.
//    그보다 넓게 번지게 하려고 번짐을 여러 장 겹쳐 그린다. 한 장은 제자리에, 나머지는 둘레에 고리 모양으로 놓는다.
//    고리의 반지름(ghostSpread)이 0 이면 둘레의 장들은 보이지 않고, 커질수록 넓게 퍼진다.
//
//  글자를 옮기는 방법
//    TMP 가 만든 원래 정점을 따로 간직해 두고(_source), 매 프레임 거기에 글자별 오프셋을 더해 다시 올린다.
//    글이나 색이 바뀌면 TMP 가 메시를 새로 만들므로 그때 원본을 다시 간직한다. (OnTextChanged)
// =====================================================================================
[RequireComponent(typeof(TMP_Text))]
public class ChoiceTMPEffect : MonoBehaviour
{
    [Serializable]
    public struct Look
    {
        [Tooltip("글자가 흔들리는 최대 거리 (캔버스 단위)")]
        public float textAmplitude;

        [Tooltip("글자의 불투명도. 0 이면 보이지 않는다")]
        [Range(0f, 1f)] public float textAlpha;

        [Tooltip("번짐이 흔들리는 최대 거리 (캔버스 단위)")]
        public float ghostAmplitude;

        [Tooltip("번짐의 불투명도. 0 이면 보이지 않는다")]
        [Range(0f, 1f)] public float ghostAlpha;

        [Tooltip("번짐을 더 넓게 퍼뜨리는 거리 (캔버스 단위). 0 이면 폰트가 낼 수 있는 만큼만 번진다")]
        public float ghostSpread;

        [Tooltip("흔들리는 빠르기. 클수록 파르르 떨고, 작을수록 느리게 일렁인다")]
        public float speed;

        public static Look Lerp(Look a, Look b, float t)
        {
            return new Look
            {
                textAmplitude = Mathf.Lerp(a.textAmplitude, b.textAmplitude, t),
                textAlpha = Mathf.Lerp(a.textAlpha, b.textAlpha, t),
                ghostAmplitude = Mathf.Lerp(a.ghostAmplitude, b.ghostAmplitude, t),
                ghostAlpha = Mathf.Lerp(a.ghostAlpha, b.ghostAlpha, t),
                ghostSpread = Mathf.Lerp(a.ghostSpread, b.ghostSpread, t),
                speed = Mathf.Lerp(a.speed, b.speed, t),
            };
        }
    }

    [Header("기본 (아무 선택지도 강조되지 않았을 때)")]
    [SerializeField] private Look _idle = new Look { textAmplitude = 14f, textAlpha = 0f, ghostAmplitude = 14f, ghostAlpha = 1f, ghostSpread = 0f, speed = 2.5f };

    [Header("강조 (이 선택지가 강조됐을 때)")]
    [SerializeField] private Look _focused = new Look { textAmplitude = 1.5f, textAlpha = 1f, ghostAmplitude = 2.5f, ghostAlpha = 0.3f, ghostSpread = 0f, speed = 8f };

    [Header("밀려남 (다른 선택지가 강조됐을 때)")]
    [SerializeField] private Look _pushedBack = new Look { textAmplitude = 18f, textAlpha = 0f, ghostAmplitude = 18f, ghostAlpha = 0.5f, ghostSpread = 14f, speed = 2f };

    [Header("번짐")]
    [Tooltip("번지는 정도. 0 이면 글자와 똑같이 또렷하고, 1 이면 폰트가 낼 수 있는 만큼 번진다")]
    [Range(0f, 1f)] [SerializeField] private float _ghostSoftness = 1f;

    [Tooltip("번짐의 크기. 글 전체의 가운데를 기준으로 키운다 (1 = 글자와 같은 크기)")]
    [SerializeField] private float _ghostScale = 1f;

    [Tooltip("번짐을 글자에서 얼마나 비껴 그릴지 (캔버스 단위)")]
    [SerializeField] private Vector2 _ghostOffset = Vector2.zero;

    [Header("전환")]
    [Tooltip("모습 사이를 넘어가는 데 걸리는 시간(초)")]
    [SerializeField] private float _transitionTime = 0.2f;

    // 글자마다 빠르기와 크기를 이만큼 다르게 준다. (0.3 이면 0.7배 ~ 1.3배)
    private const float SpeedSpread = 0.3f;
    private const float AmplitudeSpread = 0.25f;

    // 번짐은 글자와 다른 무늬로 떨려야 한다. 같은 글자라도 이만큼 떨어진 난수를 쓴다.
    private const int GhostSeedOffset = 50000;

    // 번짐을 겹쳐 그리는 장 수. 0 번은 제자리, 나머지는 둘레의 고리 두 겹(안쪽, 바깥쪽)에 놓인다.
    private const int RingTaps = 6;
    private const int GhostCopies = 1 + RingTaps * 2;
    private const float InnerRingRadius = 0.5f; // 바깥 고리 반지름에 대한 비율

    // 고리의 반지름이 이만큼 되면 둘레의 장들이 다 드러난다. 그보다 작으면 서서히 나타난다.
    private const float SpreadFadeIn = 2f;

    private static readonly Vector2[] s_tapDirections = BuildTapDirections();

    private TMP_Text _text;
    private TMP_MeshInfo[] _source;   // 떨림을 더하기 전의 원래 정점과 색

    // 번짐을 그리는 CanvasRenderer. 텍스트의 메시 하나(= 폰트 하나)마다 하나씩 있다.
    // 대체 폰트의 글자가 섞이면 TMP 가 메시를 나누므로 둘 이상이 될 수 있다.
    private readonly List<GhostLayer> _ghosts = new List<GhostLayer>();

    private ChoiceTextState _state = ChoiceTextState.Idle;
    private Look _from;               // 전환을 시작할 때의 모습
    private Look _current;            // 지금 그려지는 모습
    private float _transition = 1f;   // 0 = _from, 1 = _state 의 모습

    private float _phase;             // 떨림의 시간 축. 빠르기가 바뀌어도 튀지 않게 누적해서 쓴다.
    private int _seed;                // 텍스트마다 다른 값. 선택지끼리 똑같이 움직이지 않게 한다.

    private class GhostLayer
    {
        public GameObject gameObject;
        public RectTransform transform;
        public CanvasRenderer renderer;
        public Mesh mesh;
        public Material material;         // 폰트 머티리얼을 복사해 부드럽게 한 것
        public Material sourceMaterial;   // 복사해 온 원래 머티리얼. 폰트가 바뀌었는지 알아보는 데 쓴다.
        public int quadVertexCount;       // 한 장의 정점 수. 메시에는 이것이 GhostCopies 번 되풀이된다.
        public Vector3[] sourceVertices;  // 한 장 분량. 번짐이 잘리지 않게 글자 사각형을 넓혀 둔 정점
        public Vector3[] vertices;        // GhostCopies 장 분량
        public Color32[] colors;          // GhostCopies 장 분량
    }

    void Awake()
    {
        _text = GetComponent<TMP_Text>();
        _seed = UnityEngine.Random.Range(0, 100000);
        _from = _current = _idle;
    }

    void OnEnable()
    {
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
    }

    void OnDisable()
    {
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);

        // 꺼져 있는 동안 글이 바뀔 수 있으므로, 다시 켜지면 원본부터 새로 간직한다.
        _source = null;
        SetState(ChoiceTextState.Idle, instant: true);

        foreach (GhostLayer ghost in _ghosts)
        {
            HideGhost(ghost);
        }
    }

    /// <summary>
    /// 번짐을 화면에서 지운다.
    /// 오브젝트를 끄는 것만으로는 부족하다. CanvasRenderer 는 꺼진 뒤에도 마지막으로 받은 메시를 계속 그리므로
    /// (그래서 선택지가 사라진 뒤에도 번짐만 화면에 남았다) 받아 둔 메시를 직접 비워야 한다.
    /// </summary>
    private static void HideGhost(GhostLayer ghost)
    {
        if (ghost.gameObject == null) return;

        ghost.renderer.Clear();
        ghost.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        foreach (GhostLayer ghost in _ghosts)
        {
            if (ghost.gameObject != null) Destroy(ghost.gameObject);
            if (ghost.mesh != null) Destroy(ghost.mesh);
            if (ghost.material != null) Destroy(ghost.material);
        }
        _ghosts.Clear();
    }

    /// <summary>모습을 바꾼다. instant 면 전환 없이 바로 바뀐다.</summary>
    public void SetState(ChoiceTextState state, bool instant = false)
    {
        if (instant)
        {
            _state = state;
            _transition = 1f;
            _from = _current = GetLook(state);
            return;
        }

        if (state == _state) return;

        // 전환 도중에 다시 바뀌어도 튀지 않도록, 지금 그려지고 있는 모습에서 출발한다.
        _from = _current;
        _state = state;
        _transition = 0f;
    }

    private Look GetLook(ChoiceTextState state)
    {
        switch (state)
        {
            case ChoiceTextState.Focused: return _focused;
            case ChoiceTextState.PushedBack: return _pushedBack;
            default: return _idle;
        }
    }

    // TMP 가 메시를 새로 만들 때마다 불린다. (글, 색, 크기가 바뀌었을 때)
    private void OnTextChanged(UnityEngine.Object changed)
    {
        if (changed != _text) return;

        _source = _text.textInfo.CopyMeshInfoVertexData();
        RebuildGhosts();
        Apply(); // 방금 만들어진 메시는 떨림이 없는 상태다. 그대로 한 프레임 보이지 않게 바로 덧입힌다.
    }

    void LateUpdate()
    {
        _transition = _transitionTime > 0f
            ? Mathf.MoveTowards(_transition, 1f, Time.deltaTime / _transitionTime)
            : 1f;

        // 목표 모습은 매번 인스펙터 값에서 읽는다. 플레이 중에 값을 바꾸면 바로 보인다.
        _current = Look.Lerp(_from, GetLook(_state), Smooth(_transition));
        _phase += Time.deltaTime * _current.speed;

        if (_source == null) _text.ForceMeshUpdate(); // OnTextChanged 가 불려 원본을 간직한다

        Apply();
    }

    // =================================================================================
    //  번짐 만들기
    // =================================================================================

    /// <summary>
    /// 텍스트의 메시를 복사해 번짐용 메시를 새로 만든다. 글이 바뀔 때만 불린다.
    /// 글자 사각형을 그대로 쓰면 번진 가장자리가 사각형 밖으로 나가 잘리므로, 번지는 만큼 사각형을 넓힌다.
    /// 그렇게 만든 한 장을 GhostCopies 번 되풀이해 메시 하나에 담는다.
    /// </summary>
    private void RebuildGhosts()
    {
        TMP_TextInfo textInfo = _text.textInfo;
        int meshCount = Mathf.Min(textInfo.materialCount, _source.Length);

        for (int i = 0; i < meshCount; i++)
        {
            Material sourceMaterial = i == 0 ? _text.fontSharedMaterial : textInfo.meshInfo[i].material;
            GhostLayer ghost = GetGhost(i, sourceMaterial);

            TMP_MeshInfo meshInfo = textInfo.meshInfo[i];
            int vertexCount = meshInfo.vertices.Length;
            int totalCount = vertexCount * GhostCopies;

            if (ghost.sourceVertices == null || ghost.quadVertexCount != vertexCount)
            {
                ghost.quadVertexCount = vertexCount;
                ghost.sourceVertices = new Vector3[vertexCount];
                ghost.vertices = new Vector3[totalCount];
                ghost.colors = new Color32[totalCount];
            }

            Vector4[] uvs = (Vector4[])_source[i].uvs0.Clone();
            Array.Copy(_source[i].vertices, ghost.sourceVertices, vertexCount);

            if (ghost.material != null) ExpandQuads(i, ghost, uvs);

            int[] sourceTriangles = meshInfo.triangles;
            var triangles = new int[sourceTriangles.Length * GhostCopies];

            for (int copy = 0; copy < GhostCopies; copy++)
            {
                Array.Copy(ghost.sourceVertices, 0, ghost.vertices, copy * vertexCount, vertexCount);
                Array.Copy(_source[i].colors32, 0, ghost.colors, copy * vertexCount, vertexCount);

                int triangleStart = copy * sourceTriangles.Length;
                for (int t = 0; t < sourceTriangles.Length; t++)
                {
                    triangles[triangleStart + t] = sourceTriangles[t] + copy * vertexCount;
                }
            }

            ghost.mesh.Clear();
            ghost.mesh.indexFormat = totalCount > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            ghost.mesh.vertices = ghost.vertices;
            ghost.mesh.SetUVs(0, Repeat(uvs));
            ghost.mesh.uv2 = Repeat(_source[i].uvs2);
            ghost.mesh.colors32 = ghost.colors;
            ghost.mesh.normals = Repeat(meshInfo.normals);
            ghost.mesh.tangents = Repeat(meshInfo.tangents);
            ghost.mesh.triangles = triangles;
            ghost.mesh.RecalculateBounds();
        }

        for (int i = 0; i < _ghosts.Count; i++)
        {
            GhostLayer ghost = _ghosts[i];

            if (i < meshCount && ghost.material != null)
            {
                ghost.gameObject.SetActive(true);

                // 숨길 때 CanvasRenderer 를 비웠으므로 머티리얼도 다시 알려 준다.
                ghost.renderer.materialCount = 1;
                ghost.renderer.SetMaterial(ghost.material, 0);
                ghost.renderer.SetTexture(ghost.material.mainTexture);
            }
            else
            {
                HideGhost(ghost); // 글이 짧아져 쓰지 않게 된 것
            }
        }
    }

    // 한 장 분량의 배열을 GhostCopies 번 이어 붙인다.
    private static T[] Repeat<T>(T[] one)
    {
        var all = new T[one.Length * GhostCopies];
        for (int copy = 0; copy < GhostCopies; copy++)
        {
            Array.Copy(one, 0, all, copy * one.Length, one.Length);
        }
        return all;
    }

    /// <summary>
    /// 글자 사각형을 번지는 만큼 넓힌다. 정점을 바깥으로 밀고, 그만큼 UV 도 넓혀 글자 크기는 그대로 둔다.
    /// 넓히는 폭은 TMP 가 머티리얼을 보고 정하는 여백의 차이다. (부드러운 머티리얼일수록 여백이 넓다)
    /// </summary>
    private void ExpandQuads(int meshIndex, GhostLayer ghost, Vector4[] uvs)
    {
        Texture atlas = ghost.material.mainTexture;
        if (atlas == null) return;

        float textPadding = ShaderUtilities.GetPadding(ghost.sourceMaterial, _text.extraPadding, false);
        float ghostPadding = ShaderUtilities.GetPadding(ghost.material, _text.extraPadding, false);
        float extra = ghostPadding - textPadding; // 아틀라스 픽셀 단위
        if (extra <= 0f) return;

        float uvX = extra / atlas.width;
        float uvY = extra / atlas.height;

        TMP_TextInfo textInfo = _text.textInfo;
        for (int i = 0; i < textInfo.characterCount; i++)
        {
            TMP_CharacterInfo character = textInfo.characterInfo[i];
            if (!character.isVisible || character.materialReferenceIndex != meshIndex) continue;

            int v = character.vertexIndex;
            if (v + 3 >= ghost.sourceVertices.Length) continue;

            float size = extra * character.scale; // 캔버스 단위

            // 정점 순서 : 왼쪽 아래, 왼쪽 위, 오른쪽 위, 오른쪽 아래
            ghost.sourceVertices[v + 0] += new Vector3(-size, -size);
            ghost.sourceVertices[v + 1] += new Vector3(-size, size);
            ghost.sourceVertices[v + 2] += new Vector3(size, size);
            ghost.sourceVertices[v + 3] += new Vector3(size, -size);

            uvs[v + 0] += new Vector4(-uvX, -uvY);
            uvs[v + 1] += new Vector4(-uvX, uvY);
            uvs[v + 2] += new Vector4(uvX, uvY);
            uvs[v + 3] += new Vector4(uvX, -uvY);
        }
    }

    /// <summary>번호에 해당하는 번짐을 돌려준다. 없으면 만들고, 폰트 머티리얼이 바뀌었으면 머티리얼을 새로 만든다.</summary>
    private GhostLayer GetGhost(int index, Material sourceMaterial)
    {
        while (_ghosts.Count <= index)
        {
            var gameObject = new GameObject($"{name} (Ghost {_ghosts.Count})", typeof(RectTransform), typeof(CanvasRenderer));
            gameObject.layer = this.gameObject.layer;

            // 텍스트 바로 앞 형제로 둔다. UI 는 형제 순서대로 그려지므로 글자 뒤에 깔린다.
            gameObject.transform.SetParent(transform.parent, false);
            gameObject.transform.SetSiblingIndex(transform.GetSiblingIndex());

            var ghost = new GhostLayer
            {
                gameObject = gameObject,
                transform = (RectTransform)gameObject.transform,
                renderer = gameObject.GetComponent<CanvasRenderer>(),
                mesh = new Mesh { name = "Choice Ghost" },
            };
            ghost.mesh.MarkDynamic();
            ghost.renderer.cullTransparentMesh = true;

            _ghosts.Add(ghost);
        }

        GhostLayer layer = _ghosts[index];

        if (layer.sourceMaterial != sourceMaterial)
        {
            if (layer.material != null) Destroy(layer.material);

            layer.sourceMaterial = sourceMaterial;
            layer.material = null;

            if (sourceMaterial != null)
            {
                layer.material = new Material(sourceMaterial) { name = sourceMaterial.name + " (Ghost)" };
                layer.material.SetFloat(ShaderUtilities.ID_OutlineSoftness, _ghostSoftness);
                ShaderUtilities.UpdateShaderRatios(layer.material); // 부드러움이 폰트의 여백 안에 들어오도록 비율을 다시 맞춘다
            }
        }

        return layer;
    }

    // 번짐을 겹쳐 그릴 자리들. 0 번은 제자리, 그 뒤로 안쪽 고리와 바깥쪽 고리가 번갈아 놓인다.
    private static Vector2[] BuildTapDirections()
    {
        var directions = new Vector2[GhostCopies];
        for (int i = 0; i < RingTaps * 2; i++)
        {
            bool isInner = i % 2 == 1;
            float angle = i * Mathf.PI / RingTaps; // 안쪽 고리는 바깥쪽 고리 사이사이에 놓인다
            float radius = isInner ? InnerRingRadius : 1f;
            directions[i + 1] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        return directions;
    }

    // =================================================================================
    //  매 프레임 : 글자와 번짐을 떨게 한다
    // =================================================================================

    private void Apply()
    {
        if (_source == null) return;

        Look look = _current;

        // 번짐 여러 장의 불투명도.
        // 겹친 결과가 ghostAlpha 가 되도록 한 장의 값을 정한다. (n 장이 겹치면 1 - (1 - a)^n)
        // 퍼짐이 0 이면 제자리의 한 장만 ghostAlpha 로 보이고, 퍼질수록 모든 장이 같은 값으로 나뉜다.
        float spreadWeight = Mathf.Clamp01(look.ghostSpread / SpreadFadeIn);
        float sharedAlpha = 1f - Mathf.Pow(1f - Mathf.Min(look.ghostAlpha, 0.9f), 1f / GhostCopies);
        float centerAlpha = Mathf.Lerp(look.ghostAlpha, sharedAlpha, spreadWeight);
        float ringAlpha = sharedAlpha * spreadWeight;

        TMP_TextInfo textInfo = _text.textInfo;
        int characterCount = textInfo.characterCount;

        // 번짐은 글 전체의 가운데를 기준으로 키운다. 글이 왼쪽 정렬이어도 한쪽으로 쏠리지 않는다.
        Vector3 ghostPivot = characterCount > 0 ? _text.textBounds.center : Vector3.zero;
        Vector3 ghostShift = _ghostOffset;

        for (int i = 0; i < characterCount; i++)
        {
            TMP_CharacterInfo character = textInfo.characterInfo[i];
            if (!character.isVisible) continue; // 공백, 줄바꿈

            // 대체 폰트의 글자는 다른 메시에 들어 있다. 글자가 속한 메시를 찾아 쓴다.
            int meshIndex = character.materialReferenceIndex;
            int vertexIndex = character.vertexIndex;

            if (meshIndex >= _source.Length) continue;

            Vector3[] sourceVertices = _source[meshIndex].vertices;
            Color32[] sourceColors = _source[meshIndex].colors32;
            Vector3[] vertices = textInfo.meshInfo[meshIndex].vertices;
            Color32[] colors = textInfo.meshInfo[meshIndex].colors32;

            if (sourceVertices == null || vertexIndex + 3 >= sourceVertices.Length || vertexIndex + 3 >= vertices.Length) continue;

            GhostLayer ghost = meshIndex < _ghosts.Count ? _ghosts[meshIndex] : null;
            if (ghost != null && (ghost.sourceVertices == null || vertexIndex + 3 >= ghost.quadVertexCount)) ghost = null;

            Vector3 textOffset = GetOffset(i, _seed) * look.textAmplitude;
            Vector3 ghostOffset = GetOffset(i, _seed + GhostSeedOffset) * look.ghostAmplitude;

            for (int corner = 0; corner < 4; corner++)
            {
                int index = vertexIndex + corner;
                Color32 color = sourceColors[index];
                byte baseAlpha = color.a;

                vertices[index] = sourceVertices[index] + textOffset;
                color.a = (byte)(baseAlpha * look.textAlpha);
                colors[index] = color;

                if (ghost == null) continue;

                Vector3 ghostPosition = ghostPivot + (ghost.sourceVertices[index] - ghostPivot) * _ghostScale + ghostShift + ghostOffset;

                for (int copy = 0; copy < GhostCopies; copy++)
                {
                    int ghostIndex = copy * ghost.quadVertexCount + index;

                    ghost.vertices[ghostIndex] = ghostPosition + (Vector3)(s_tapDirections[copy] * look.ghostSpread);
                    color.a = (byte)(baseAlpha * (copy == 0 ? centerAlpha : ringAlpha));
                    ghost.colors[ghostIndex] = color;
                }
            }
        }

        _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);

        foreach (GhostLayer ghost in _ghosts)
        {
            if (!ghost.gameObject.activeSelf) continue;

            // 텍스트와 같은 자리에 겹쳐 둔다. (같은 부모 아래이므로 로컬 값만 맞추면 된다)
            ghost.transform.pivot = _text.rectTransform.pivot;
            ghost.transform.localPosition = transform.localPosition;
            ghost.transform.localRotation = transform.localRotation;
            ghost.transform.localScale = transform.localScale;

            ghost.mesh.vertices = ghost.vertices;
            ghost.mesh.colors32 = ghost.colors;
            ghost.renderer.SetMesh(ghost.mesh);
        }
    }

    /// <summary>
    /// 글자 하나의 지금 위치. 길이가 대략 -1 ~ 1 인 벡터를 돌려준다.
    /// 글자마다 노이즈의 출발점, 빠르기, 크기가 달라서 옆 글자와 따로 움직인다.
    /// </summary>
    private Vector2 GetOffset(int characterIndex, int seed)
    {
        int key = seed + characterIndex * 7;

        float speedScale = 1f + (Hash01(key) * 2f - 1f) * SpeedSpread;
        float amplitudeScale = 1f + (Hash01(key + 1) * 2f - 1f) * AmplitudeSpread;
        float time = _phase * speedScale;

        // Perlin 노이즈는 끊기지 않고 이어지므로 글자가 순간이동하지 않고 떤다.
        // 값이 0.5 근처에 몰려 있어 (-0.5 ~ 0.5) 를 그대로 쓰면 움직임이 작다. 그래서 넉넉히 키운다.
        float x = Mathf.PerlinNoise(time + Hash01(key + 2) * 100f, Hash01(key + 3) * 100f) - 0.5f;
        float y = Mathf.PerlinNoise(Hash01(key + 4) * 100f, time + Hash01(key + 5) * 100f) - 0.5f;

        return Vector2.ClampMagnitude(new Vector2(x, y) * 3f, 1f) * amplitudeScale;
    }

    // 정수 하나를 0 ~ 1 사이의 고정된 난수로 바꾼다. 같은 값을 넣으면 늘 같은 수가 나온다.
    private static float Hash01(int value)
    {
        uint hash = (uint)value * 747796405u + 2891336453u;
        hash = ((hash >> (int)((hash >> 28) + 4u)) ^ hash) * 277803737u;
        hash ^= hash >> 22;
        return (hash & 0xFFFFFFu) / 16777216f;
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);
}
