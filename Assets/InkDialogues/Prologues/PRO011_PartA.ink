EXTERNAL PlayBGM(string)
EXTERNAL PlaySFX(string)
EXTERNAL Wait(float)
EXTERNAL PlayCutScene(string)
EXTERNAL HasStoryFlag(string)

-> Scene_011_PartA

=== Scene_011_PartA ===
~PlayCutScene("FadeInSTD")

(연출) 책상 위, 서류 한 묶음. 오늘 심문의 기록 # name: NAR
(연출) 서류 텍스트가 화면에 확대되어 표시된다. (문서 열람 UI???) # name: NAR

{
    - HasStoryFlag("YERKO_FALSE_AFFILIATION"):
        소속 불명... 흔치 않다. 겁에 질려도 소속만은 기계적으로 뱉는 법인데. # name: BECKMANN # language: Osten
    - else:
        소속 확인. 특별할 것 없다. # name: BECKMANN # language: Osten
}

계급이 없다는 건 정보의 상한선이 낮다는 뜻이다. 예측 범위 안이다.(??분기 합류??) # name: BECKMANN # language: Osten

나쁘지 않다. 첫 회차치고는. # name: BECKMANN # language: Osten

(연출) 베크만, 이 부분에서 멈춘다. # name: NAR

안정화 타이밍이 수사관의 압박 이후다. 압박이 효과를 낸 게 아니다. # name: BECKMANN # language: Osten
서류에 그 근거가 없다. # name: BECKMANN # language: Osten
그렇다면 - 통역과정에서 무언가가 개입됐다는 뜻이다. # name: BECKMANN # language: Osten

(연출) 비고란을 펼친다. # name: NAR

{
    - HasStoryFlag("YERKO_FALSE_MERCY") or HasStoryFlag("YERKO_DEPLOYMENT_INDUCED"):
        통역관, 수사관 지시 외 포로에게 추가 발화 확인됨. 내용 불명. # name: NAR
    - else:
        (비고란은 위 관찰실 메모 한 줄로 끝. 추가 줄 없음.) # name: NAR
}

(연출) 베크만, 그 항목을 두 번 읽는다. 옆에 아무것도 표시하지 않는다. # name: NAR

아직 판단할 단계가 아니다. 두 번 정도 더 보면 알 수 있을 것이다. # name: BECKMANN # language: Osten

(연출) 서류를 가지런히 정리해 서랍에 넣는다. 자물쇠를 잠근다. 그리고 처음으로 코트를 벗는다. # name: NAR

1409번 --- 아니, 벨리건을 쓸 만하다. # name: BECKMANN # language: Osten
그것으로 충분하다. # name: BECKMANN # language: Osten

~PlayCutScene("FadeOutSTD")

-> END
