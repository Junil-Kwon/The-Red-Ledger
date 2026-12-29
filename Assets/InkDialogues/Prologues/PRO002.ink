EXTERNAL PlayBGM(string)
EXTERNAL PlaySFX(string)
EXTERNAL Wait(float)
EXTERNAL PlayCutScene(string)

-> Scene_002

=== Scene_002 ===
~PlayCutScene("FadeOutWhiteIMD")
~PlayCutScene("FadeInSTD")

앉아라. # name: OFFICER

(연출) 데미안, 천천히 눈을 뜨며 두 사람을 훑는다. # name: NAR

계급장. 복장. 손 # name: DEMIAN
총이 아니다. 서류를 들고 있다. # name: DEMIAN
오늘은 아닌가 보다. # name: DEMIAN

(연출) 두 번째 인물이 방 안으로 들어온다. # name: NAR
(연출) 군복 위에 걸친 코트. 손에 아무것도 없다. # name: NAR
(연출) 방 안을 한 번 둘러보더니 — # name: NAR
(연출) 작은 책상 앞 낡은 의자를 끌어 앉는다. # name: NAR
(연출) 마치 자기 사무실에 앉는 것처럼. # name: NAR

불편하셨겠습니다, 1409번 # name: BECKMANN

(연출) 잠시 침묵. # name: NAR
(연출) 베크만은 서두르지 않는다. # name: NAR
(연출) 방 안을 천천히 둘러본다. # name: NAR
(연출) 벽의 곰팡이 자국을. # name: NAR
(연출) 벌레가 낀 전구를. # name: NAR
(연출) 그리고 데미안을. # name: NAR

당신에 대해 꽤 알고 있습니다. # name: BECKMANN

(연출) 베크만, 서류를 펼치지 않고 말한다. 외워서 말하는 것처럼. 아니면 중요하지 않아서. # name: NAR

발레스카 출신. 중사 전역 # name: BECKMANN
이후 오스텐에서 관광업. # name: BECKMANN
전쟁 발발 후 밀입국 브로커. # name: BECKMANN
지난 2년간 양국 합산 추정 87명을 제3국으로 이송. # name: BECKMANN

(연출) 잠깐 멈춤. # name: NAR

정확합니까. # name: NAR

확인이 필요한 게 아니다. # name: DEMIAN
내가 듣고 있다는 걸 확인하는 절차다. # name: DEMIAN

당신은 두 가지 언어를 완벽하게 구사합니다. # name: BECKMANN
표준어만이 아니라. # name: BECKMANN

(연출) 베크만, 처음으로 데미안을 정면으로 본다. # name: NAR

사전에 등록하지 않는 이유가 있는 언어들까지. # name: BECKMANN

무슨 말을 하려는지 대략 감이 왔다. # name: DEMIAN
오스텐 사람들은 말을 돌리지 않는다. # name: DEMIAN
돌리는 것 자체가 비효율이니까. # name: DEMIAN
지금 이 정중한 서두는 그들답지 않다. # name: DEMIAN
그렇다는 건 — # name: DEMIAN
이건 명령이 아니라 제안이라는 뜻이다. # name: DEMIAN
제안을 하는 쪽은, 거절당할 가능성을 열어두는 쪽이다. # name: DEMIAN
그리고 나는 그 가능성이 얼마나 얇은지도 알고 있다. # name: DEMIAN

1409번. # name: BECKMANN

(연출) 베크만, 서류를 덮으며. # name: NAR

우리에게 도움을 주시겠습니까. # name: BECKMANN

등이 욱신거렸다. # name: DEMIAN
배식구가 열리기까진 아직 네 시간이 남았다. # name: DEMIAN
…조건이 뭡니까. # name: DEMIAN

형량 감면. # name: BECKMANN
현재 적용된 혐의는 국경법 위반, # name: BECKMANN
반국가 세력 협조, 체제 무결성 저해. # name: BECKMANN
합산하면 — 길게 설명할 필요는 없겠죠. # name: BECKMANN
협조 기간 동안 별도의 숙소를 제공합니다. 이 방은 아닙니다. # name: BECKMANN

[연출] 베크만, 천장을 한 번 올려다본다. # name: NAR

식사도 달라집니다. # name: BECKMANN
일정 구역 안에서의 외출도 허용됩니다. # name: BECKMANN

일정 구역. # name: DEMIAN
어느 정도입니까. # name: DEMIAN

충분한 범위입니다. # name: BECKMANN

충분하다. # name: DEMIAN
그들이 정한 기준이지 내가 정한 기준이 아니다. # name: DEMIAN
임무는 뭡니까. # name: DEMIAN

통역입니다. # name: BECKMANN

통역. # name: DEMIAN

심문 과정에서 발레스카 측 피의자 및 기타 참고인과 우리 수사관 사이의 통역. # name: BECKMANN
정확하고 신속하게. 그것이 전부입니다. # name: BECKMANN

전부라고 했다. # name: DEMIAN
그 말이 거짓말이라는 걸 # name: DEMIAN
그도 알고 나도 알았다. # name: DEMIAN
통역이 전부인 사람을 # name: DEMIAN
새벽 2시에 코트를 걸치고 # name: DEMIAN
직접 찾아오지는 않는다. # name: DEMIAN

[연출] 잠깐의 침묵. 데미안, 베크만을 본다. # name: NAR

거절하면요. # name: DEMIAN

[연출] 베크만, 미동도 없이 데미안을 본다. # name: NAR

1409번. # name: BECKMANN

[연출] 베크만, 천천히 일어선다. # name: NAR

당신은 이미 선택을 하셨습니다. # name: BECKMANN

[연출] 베크만, 등을 보이며 문 쪽으로 걷는다. # name: NAR

내일 아침 이동합니다. # name: BECKMANN
준비하십시오. # name: BECKMANN

~PlaySFX("DOOR_CLOSE")
~Wait(0.8)
~PlaySFX("LOCK_CLICK")

[연출] 다시 어둠. # name: NAR

준비할 것이 없다는 말은 하지 않았다. # name: DEMIAN
오늘 조식 먹을 시간은 줄려나. # name: DEMIAN

[연출] 한동안 아무것도 없다. # name: NAR
[연출] 데미안 혼자 어둠 속에 앉아 담배피는 흉내를 한 번 더낸다. # name: NAR

장난감 병정은 불 속에서도 자세를 잃지 않았다. # name: NAR
나는 지금 어떤 불 속으로 들어가는 걸까. # name: NAR

~PlayCutScene("FadeOutSTD")

-> END
