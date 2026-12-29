EXTERNAL PlayBGM(string)
EXTERNAL PlaySFX(string)
EXTERNAL Wait(float)
EXTERNAL PlayCutScene(string)

-> Scene_008

=== Scene_008 ===
~PlayCutScene("FadeInSTD")

(연출) 수사관이 데미안을 데리고 건물 2층 끝 방으로 들어간다. # name: NAR
(연출) 좁은 공간. 낡은 책상 하나. # name: NAR
(연출) 의자가 셋 - 양 끝에 둘, 가운데 하나. # name: NAR
(연출) 천장에 매달린 전등. 그리고 정면에 커다란 유리창 # name: NAR

유리창에 손을 대본다. # name: DEMIAN
이쪽에서는 저쪽이 보인다. 저쪽에서는 이쪽이 보이지 않을 것이다. # name: DEMIAN

(연출) 수사관, 책상 위에 붉은 수첩 하나와 펜을 밀어놓는다. # name: NAR

모든 진술을 빠짐없이 기록하십시오. 정기적으로 제출합니다. # name: INVESTIGATOR # language: Osten

(연출) 데미안, 수첩을 집어 든다. 딱딱한 표지. 붉은색 # name: NAR
(연출) 아무것도 적혀 있지 않다. # name: NAR

(@@@해금연출@@@) 게임 UI 활성화. # name: NAR

(연출) 심문실 문이 열린다. 군인 둘이 들어온다. # name: NAR
(연출) 그 사이에 누군가가 있다. 잔뜩 웅크리고 있다. # name: NAR
(연출) 의자에 앉혀지자 고개를 든다. # name: NAR

어리다. # name: DEMIAN

(연출) 수사관 - 데미안 왼쪽. 포로 - 데미안 오른쪽. # name: NAR
(연출) 데미안을 그 가운데. # name: NAR
(연출) 데미안, 수첩을 펴고 펜을 든다. # name: NAR

이번 통역은 나에 대한 첫 번쨰 평가 자리다. # name: DEMIAN
쓸모를 입증해야 한다. 그렇지 않으면 내 유통기한은 더 짧아진다. # name: DEMIAN
우선 나의 능력을 증명해야한다. 가능한 오스텐 쪽에 유리하게 하자. # name: DEMIAN

(연출) 유리창 너머 관찰실. 그림자가 보인다. # name: NAR
(연출) 베크만이다. 데미안을 확인할 수 없다. # name: NAR # popupAfter: FirstInterrogation

시작합니다. # name: INVESTIGATOR # language: Osten

~PlayCutScene("FadeOutSTD")

-> END
