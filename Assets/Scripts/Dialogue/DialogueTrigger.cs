using UnityEngine;

/// <summary>
/// 씬을 직접 열어 테스트할 때 대화를 바로 띄워 주는 트리거.
///
/// 정식 흐름(메인메뉴 → 새 게임)에서는 StoryDirector 가 StoryStep 에 적힌 DialogueData 를 틀기 때문에
/// 이 트리거까지 같이 틀면 대화가 두 번 시작된다. 그래서 StoryDirector 가 항목을 진행 중이면 침묵한다.
/// 씬을 단독으로 열었을 때(StoryDirector 없음)만 예전처럼 동작한다.
/// </summary>
public class DialogueTrigger : MonoBehaviour
{
    // 트리거에 연결된 DialogueData -> 추후에 데이터를 읽고 씬에 적용하는 로직을 구현해야 함
    [SerializeField] private DialogueData _dialogueData;

    private bool _drivenByDirector = false;

    void Awake()
    {
        // Singleton.Instance 는 없으면 빈 오브젝트를 만들어 버리므로, 있는지만 조용히 찾는다.
        StoryDirector director = FindAnyObjectByType<StoryDirector>();
        _drivenByDirector = director != null && director.CurrentStep != null;

        if (_drivenByDirector)
        {
            Debug.Log("[DialogueTrigger] StoryDirector 가 진행 중이므로 트리거는 동작하지 않습니다.");
            return;
        }

        DialogueManager.Instance.SetDialogue(_dialogueData);
    }

    void Start()
    {
        if (_drivenByDirector) return;
        DialogueManager.Instance.PlayDialogue();
    }
}
