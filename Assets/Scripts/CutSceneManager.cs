using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

public enum CutSceneType
{
    FadeInSTD,
    FadeInIMD,
    FadeInWhiteSTD,
    FadeInWhiteIMD,
    FadeOutSTD,
    FadeOutIMD,
    // 다른 컷씬 타입 추가 가능
}

public class CutSceneManager : MonoBehaviour
{
    private string _fadePrefabAddress = "Assets/Prefabs/Fade Canvas.prefab";

    private readonly struct CutSceneEntry
    {
        public readonly string PrefabAddress;
        public readonly int Mode;
        public readonly bool IsShow;

        public CutSceneEntry(string address, int mode, bool isShow)
        {
            PrefabAddress = address;
            Mode = mode;
            IsShow = isShow;
        }
    }

    private Dictionary<CutSceneType, CutSceneEntry> _entries;

    private void BuildEntries()
    {
        _entries = new Dictionary<CutSceneType, CutSceneEntry>
        {
            { CutSceneType.FadeInSTD,       new(_fadePrefabAddress, 0, true)  },
            { CutSceneType.FadeInIMD,       new(_fadePrefabAddress, 1, true)  },
            { CutSceneType.FadeInWhiteSTD,  new(_fadePrefabAddress, 2, true)  },
            { CutSceneType.FadeInWhiteIMD,  new(_fadePrefabAddress, 3, true)  },
            { CutSceneType.FadeOutSTD,      new(_fadePrefabAddress, 0, false) },
            { CutSceneType.FadeOutIMD,      new(_fadePrefabAddress, 1, false) },
            // 새 컷씬 추후 추가
            // { CutSceneType.VideoIntro,   new(_videoPrefabAddress, 0, true) },
        };
    }

    //private AsyncOperationHandle<GameObject> _loadHandle;

    private ACutScene _currentCutScene;
    private string _currentCutSceneAddress;

    private static CutSceneManager _instance;

    public static CutSceneManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<CutSceneManager>();
                if (_instance == null)
                {
                    Debug.Log("CutSceneManager가 씬에 없습니다. 새로 생성합니다.");
                    _instance = new GameObject("CutSceneManager").AddComponent<CutSceneManager>();
                }
            }
            return _instance;
        }
    }

    // 비동기적 실행
    /*
    public async void PlayCutScene(CutSceneType type, bool mode = true)
    {
        switch (type)
        {
            case CutSceneType.FadeIn:
                // FadeIn 컷씬 효과 실행
                _fadeCutScene = await GetFadeCutSceneAsync();
                _fadeCutScene.Show(isFade : mode);
                break;
            case CutSceneType.FadeOut:
                // FadeOut 컷씬 효과 실행
                _fadeCutScene = await GetFadeCutSceneAsync();
                _fadeCutScene.Hide(isFade : mode);
                break;
            case CutSceneType.FadeInWhite:
                // FadeInWhite 컷씬 효과 실행
                _fadeCutScene = await GetFadeCutSceneAsync();
                _fadeCutScene.Show(isFade : mode, isWhite : true);
                break;
            default:
                Debug.LogWarning("Unknown CutSceneType: " + type);
                break;
        }
    }
    */

    // OBSOLETE: 동기적 컷씬 실행 방식
    /*
    // 동기적 실행
    public void PlayCutScene(CutSceneType type)
    {
        switch (type)
        {
            case CutSceneType.FadeInSTD:
                // FadeIn 컷씬 효과 실행
                _currentCutScene = GetCutScene<FadeCutScene>();
                _currentCutScene?.Show(0); // Mode 3: FadeInSTD
                break;
            case CutSceneType.FadeInIMD:
                // FadeIn 컷씬 효과 실행
                _currentCutScene = GetCutScene<FadeCutScene>();
                _currentCutScene?.Show(1); // Mode 1: FadeInIMD
                break;
            case CutSceneType.FadeInWhiteSTD:
                // FadeInWhite 컷씬 효과 실행
                _currentCutScene = GetCutScene<FadeCutScene>();
                _currentCutScene?.Show(2); // Mode 2: FadeInWhiteSTD
                break;
            case CutSceneType.FadeInWhiteIMD:
                // FadeInWhite 컷씬 효과 실행
                _currentCutScene = GetCutScene<FadeCutScene>();
                _currentCutScene?.Show(3); // Mode 3: FadeInWhiteIMD
                break;
            case CutSceneType.FadeOutSTD:
                // FadeOut 컷씬 효과 실행
                _currentCutScene = GetCutScene<FadeCutScene>();
                _currentCutScene?.Hide(0); // Mode 0: FadeOutSTD
                break;
            case CutSceneType.FadeOutIMD:
                // FadeOut 컷씬 효과 실행
                _currentCutScene = GetCutScene<FadeCutScene>();
                _currentCutScene?.Hide(1); // Mode 1: FadeOutIMD
                break;
            default:
                Debug.LogWarning("Unknown CutSceneType: " + type);
                break;
        }
    }
    */

    public void PlayCutScene(CutSceneType type, Action<ACutScene> onReady = null)
    {
        RequestCount++;
        StartCoroutine(PlayCutSceneRoutine(type, onReady));
    }

    // =================================================================================
    //  대화 경계에서의 정리
    //
    //  컷씬은 대화가 끝나도 저절로 꺼지지 않는다. 일부러 그렇게 둔다.
    //  "화면을 덮은 채 끝내고, 다음 대화가 그 화면을 이어받아 걷는" 연출이 있기 때문이다.
    //    예) PRO001 은 흰 화면으로 덮고 끝나고, PRO002 가 첫 줄에서 그 흰 화면을 서서히 걷는다.
    //  끝날 때 꺼 버리면 두 대화 사이에 뒤 화면이 한순간 드러난다.
    //
    //  대신 "다음에 시작하는 쪽"이 남은 컷씬을 책임진다.
    //    - 다음 대화가 첫 대사 전에 PlayCutScene 을 부르면 : 그 대화가 이어받는다. 아무것도 하지 않는다.
    //    - 부르지 않으면                                  : DialogueManager 가 DismissAll 로 걷고 시작한다.
    //    - 다음이 대화가 아니면 (자유 탐색 등)            : StoryDirector 가 DismissAll 로 걷는다.
    //  그래서 Ink 를 쓸 때 앞 대화가 어떻게 끝났는지 기억할 필요가 없다.
    // =================================================================================

    /// <summary>
    /// 지금까지 PlayCutScene 이 불린 횟수. 두 시점의 값을 비교해 "그 사이에 컷씬 요청이 있었는가"를 안다.
    /// </summary>
    public static int RequestCount { get; private set; }

    /// <summary>
    /// 이미 있는 CutSceneManager. Instance 와 달리 없다고 새로 만들지 않는다. 없으면 null.
    /// </summary>
    public static CutSceneManager Existing
    {
        get
        {
            if (_instance == null) _instance = FindAnyObjectByType<CutSceneManager>();
            return _instance;
        }
    }

    /// <summary>화면에 올라와 있는 컷씬이 하나라도 있는가.</summary>
    public static bool HasShowingCutScene
    {
        get
        {
            CutSceneManager manager = Existing;
            if (manager == null) return false;

            foreach (ACutScene cutScene in manager._cache.Values)
            {
                if (cutScene != null && cutScene.IsShowing) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 화면에 올라와 있는 컷씬을 전부 걷는다. 전부 사라지면 onComplete 를 부른다 (걷을 것이 없으면 즉시 부른다).
    /// immediate 가 false 면 각 컷씬의 기본 연출(페이드 등)로 사라진다.
    /// </summary>
    public static void DismissAll(bool immediate = false, Action onComplete = null)
    {
        CutSceneManager manager = Existing;

        var showing = new List<ACutScene>();
        if (manager != null)
        {
            foreach (ACutScene cutScene in manager._cache.Values)
            {
                if (cutScene != null && cutScene.IsShowing) showing.Add(cutScene);
            }
        }

        if (showing.Count == 0)
        {
            onComplete?.Invoke();
            return;
        }

        int remaining = showing.Count;
        foreach (ACutScene cutScene in showing)
        {
            cutScene.Dismiss(immediate, _ =>
            {
                remaining--;
                if (remaining == 0) onComplete?.Invoke();
            });
        }
    }

    private IEnumerator PlayCutSceneRoutine(CutSceneType type, Action<ACutScene> onReady)
    {
        if (!_entries.TryGetValue(type, out var entry))
        {
            Debug.LogError($"등록되지 않은 컷씬 타입: {type}");
            onReady?.Invoke(null); // 안 부르면 대화가 영원히 멈춤-> cutscene = null로 전달
            yield break;
        }

        ACutScene cutScene = null;
        yield return StartCoroutine(GetCutSceneRoutine(entry.PrefabAddress, (result) => cutScene = result));

        if (cutScene == null) { onReady?.Invoke(null); yield break; }

        if (entry.IsShow) cutScene.Show(entry.Mode, onReady);
        else              cutScene.Hide(entry.Mode, onReady);
    }

    //OBSOLETE: 동기적 컷씬 로딩 및 실행 방식
    /*
    public ACutScene GetCutScene<T>() where T : ACutScene
    {
        string prefabAddress = typeof(T).Name switch
        {
            nameof(FadeCutScene) => _fadePrefabAddress,
            // 다른 컷씬 타입에 대한 주소를 여기에 추가
            _ => string.Empty,
        };

        if (string.IsNullOrEmpty(prefabAddress))
        {
            Debug.LogError($"No prefab address defined for cutscene type: {typeof(T).Name}");
            return null;
        }

        if (_currentCutScene is not T)
        {
            if (_currentCutScene != null)
            {
                Destroy(_currentCutScene.gameObject);
            }

            _currentCutScene = FindAnyObjectByType<T>();
            if (_currentCutScene == null)
            {
                GameObject prefab = Addressables.LoadAssetAsync<GameObject>(prefabAddress).WaitForCompletion();
                GameObject go = Instantiate(prefab);
                _currentCutScene = go.GetComponent<T>();
            }
        }
        return _currentCutScene;
    }
    */

    private readonly Dictionary<string, ACutScene> _cache = new();

    // 지금 로드 중인 프리팹 주소. 같은 프리팹을 동시에 두 번 요청하는 경우를 막는다.
    //   예) Ink 가 ~PlayCutScene("FadeInWhite", false) 와 ~PlayCutScene("FadeOut", true) 를 연달아 부르면
    //       두 요청이 같은 프레임에 들어온다. 첫 요청의 로드가 끝나기 전이라 캐시가 비어 있으므로,
    //       이 보호가 없으면 두 번째 요청도 프리팹을 새로 로드해 Fade Canvas 가 두 개 생긴다.
    //       그러면 Show 는 첫 번째 캔버스에, Hide 는 두 번째 캔버스에 걸려 첫 캔버스가 영원히 화면을 덮는다.
    private readonly HashSet<string> _loadingAddresses = new();

    private IEnumerator GetCutSceneRoutine(string address, Action<ACutScene> onResult)
    {
        // 먼저 온 요청이 같은 프리팹을 로드하는 중이면 그 로드가 끝날 때까지 기다렸다가 캐시를 쓴다.
        while (_loadingAddresses.Contains(address))
            yield return null;

        // Unity의 == 오버로드 덕분에 파괴된 오브젝트는 null로 취급됨
        if (_cache.TryGetValue(address, out var cached) && cached != null)
        {
            onResult(cached);
            yield break;
        }

        // 이미 캐시된 오브젝트가 없거나 파괴된 경우, Addressables를 통해 컷씬 프리팹을 비동기적으로 로드
        _loadingAddresses.Add(address);
        var handle = Addressables.LoadAssetAsync<GameObject>(address);
        yield return handle;
        _loadingAddresses.Remove(address);

        if (handle.Status != AsyncOperationStatus.Succeeded)
        {
            Debug.LogError($"컷씬 프리팹 로드 실패: {address}");
            onResult(null);
            yield break;
        }

        var cutScene = Instantiate(handle.Result).GetComponent<ACutScene>();
        Addressables.Release(handle); // 메모리 누수 방지

        _cache[address] = cutScene;
        onResult(cutScene);
    }

    void Awake()
    {
        BuildEntries();
    }
}
