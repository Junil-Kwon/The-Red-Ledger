EXTERNAL PlayBGM(string)
EXTERNAL PlaySFX(string)
EXTERNAL Wait(float)
EXTERNAL PlayCutScene(string)

-> Scene_004

=== Scene_004 ===
~PlayCutScene("FadeInSTD")

~PlaySFX("바퀴소리. 자갈길")

밖을 볼수가 없으니 얼마나 어딜 향해 달렸는지 알 수 없었다. # name: DEMIAN # speaker: 2
대신, 내 감각을 믿어본다. # name: DEMIAN # speaker: 2

자갈길에서 포장도로로 바뀌는 소리. 커브를 도는 횟수. 속도가 줄어드는 타이밍. # name: DEMIAN # speaker: 2

브로커 짓을 하며 눈을 가리고도 경로를 외워야 했던 버릇이다. # name: DEMIAN # speaker: 2

어림잡아 수감소에서 북서쪽으로 세 번 방향을 바꿨다. # name: DEMIAN # speaker: 2
거리는 짧다. 같은 도시 안이거나 경계 근처일 것이다. # name: DEMIAN # speaker: 2

~PlaySFX("차가 멈춤")
~Wait(0.8)
~PlaySFX("문이 열림")

~PlayCutScene("FadeOutWhiteSTD")

-> END
