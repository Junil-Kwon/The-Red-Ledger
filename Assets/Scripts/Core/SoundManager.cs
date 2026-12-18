using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

// =====================================================================================
//  SoundManager
//
//  모든 소리의 재생을 맡는다. 소리는 문자열 ID 로 부르고, 클립은 SoundTable 에서 찾는다.
//
//  재생 방식 세 가지
//    PlayBGM  : 배경음악. 한 번에 하나만. 새 곡을 부르면 이전 곡과 서로 겹치며 바뀐다.
//    PlaySFX  : 한 번 나고 끝나는 소리. 여러 개가 겹칠 수 있다.
//    PlayLoop : StopLoop 로 멈출 때까지 반복되는 소리 (코골이, 시계). ID 마다 하나씩, 여러 ID 가 겹칠 수 있다.
//
//  볼륨
//    실제 크기 = 설정창의 마스터 x (BGM 또는 효과음) x 표에 적힌 크기 x 페이드.
//    BGM 과 루프는 매 프레임 다시 계산하므로 설정창에서 슬라이더를 움직이면 바로 반영된다.
//    효과음은 짧으므로 재생을 시작할 때의 설정을 따른다.
// =====================================================================================
public class SoundManager : Singleton<SoundManager>
{
    private const string SoundTableAddress = "Assets/ScriptableObjects/Sound/SoundTable.asset";

    [Header("Object Pool Settings")]
    [SerializeField] private int poolSize = 10; // 풀 크기

    [Header("Fade")]
    [SerializeField] private float _bgmFadeDuration = 1.0f;
    [SerializeField] private float _loopFadeDuration = 0.5f;

    /// <summary>재생 중인 BGM 또는 루프 하나.</summary>
    private class Voice
    {
        public AudioSource source;
        public bool isBgm;
        public float volume;      // 표에 적힌 크기
        public float fade;        // 0 ~ 1
        public float fadeSpeed;   // 초당 변화량. 양수면 커지고 음수면 작아진다
    }

    private SoundTable _table;
    private Queue<AudioSource> audioSourcePool; // 오브젝트 풀

    private readonly List<Voice> _voices = new();             // 사라지는 중인 것까지 포함한 전부
    private readonly Dictionary<string, Voice> _loops = new(); // 재생 중인 루프 (사라지는 중인 것은 빠진다)
    private Voice _bgm;

    private readonly HashSet<string> _reportedIds = new(); // 같은 문제를 매번 로그로 남기지 않기 위한 기록

    protected override void Awake()
    {
        base.Awake(); // Singleton의 Awake 호출

        if (Instance != this) return; // 곧 파괴될 중복 오브젝트는 초기화하지 않는다

        InitPool();
    }

    private void InitPool()
    {
        audioSourcePool = new Queue<AudioSource>();
        for (int i = 0; i < poolSize; i++)
        {
            audioSourcePool.Enqueue(CreateSource());
        }
    }

    private AudioSource CreateSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.enabled = false;
        return source;
    }

    private void Update()
    {
        for (int i = _voices.Count - 1; i >= 0; i--)
        {
            Voice voice = _voices[i];
            voice.fade = Mathf.Clamp01(voice.fade + voice.fadeSpeed * Time.unscaledDeltaTime);

            if (voice.fadeSpeed < 0f && voice.fade <= 0f)
            {
                _voices.RemoveAt(i);
                ReleaseSource(voice.source);
                continue;
            }

            ApplyVolume(voice);
        }
    }

    // =================================================================================
    //  BGM
    // =================================================================================

    /// <summary>표에서 ID 로 찾아 BGM 을 바꾼다. 이미 같은 곡이면 이어서 재생한다.</summary>
    public void PlayBGM(string id)
    {
        if (!TryGetEntry(id, out SoundEntry entry)) return;
        if (_bgm != null && _bgm.source.clip == entry.clip) return;

        if (_bgm != null) FadeOut(_bgm, _bgmFadeDuration);
        _bgm = StartVoice(entry.clip, entry.volume, true, _bgmFadeDuration);
    }

    /// <summary>BGM 을 서서히 멈춘다. 재생 중이 아니면 아무 일도 하지 않는다. (게임을 떠나 메인메뉴로 돌아갈 때)</summary>
    public void StopBGM()
    {
        if (_bgm == null) return;

        FadeOut(_bgm, _bgmFadeDuration);
        _bgm = null;
    }

    // =================================================================================
    //  루프
    // =================================================================================

    /// <summary>StopLoop 로 멈출 때까지 반복 재생한다. 이미 재생 중인 ID 면 아무 일도 하지 않는다.</summary>
    public void PlayLoop(string id)
    {
        if (_loops.ContainsKey(id)) return;
        if (!TryGetEntry(id, out SoundEntry entry)) return;

        _loops[id] = StartVoice(entry.clip, entry.volume, false, _loopFadeDuration);
    }

    /// <summary>반복 재생을 서서히 멈춘다. 재생 중이 아니면 아무 일도 하지 않는다.</summary>
    public void StopLoop(string id)
    {
        if (!_loops.Remove(id, out Voice voice)) return;
        FadeOut(voice, _loopFadeDuration);
    }

    /// <summary>모든 루프를 서서히 멈춘다.</summary>
    public void StopAllLoops()
    {
        foreach (Voice voice in _loops.Values) FadeOut(voice, _loopFadeDuration);
        _loops.Clear();
    }

    // =================================================================================
    //  효과음
    // =================================================================================

    /// <summary>한 번 재생한다.</summary>
    public void PlaySFX(string id)
    {
        if (!TryGetEntry(id, out SoundEntry entry)) return;

        AudioSource source = TakeSource();
        source.clip = entry.clip;
        source.loop = false;
        source.volume = entry.volume * SettingsVolume(false);
        source.Play();

        StartCoroutine(ReturnToPool(source, entry.clip.length));
    }

    /// <summary>특정 오브젝트의 AudioSource 로 한 번 재생한다.</summary>
    public void PlaySoundOnObject(string id, GameObject obj)
    {
        if (!TryGetEntry(id, out SoundEntry entry)) return;

        AudioSource source = obj.GetComponent<AudioSource>();
        if (source == null) source = obj.AddComponent<AudioSource>();

        source.clip = entry.clip;
        source.volume = entry.volume * SettingsVolume(false);
        source.Play();
    }

    // =================================================================================
    //  내부
    // =================================================================================

    /// <summary>
    /// 재생할 수 있는 항목을 찾는다. 표에 없으면 에러, 클립이 비어 있으면 경고를 ID 마다 한 번만 남긴다.
    /// 소리가 없다고 대화가 멈추면 안 되므로 예외는 던지지 않는다.
    /// </summary>
    private bool TryGetEntry(string id, out SoundEntry entry)
    {
        if (_table == null) _table = Addressables.LoadAssetAsync<SoundTable>(SoundTableAddress).WaitForCompletion();

        entry = _table != null ? _table.Find(id) : null;
        if (entry != null && entry.clip != null) return true;

        if (_reportedIds.Add(id))
        {
            if (_table == null) Debug.LogError($"[SoundManager] SoundTable 을 불러오지 못했습니다: {SoundTableAddress}");
            else if (entry == null) Debug.LogError($"[SoundManager] SoundTable 에 없는 ID 입니다: {id}");
            else Debug.LogWarning($"[SoundManager] {id} 에 연결된 클립이 없어 소리 없이 넘어갑니다.");
        }
        return false;
    }

    private Voice StartVoice(AudioClip clip, float volume, bool isBgm, float fadeDuration)
    {
        Voice voice = new Voice
        {
            source = TakeSource(),
            isBgm = isBgm,
            volume = volume,
            fade = 0f,
            fadeSpeed = 1f / Mathf.Max(fadeDuration, 0.01f),
        };

        voice.source.clip = clip;
        voice.source.loop = true;
        ApplyVolume(voice);
        voice.source.Play();

        _voices.Add(voice);
        return voice;
    }

    /// <summary>서서히 줄인다. 다 줄면 Update 가 정리한다.</summary>
    private static void FadeOut(Voice voice, float duration) => voice.fadeSpeed = -1f / Mathf.Max(duration, 0.01f);

    private static void ApplyVolume(Voice voice) =>
        voice.source.volume = voice.fade * voice.volume * SettingsVolume(voice.isBgm);

    private static float SettingsVolume(bool isBgm)
    {
        DataManager data = DataManager.Instance; // 종료 중에는 null
        if (data == null) return 1f;

        GameSettings settings = data.CurrentSettings;
        return settings.MasterVolume * (isBgm ? settings.BgmVolume : settings.SfxVolume);
    }

    /// <summary>풀에서 하나 꺼낸다. 남은 것이 없으면 새로 만들고, 다 쓰면 그것도 풀에 들어간다.</summary>
    private AudioSource TakeSource()
    {
        AudioSource source = audioSourcePool.Count > 0 ? audioSourcePool.Dequeue() : CreateSource();
        source.enabled = true;
        return source;
    }

    private void ReleaseSource(AudioSource source)
    {
        source.Stop();
        source.clip = null;
        source.enabled = false;
        audioSourcePool.Enqueue(source);
    }

    private IEnumerator ReturnToPool(AudioSource source, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        ReleaseSource(source);
    }
}
