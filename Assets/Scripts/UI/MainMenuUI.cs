using UnityEngine;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    [SerializeField] private Image _backgroundImage;

    /// <summary>
    /// 새 게임. 버튼 OnClick 에 연결한다.
    /// 세이브를 새로 만들고 StoryDatabase.startingChapter(프롤로그)의 첫 항목부터 재생한다.
    /// 어느 씬을 띄울지는 그 항목의 sceneName 이 정하므로 여기서 씬을 고르지 않는다.
    /// </summary>
    public void StartNewGame()
    {
        StoryDirector.Instance.StartNewGame();
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public void QuitGame()
    {
    #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false; // 에디터 플레이 모드 종료
    #else
        Application.Quit(); // 빌드된 게임 종료
    #endif
    }

    void Awake()
    {
        // 게임 시작 시 게임 클리어 여부에 따른 배경 이미지 설정
        // ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
    }
}
