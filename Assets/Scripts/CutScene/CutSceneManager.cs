using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

public enum CutSceneType
{
    FadeOutSTD,
    FadeOutIMD,
    FadeOutWhiteSTD,
    FadeOutWhiteIMD,
    FadeInSTD,
    FadeInIMD,
    // 다른 컷씬 타입 추가 가능
}

public class CutSceneManager : MonoBehaviour
{
    private string _fadePrefabAddress = "Assets/Prefabs/Fade Canvas.prefab";
    private const string ImagePrefabAddress = "Assets/Prefabs/Image Canvas.prefab";
    private const string ProfilePrefabAddress = "Assets/Prefabs/Profile Canvas.prefab";
    private const string ImageTableAddress = "Assets/ScriptableObjects/CutScene/CutSceneImageTable.asset";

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
            { CutSceneType.FadeOutSTD,       new(_fadePrefabAddress, 0, true)  },
            { CutSceneType.FadeOutIMD,       new(_fadePrefabAddress, 1, true)  },
            { CutSceneType.FadeOutWhiteSTD,  new(_fadePrefabAddress, 2, true)  },
            { CutSceneType.FadeOutWhiteIMD,  new(_fadePrefabAddress, 3, true)  },
            { CutSceneType.FadeInSTD,        new(_fadePrefabAddress, 0, false) },
            { CutSceneType.FadeInIMD,        new(_fadePrefabAddress, 1, false) },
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
        Enqueue(PlayCutSceneRoutine(type, onReady));
    }

    /// <summary>
    /// CutSceneImageTable 에 등록된 그림을 띄운다. 이미 그림이 떠 있으면 서서히 바꾼다.
    /// 페이드가 화면을 덮고 있으면 그 뒤에서 바로 띄운다. 화면에 다 올라오면 onReady 를 부른다 (실패해도 부른다).
    /// </summary>
    public void ShowImage(string id, Action onReady = null)
    {
        Enqueue(ShowImageRoutine(ImagePrefabAddress, id, onReady));
    }

    /// <summary>떠 있는 그림을 걷는다. 페이드가 화면을 덮고 있으면 그 뒤에서 바로 걷는다.</summary>
    public void HideImage(Action onReady = null)
    {
        Enqueue(HideImageRoutine(ImagePrefabAddress, onReady));
    }

    // =================================================================================
    //  요청 순서
    //
    //  Ink 는 대사 한 줄이 나오기 전까지의 함수를 한꺼번에 부르므로, 여러 컷씬 요청이 같은 순간에 들어온다.
    //  부른 순서대로 하나씩, 앞의 것이 끝난 다음에 실행한다.
    //    예) 검은 화면에서 ~ShowImage("A") ~PlayCutScene("FadeInSTD")
    //        동시에 실행하면 그림을 불러오기도 전에 검은 화면이 걷혀 뒤의 배경이 드러난다.
    // =================================================================================

    private readonly Queue<IEnumerator> _requests = new();
    private bool _isRunningRequests;

    private void Enqueue(IEnumerator request)
    {
        _requests.Enqueue(request);
        if (!_isRunningRequests) StartCoroutine(RunRequests());
    }

    private IEnumerator RunRequests()
    {
        _isRunningRequests = true;
        while (_requests.Count > 0)
            yield return StartCoroutine(_requests.Dequeue());
        _isRunningRequests = false;
    }

    /// <summary>
    /// 컷씬이 아닌 화면 변화(캐릭터 등장 등)를 컷씬과 같은 줄에 세운다. 앞의 컷씬이 끝난 뒤에 실행되고, 끝나면 onReady 를 부른다.
    ///   예) ~PlayCutScene("FadeOutSTD") ~HideCharacter("YERKO") ~PlayCutScene("FadeInSTD")
    ///       줄을 서지 않으면 화면이 다 어두워지기 전에 캐릭터가 사라지는 모습이 보인다.
    /// </summary>
    public void RunInOrder(IEnumerator routine, Action onReady = null)
    {
        Enqueue(RunInOrderRoutine(routine, onReady));
    }

    private IEnumerator RunInOrderRoutine(IEnumerator routine, Action onReady)
    {
        yield return StartCoroutine(routine);
        onReady?.Invoke();
    }

    /// <summary>
    /// 앞서 요청된 것이 모두 끝난 뒤, 화면에 올라와 있는 컷씬을 전부 서서히 걷는다.
    /// DismissAll 은 기다리는 요청을 버리므로, 새 대화가 첫 줄에서 캐릭터를 등장시키는 경우에는 쓸 수 없다.
    /// </summary>
    public void DismissAllInOrder(Action onReady = null)
    {
        Enqueue(DismissAllRoutine(onReady));
    }

    private IEnumerator DismissAllRoutine(Action onReady)
    {
        bool isCovered = IsCoveredByFade;

        int remaining = 0;
        foreach (KeyValuePair<string, ACutScene> pair in new List<KeyValuePair<string, ACutScene>>(_cache))
        {
            ACutScene cutScene = pair.Value;
            if (cutScene == null || !cutScene.IsShowing) continue;
            remaining++;
            cutScene.Dismiss(isCovered && IsUnderFade(pair.Key), _ => remaining--);
        }

        while (remaining > 0) yield return null;
        onReady?.Invoke();
    }

    /// <summary>실행 중이거나 기다리는 요청을 전부 버린다.</summary>
    private void CancelRequests()
    {
        StopAllCoroutines(); // 이 매니저의 코루틴은 모두 컷씬 요청이다
        _requests.Clear();
        _loadingAddresses.Clear();
        _isRunningRequests = false;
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
        var hidden = new HashSet<ACutScene>(); // 페이드 밑에 있어 바로 걷을 것
        if (manager != null)
        {
            // 걷는 동안 앞서 요청된 컷씬이 다시 올라오지 않게 한다.
            manager.CancelRequests();

            bool isCovered = manager.IsCoveredByFade;
            foreach (KeyValuePair<string, ACutScene> pair in manager._cache)
            {
                if (pair.Value == null || !pair.Value.IsShowing) continue;
                showing.Add(pair.Value);
                if (isCovered && manager.IsUnderFade(pair.Key)) hidden.Add(pair.Value);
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
            cutScene.Dismiss(immediate || hidden.Contains(cutScene), _ =>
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

        bool isDone = false;
        Action<ACutScene> onComplete = result =>
        {
            isDone = true;
            onReady?.Invoke(result);
        };

        if (entry.IsShow) cutScene.Show(entry.Mode, onComplete);
        else              cutScene.Hide(entry.Mode, onComplete);

        while (!isDone && cutScene != null) yield return null;
    }

    // =================================================================================
    //  이미지 컷씬
    // =================================================================================

    private CutSceneImageTable _imageTable;

    /// <summary>페이드가 화면을 덮고 있는가. 앞 요청이 끝난 뒤에 보므로, 올라와 있으면 완전히 덮인 상태다.</summary>
    private bool IsCoveredByFade =>
        _cache.TryGetValue(_fadePrefabAddress, out ACutScene fade) && fade != null && fade.IsShowing;

    /// <summary>
    /// 페이드보다 아래에 깔리는 컷씬인가. 페이드가 덮고 있는 동안 이런 컷씬은 보이지 않으므로, 한꺼번에 걷을 때 바로 걷는다.
    /// 같이 서서히 걷으면 옅어지는 페이드 사이로 비쳐 보인다. (예: 브리핑이 암전으로 끝난 뒤의 프로파일)
    /// </summary>
    private bool IsUnderFade(string prefabAddress) => prefabAddress != _fadePrefabAddress;

    private int ImageMode => IsCoveredByFade ? ImageCutScene.ModeImmediate : ImageCutScene.ModeFade;

    // prefabAddress 는 그림을 띄울 컷씬 프리팹이다. 이미지 컷씬과 프로파일이 이 과정을 함께 쓴다.
    private IEnumerator ShowImageRoutine(string prefabAddress, string id, Action onReady)
    {
        if (_imageTable == null)
        {
            var tableHandle = Addressables.LoadAssetAsync<CutSceneImageTable>(ImageTableAddress);
            yield return tableHandle;
            _imageTable = tableHandle.Result;
        }

        CutSceneImageEntry entry = _imageTable != null ? _imageTable.Find(id) : null;
        if (entry == null || !entry.image.RuntimeKeyIsValid())
        {
            if (_imageTable == null) Debug.LogError($"CutSceneImageTable 을 불러오지 못했습니다: {ImageTableAddress}");
            else if (entry == null)  Debug.LogError($"CutSceneImageTable 에 없는 ID 입니다: {id}");
            else                     Debug.LogError($"CutSceneImageTable 의 {id} 에 그림이 연결되지 않았습니다.");

            onReady?.Invoke(); // 안 부르면 대화가 영원히 멈춘다
            yield break;
        }

        ACutScene cutScene = null;
        yield return StartCoroutine(GetCutSceneRoutine(prefabAddress, result => cutScene = result));

        if (cutScene is not ImageCutScene imageCutScene) { onReady?.Invoke(); yield break; }

        var spriteHandle = Addressables.LoadAssetAsync<Sprite>(entry.image.RuntimeKey);
        yield return spriteHandle;

        if (spriteHandle.Status != AsyncOperationStatus.Succeeded)
        {
            Debug.LogError($"컷씬 이미지 로드 실패: {id}");
            Addressables.Release(spriteHandle);
            onReady?.Invoke();
            yield break;
        }

        imageCutScene.SetNextImage(spriteHandle); // 해제는 ImageCutScene 이 맡는다

        bool isDone = false;
        imageCutScene.Show(ImageMode, _ => isDone = true);
        while (!isDone && imageCutScene != null) yield return null;

        onReady?.Invoke();
    }

    private IEnumerator HideImageRoutine(string prefabAddress, Action onReady)
    {
        if (!_cache.TryGetValue(prefabAddress, out ACutScene cutScene) || cutScene == null || !cutScene.IsShowing)
        {
            Debug.LogWarning("HideImage: 떠 있는 이미지가 없습니다.");
            onReady?.Invoke();
            yield break;
        }

        bool isDone = false;
        cutScene.Hide(ImageMode, _ => isDone = true);
        while (!isDone && cutScene != null) yield return null;

        onReady?.Invoke();
    }

    // =================================================================================
    //  프로파일 (브리핑)
    //
    //  그림을 띄우고 걷는 것은 이미지 컷씬과 같다. 프리팹만 다르고(도장이 있는 Profile Canvas), 그림도 같은 표에서 찾는다.
    // =================================================================================

    /// <summary>
    /// CutSceneImageTable 에 등록된 프로파일 그림으로 화면을 덮는다. 규칙은 ShowImage 와 같다.
    /// </summary>
    public void ShowProfile(string id, Action onReady = null)
    {
        Enqueue(ShowImageRoutine(ProfilePrefabAddress, id, onReady));
    }

    /// <summary>떠 있는 프로파일에 도장을 찍는다. 다 찍히면 onReady 를 부른다.</summary>
    public void StampProfile(EStamp stamp, Action onReady = null)
    {
        Enqueue(StampProfileRoutine(stamp, onReady));
    }

    /// <summary>떠 있는 프로파일을 걷는다. 페이드가 화면을 덮고 있으면 그 뒤에서 바로 걷는다.</summary>
    public void HideProfile(Action onReady = null)
    {
        Enqueue(HideImageRoutine(ProfilePrefabAddress, onReady));
    }

    private IEnumerator StampProfileRoutine(EStamp stamp, Action onReady)
    {
        if (!_cache.TryGetValue(ProfilePrefabAddress, out ACutScene cutScene) || cutScene is not ProfileCutScene profile || !profile.IsShowing)
        {
            Debug.LogWarning("StampProfile: 떠 있는 프로파일이 없습니다. ShowProfile 을 먼저 부르세요.");
            onReady?.Invoke();
            yield break;
        }

        bool isDone = false;
        profile.Stamp(stamp, () => isDone = true);
        while (!isDone && profile != null) yield return null;

        onReady?.Invoke();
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
    //   예) Ink 가 ~PlayCutScene("FadeOutWhite", false) 와 ~PlayCutScene("FadeIn", true) 를 연달아 부르면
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

        // 불러오느라 길어진 프레임을 넘기고 시작한다. 바로 시작하면 그 시간까지 트윈에 더해져 페이드 앞부분이 건너뛰어진다.
        yield return null;
        onResult(cutScene);
    }

    void Awake()
    {
        BuildEntries();
    }
}
