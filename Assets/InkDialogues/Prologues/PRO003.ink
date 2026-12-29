EXTERNAL PlayBGM(string)
EXTERNAL PlaySFX(string)
EXTERNAL Wait(float)
EXTERNAL PlayCutScene(string)

-> Scene_003

=== Scene_003 ===
~PlayCutScene("FadeInSTD")

~PlaySFX("BIRD_CHIRP")

[연출] 데미안, 눈을 뜬다. 오늘의 두 번째 기상. # name: NAR # speaker: 2
[연출] 그리고 침대에 걸터 앉아서 무릎에 양 팔꿈치를 대고 # name: NAR # speaker: 2
[연출] 한 손은 턱에 가져가 수염을 어루만지며 생각한다. # name: NAR # speaker: 2

선택지라는 것이 원래 그렇다. 진짜 선택지는 옳은 것만 고르는 게 아니다. # name: DEMIAN # speaker: 2
둘 다 틀릴 수도, 모두 맞을 수도 있는 것이다. # name: DEMIAN # speaker: 2

그리고 나는 그 중에서 하나를 골라 몸을 이끌어야 한다. # name: DEMIAN # speaker: 2
그리고 나는 그런 선택을 잘 하는 사람이 아니다. # name: DEMIAN # speaker: 2
결코 내가 선택해서 어른이 된 적이 없으니까. # name: DEMIAN # speaker: 2

그저 살아남다 보니 불완전하고 불필요한 성숙을 낳았을 뿐이다. # name: DEMIAN # speaker: 2
그 중에서도 하나를 골라 몸을 이끈다는 것은 — # name: DEMIAN # speaker: 2
어리숙한 나에게 있어서 어쩌면 특권일 것이다. # name: DEMIAN # speaker: 2

~PlaySFX("FOOD_HATCH_OPEN")

[연출] 빵 한 조각과 물. # name: NAR # speaker: 2
[연출] 데미안, 받아서 먹는다. # name: NAR # speaker: 2

내일부터는 식사가 달라진다고 했다. # name: DEMIAN # speaker: 2
오스텐 사람들은 필요 없는 거짓말을 하지 않는다. # name: DEMIAN # speaker: 2
거짓말도 그들에게는 에너지 소비니까. # name: DEMIAN # speaker: 2

그렇다면 식사는 진짜로 달라질 것이다. 지금 내가 가진 가장 확실한 정보. # name: DEMIAN # speaker: 2

~PlaySFX("BOOTS_STEP")

어젯밤과 다르다. 더 가볍고 더 많다. # name: NAR # speaker: 2

이동이다. # name: DEMIAN # speaker: 2

[연출] 데미안, 자리에서 일어선다. # name: NAR # speaker: 2

준비하라고 했었지. # name: DEMIAN # speaker: 2
준비할 것은 아무것도 없었지만. # name: DEMIAN # speaker: 2

~PlaySFX("LOCK_TURN")

[연출] 철문이 열린다. # name: NAR # speaker: 2
[연출] 군인 둘이 문 양쪽에 서 있다. # name: NAR # speaker: 2

그 고상한 녀석은 보이지 않는다. # name: DEMIAN # speaker: 2

이동이다. # name: OFFICER # speaker: 1 # language: Osten

[연출] 복도. 길고 좁다. 천장이 낮다. # name: NAR # speaker: 2
[연출] 벽은 회색. # name: NAR # speaker: 2
[연출] 쓸모없는 것에 면적을 낭비하지 않는 사람들답게. # name: NAR # speaker: 2

[연출] 복도 끝 계단을 올라가자 문이 나온다. # name: NAR # speaker: 2

~PlaySFX("DOOR_OPEN")

[연출] 찬 공기가 먼저 들어온다. # name: NAR # speaker: 2
[연출] 데미안, 한 박자 멈춘다. 그리고 호흡. # name: NAR # speaker: 2
[연출] 하늘이 보인다. # name: NAR # speaker: 2
[연출] 구름이 낮게 깔려 있다. # name: NAR # speaker: 2
[연출] 아침 햇살이 그 사이로 희미하게 새어 나온다. # name: NAR # speaker: 2

닷새 동안 맡지 못했던 공기였다. # name: DEMIAN # speaker: 2

멈추지 마라. # name: OFFICER # speaker: 1 # language: Osten

[연출] 데미안, 다시 걷는다. # name: NAR # speaker: 2
[연출] 하늘에서 눈을 떼며. # name: NAR # speaker: 2

[연출] 뜰 안쪽에 뒷자리 창문에만 천으로 가려둔 수송차. # name: NAR # speaker: 2

나에게 풍경을 볼 여유 따위는 필요 없는 것이었다. 오스텐답게. # name: DEMIAN # speaker: 2

[연출] 데미안, 차에 오른다. # name: NAR # speaker: 2
~PlaySFX("DOOR_CLOSE")
[연출] 문이 닫힌다. 다시 어둠. # name: NAR # speaker: 2

그래도 아까 그 공기의 감각이 아직 코끝에 남아 있었다. # name: DEMIAN # speaker: 2

~PlayCutScene("FadeOutSTD")

-> END
