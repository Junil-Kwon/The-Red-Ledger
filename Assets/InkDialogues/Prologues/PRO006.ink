EXTERNAL PlayBGM(string)
EXTERNAL PlaySFX(string)
EXTERNAL Wait(float)
EXTERNAL PlayCutScene(string)

-> Scene_006

=== Scene_006 ===
~PlayCutScene("FadeInSTD")

(연출) 베크만, 안으로 들어오며 의자를 끌어 앉는다. # name: NAR
책상 위에 서류 하나를 올려놓는다. 펼치지는 않는다. # name: NAR

내일부터 업무가 시작됩니다. # name: BECKMANN # language: Osten

(연출) 베크만, 말을 이으려는 순간 - # name: NAR

담배 한 대 피울 수 있겠습니까. # name: DEMIAN # language: Osten

(연출) 베크만, 잠깐 데미안을 본다. # name: NAR
그리고 옆에 서 있는 병사에게 손짓한다. # name: NAR

안 그래도 오늘 새벽에 담배 피우는 흉내를 내시는 걸 보고 준비해 두라고 해놨습니다. # name: BECKMANN # language: Osten

(연출) 병사가 담배 한 갑을 건넨다. 베크만이 받아 데미안에게 내민다. # name: NAR

저도 흡연자라 이해합니다. 이건 필요한 것이죠. # namme: BECKMANN # language: Osten

이건 필요하다. 그렇다면 지금부터 내가 해야 할 일은 하나다. # name: DEMIAN

그에게 있어서 필요 없는 것을 조금이라도 파악한다. # name: DEMIAN

그럼 흡연장으로 가시죠. 방에서 피우는 건 별로 선호하지 않아서. # name: BECKMANN # language: Osten

확실히 충분하네요. # name: DEMIAN # language: Osten

~PlayCutScene("FadeOutSTD")

-> END
