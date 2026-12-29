EXTERNAL PlayBGM(string)
EXTERNAL PlaySFX(string)
EXTERNAL Wait(float)
EXTERNAL PlayCutScene(string)

-> Scene_005

=== Scene_005 ===
~PlayCutScene("FadeInSTD")

콘크리트와 유리. 크고 반듯하고 차가운 건물. # name: NAR # speaker: 2
현판도 없다. 간판도 없다. # name: NAR # speaker: 2
이름 없는 건물. # name: NAR # speaker: 2

관공서처럼 생겼지만 관공서가 아닌 것 같은 — # name: DEMIAN # speaker: 2
오스텐의 건물들이 대부분 그런 얼굴을 하고 있다. # name: DEMIAN # speaker: 2

(연출) 데미안, 건물을 잠깐 올려다본다. # name: NAR # speaker: 2
군인이 말하기 전에 먼저 걷는다. # name: NAR # speaker: 2

어차피 들어가야 하는 곳이라면, 내 발로 걷는 편이 나았다. # name: DEMIAN # speaker: 2

(연출) 로비. 바닥이 매끄럽다. # name: NAR # speaker: 2
천장이 높다. 환기가 된다. # name: NAR # speaker: 2
곰팡이 냄새가 없다. # name: NAR # speaker: 2
(연출) 군인을 따라 복도를 걷는다. # name: NAR # speaker: 2
복도 끝 문 하나. # name: NAR # speaker: 2

들어가십시오. # name: SOLDIER # Language: Osten

(연출) 군인, 돌아선다. 안내는 거기까지. # name: NAR # speaker: 2
(연출) 데미안, 문을 연다. # name: NAR # speaker: 2
작은 방. # name: NAR # speaker: 2
창문이 하나 있다. 철망이 없다. # name: NAR # speaker: 2
침대, 책생, 의자, 수납장. # name: NAR # speaker: 2
구석에 낡은 라디오가 하나 있다. # name: NAR # speaker: 2

화려하지 않다. 하지만 곰팡이 냄새가 없고, 백열전구가 아니다. # name: DEMIAN # speaker: 2

충분하고 말고요. # name: DEMIAN # speaker: 2 # language: Osten

(연출) 데미안, 침대에 앉아 방 안을 둘러본다. # name: NAR # speaker: 2
구석의 라디오를 바라본다. # name: NAR # speaker: 2

도청 장치가 어디 있을지는 알 수 없었다. # name: DEMIAN # speaker: 2
있다고 가정하는 편이 맞겠지. # name: DEMIAN # speaker: 2

(연출) 데미안, 일어나 다이얼을 돌린다. # name: NAR # speaker : 2

~PlaySFX("라디오 켜짐, 지직거리는 잡음")
~Wait(0.8)
~PlaySFX("뉴스 앵커의 목소리")
~Wait(0.8)
~PlaySFX("데미안의 콧방귀, 다이얼을 돌림")

음악이라도 틀어둘까. # name: DEMIAN # speaker: 2

~PlaySFX("지직거리는 잡음")
~Wait(0.8)
~PlayBGM("동유럽 감성BGM")
~Wait(1.5)
~PlaySFX("노크 소리")

노크를 하는 군인은 드물었다. # name: DEMIAN # speaker: 2
들어오십시오. # name: DEMIAN # speaker: 2 # language: Osten

(연출) 문이 열린다. # name: NAR # speaker: 2

잘 쉬셨습니까. # name: BECKMANN # speaker: 0 # language: Osten

충분히요. # name: DEMIAN # speaker: 2 # language: Osten

~PlayCutScene("FadeOutSTD")

-> END
