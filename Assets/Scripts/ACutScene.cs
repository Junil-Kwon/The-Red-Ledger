using System;
using UnityEngine;

public abstract class ACutScene : MonoBehaviour
{
    public virtual Color? DialogueTextColor => null;   // null이면 색을 건드리지 않음
    public abstract void Show(int mode, Action<ACutScene> onComplete = null);
    public abstract void Hide(int mode, Action<ACutScene> onComplete = null);

    /// <summary>지금 화면에 올라와 있는가. (Show 된 뒤 아직 Hide 되지 않았는가)</summary>
    public abstract bool IsShowing { get; }

    /// <summary>
    /// 컷씬 종류와 상관없이 "이 컷씬을 걷어라". mode 번호를 모르는 쪽(CutSceneManager.DismissAll)이 쓴다.
    /// immediate 가 false 면 그 컷씬의 기본 연출(페이드 등)로 사라진다.
    /// </summary>
    public abstract void Dismiss(bool immediate, Action<ACutScene> onComplete = null);
}
