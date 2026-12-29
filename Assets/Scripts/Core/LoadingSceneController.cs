using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using System;
using UnityEngine.AddressableAssets;
using PrimeTween;

public class LoadingSceneController : MonoBehaviour
{
    #region Singleton

    private static LoadingSceneController instance;
    public static LoadingSceneController Instance
    {
        get
        {
            if (instance == null)
            {
                LoadingSceneController sceneController = FindAnyObjectByType<LoadingSceneController>();
                if (sceneController != null)
                {
                    instance = sceneController;
                }
                else
                {
                    // 인스턴스가 없다면 생성
                    instance = Create();
                }
            }

            return instance;
        }
    }

    #endregion

    private static LoadingSceneController Create()
    {
        // 리소스에서 로드
        GameObject loadingUI = Addressables.InstantiateAsync(_prefabPath).WaitForCompletion() as GameObject;
        return loadingUI.GetComponent<LoadingSceneController>();
    }

    private void Awake()
    {
        if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        DontDestroyOnLoad(gameObject);
    }
    [SerializeField] private float minimumLoadingTime = 2.0f;
    [SerializeField] private CanvasGroup mCanvasGroup;
    [SerializeField] private GameObject mControlTipPanel;
    [SerializeField] private TextMeshProUGUI mGameTipLabel;
    [SerializeField][TextArea] string[] mGameTips;

    private const string _prefabPath = "Assets/Prefabs/LoadingUI.prefab";

    private bool initialLoading = true; // 초기 로딩 여부를 나타내는 플래그

    private string mLoadSceneName;
    Action mOnSceneLoadAction;

    public void LoadScene(int sceneIndex, Action OnLoadaction = null)
    {
        gameObject.SetActive(true);
        SceneManager.sceneLoaded += OnSceneLoaded;
        mOnSceneLoadAction = OnLoadaction;

        string scenePath = SceneUtility.GetScenePathByBuildIndex(sceneIndex);
        string sceneName = System.IO.Path.GetFileNameWithoutExtension(scenePath);
        mLoadSceneName = sceneName;

        // 팁이 하나도 없으면 건너뛴다 (빈 배열에서 고르면 예외가 나 씬 전환이 멈춘다). Random.Range(int, int) 의 끝 값은 포함되지 않는다.
        if (!initialLoading && mGameTips.Length > 0) mGameTipLabel.text = mGameTips[UnityEngine.Random.Range(0, mGameTips.Length)];

        StartCoroutine(CoLoadSceneProcess());
    }
    
    public void LoadScene(string sceneName, Action OnLoadaction = null)
    {
        gameObject.SetActive(true);
        SceneManager.sceneLoaded += OnSceneLoaded;
        mOnSceneLoadAction = OnLoadaction;

        mLoadSceneName = sceneName;

        // 팁이 하나도 없으면 건너뛴다 (빈 배열에서 고르면 예외가 나 씬 전환이 멈춘다). Random.Range(int, int) 의 끝 값은 포함되지 않는다.
        if (!initialLoading && mGameTips.Length > 0) mGameTipLabel.text = mGameTips[UnityEngine.Random.Range(0, mGameTips.Length)];

        StartCoroutine(CoLoadSceneProcess());
    }

    private IEnumerator CoLoadSceneProcess()
    {
        float timer = 0.0f;
        //코루틴 안에서 yield return으로 코루틴을 실행하면.. 해당 코루틴이 끝날때까지 대기한다
        //if (!initialLoading) 
        //{
            //yield return StartCoroutine(Fade(true));
            FadeIn();
        //}

        InputManager.SetLoading(true); // 로딩 중에는 입력 비활성화

        //로컬 로딩
        AsyncOperation op = SceneManager.LoadSceneAsync(mLoadSceneName);

        op.allowSceneActivation = false;

        float process = 0.0f;

        //씬 로드가 끝나지 않은 상태라면?
        while (!op.isDone)
        {
            timer += Time.deltaTime;
            yield return null;

            if (op.progress < 0.9f)
            {
                //mProgressBar.fillAmount = op.progress;
            }
            else
            {
                process += Time.deltaTime * 5.0f;

                if (process > 1.0f && timer > minimumLoadingTime) op.allowSceneActivation = true;
            }
        }
    }

    /// <summary>
    /// 로딩 화면을 걷는 것을 잠시 미루게 하는 조건. true 를 돌려주는 동안 페이드아웃을 시작하지 않는다.
    /// StoryDirector 가 "대화 시스템이 컷씬을 준비 중이면 기다려라"로 꽂아 준다.
    /// 새 씬의 Ink 첫 줄이 FadeOutIMD(검은 화면) 같은 컷씬이면, 그 컷씬 프리팹이 비동기로 로드되는 몇 프레임 동안
    /// 로딩 화면이 먼저 걷히면 바뀐 씬이 잠깐 드러난다. 이 조건이 그 틈을 막는다.
    /// 안전장치로 최대 HoldFadeOutMaxSeconds 까지만 기다린다.
    /// </summary>
    public static Func<bool> HoldFadeOut;
    private const float HoldFadeOutMaxSeconds = 3f;

    private void OnSceneLoaded(Scene arg0, LoadSceneMode arg1)
    {
        if (arg0.name == mLoadSceneName)
        {
            //StartCoroutine(Fade(false));
            StartCoroutine(CoFadeOutWhenReleased());

            InputManager.SetLoading(false); // 씬이 완전히 로드되면 상태에 맞는 입력만 다시 활성화

            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }

    private IEnumerator CoFadeOutWhenReleased()
    {
        // 같은 프레임에 sceneLoaded 를 받은 다른 쪽(StoryDirector → DialogueManager)이 컷씬을 요청할 시간을 준다.
        yield return null;

        float waited = 0f;
        while (HoldFadeOut != null && HoldFadeOut() && waited < HoldFadeOutMaxSeconds)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        FadeOut();
    }

    private IEnumerator CoLateStart()
    {
        yield return new WaitForEndOfFrame();

        // 예약된 함수 실행
        mOnSceneLoadAction?.Invoke();
    }
    /*
    private IEnumerator Fade(bool isFadeIn)
    {
        float process = 0f;

        if (!isFadeIn)
            StartCoroutine(CoLateStart());

        while (process < 1.0f)
        {
            process += Time.unscaledDeltaTime;
            mCanvasGroup.alpha = isFadeIn ? Mathf.Lerp(0.0f, 1.0f, process) : Mathf.Lerp(1.0f, 0.0f, process);

            yield return null;
        }

        if (!isFadeIn)
        {
            gameObject.SetActive(false);

            if (initialLoading) 
            {
                mControlTipPanel.SetActive(true); // 첫 로딩이 끝난 후에는 컨트롤 힌트 패널 활성화
                mGameTipLabel.gameObject.SetActive(true); // 게임 팁 텍스트 활성화
                initialLoading = false; // 첫 로딩이 끝났으므로 플래그 업데이트
            }
        }
    }
    */

    private void FadeIn()
    {
        StartCoroutine(CoLateStart());
        
        Tween.Alpha(mCanvasGroup, 1f, 0.5f, Ease.Linear).OnComplete(() =>
        {
            // 페이드인 완료 후 필요한 작업 수행
        });
    }

    private void FadeOut()
    {
        Tween.Alpha(mCanvasGroup, 0f, 0.5f, Ease.Linear).OnComplete(() =>
        {
            // 페이드아웃 완료 후 필요한 작업 수행
            gameObject.SetActive(false);

            if (initialLoading) 
            {
                //mControlTipPanel.SetActive(true); // 첫 로딩이 끝난 후에는 컨트롤 힌트 패널 활성화
                //mGameTipLabel.gameObject.SetActive(true); // 게임 팁 텍스트 활성화
                initialLoading = false; // 첫 로딩이 끝났으므로 플래그 업데이트
            }
        });
    }
}