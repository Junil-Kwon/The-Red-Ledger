EXTERNAL ShowProfile(string)
EXTERNAL StampProfile()
EXTERNAL GetLastObjectiveState()
EXTERNAL GetChapterStamp()
EXTERNAL PlayCutScene(string)

// 테스트용 브리핑. 프로파일에 도장이 찍힌 뒤 베크만의 반응 대사가 이어진다. 대사는 임시다.
// 암전으로 끝낸다. 다음 대화가 암전 뒤에서 배경을 바꾸고 화면을 밝히며 시작한다.

-> Briefing

=== Briefing ===
~ShowProfile("PROFILE_YERKO")
~StampProfile()

{ GetLastObjectiveState():
    - "GREEN": 포로는 끝까지 진술이 가능한 상태였습니다. # name: BECKMANN
    - "YELLOW": 포로의 진술이 중간부터 흔들렸습니다. # name: BECKMANN
    - else: 포로는 진술이 불가능한 상태로 끝났습니다. # name: BECKMANN
}

{ GetChapterStamp():
    - "RED": 포로의 반응이 예측 범위를 벗어났습니다. 원인을 파악해두겠습니다. # name: BECKMANN
    - "FADED": 확보된 정보가 기준에 미치지 못합니다. # name: BECKMANN
    - else: 기록은 이대로 올리겠습니다. # name: BECKMANN
}

오늘 브리핑은 이걸로 하겠습니다. # name: BECKMANN

~PlayCutScene("FadeOutSTD")
-> END
