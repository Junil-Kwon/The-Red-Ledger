EXTERNAL PlayBGM(string)
EXTERNAL StopBGM()
EXTERNAL PlaySFX(string)
EXTERNAL ShowProfile(string)
EXTERNAL StampProfile()
EXTERNAL GetLastObjectiveState()
EXTERNAL GetIntelPoint()
EXTERNAL GetChapterStamp()
EXTERNAL PlayCutScene(string)

// 테스트용 브리핑. 프로파일에 도장이 찍힌 뒤 베크만의 반응 대사가 이어진다. 대사는 임시다.
// 암전으로 끝낸다. 다음 대화가 암전 뒤에서 배경을 바꾸고 화면을 밝히며 시작한다.

-> Briefing

=== Briefing ===
~ShowProfile("PROFILE_YERKO")
~StampProfile()

~StopBGM()
~PlaySFX("군화 소리")

(연출) 좁은 복도. 형광등이 일정 간격으로 박혀있다. # name: NAR
(연출) 하나가 깜빡인다. 고장 난 것처럼. 아니면 원래 그런 것처럼. # name: NAR

{ GetChapterStamp():
    - "BLACK":
        기대에 부합했습니다. # name: BECKMANN # language: Osten
        
        (연출) 베크만, 서류를 본다. 들고 있지 않았는데 어느 순간 손에 있다. # name: NAR

        포로 상태 유지. 정보 획득 범위. 진술 일관성 # name: BECKMANN # language: Osten

        (연출) 서류를 접는다. # name: NAR

        기준치를 충족했습니다. # name: BECKMANN # language: Osten

        충족했다는 말. 넘었다는 말이 아니다. 충족이다. 깐깐한 놈. # name: DEMIAN

        ~ temp intel = GetIntelPoint()
        {
            - intel >= 9:
                오스텐의 기준에 맞게 움직였다는 뜻이다. # name: DEMIAN
                이게 지금 내가 원하는 건지는 아직 모르겠다. # name: DEMIAN
            - else:
                충분하다. # name: DEMIAN
                그들이 정한 기준. 내가 정한 기준이 아니다. # name: DEMIAN
        }

    - else:
        기준에 미치지 못했습니다. # name: BECKMANN # language: Osten

        (연출) 베크만, 서류를 한 번 본다. 접는다. 데미안을 보지 않는다. # name: NAR

        포로 상태 불안정. 정보 회수 불충분. # name: BECKMANN # language: Osten
        다음 번을 기대해 보겠습니다. # name: BECKMANN # language: Osten

        다음 기회. 다음이 있다는 뜻이다. 아직은 # name: DEMIAN
}

(연출) 복도 끝에 도달한다. 형광등 꺼진 구역. # name: NAR
(연출) 아이 하나가 바닥을 닦고 있다. 왜소하다. 고개를 들지 않는다. # name: NAR
(연출) 다른 사람들은 그냥 지나친다. # name: NAR

... # name: DEMIAN

벨리건 # name: BECKMANN # language: Osten

(연출) 데미안, 멈춘다. # name: NAR

상부측에서 연락을 넣어놨던 제안에 대한 피드백을 1시간 전에 받았습니다. # name: BECKMANN # language: Osten
앞으로 현재 카스텔 호른이 위치하고 있는 그라우펜 지역의 일부를 향한 외출 허가가 당신에게 떨어졌습니다. # name: BECKMANN # language: Osten

전에 말씀드린대로 충분한 범위의 이동 허가일 터입니다. # name: BECKMANN # language: Osten
물론 도망친다거나 당신답지 않게 어리석은 선택은 부디 삼가해주시길. # name: BECKMANN # language: Osten

이곳은 오스텐의 주요 국경도시입니다. # name: BECKMANN # language: Osten
관광객을 대신해서 군사 통제하에 놓여진지 수 년이 지났죠. # name: BECKMANN # language: Osten
그러니…무슨말인지는 이해했으리라 생각합니다. # name: BECKMANN # language: Osten

또한 그라우펜에는 사적 시설또한 존재합니다. # name: BECKMANN # language: Osten
조만간 기회가 된다면 방문해 보시는것도 작업 능율을 올리는 데 도움이 되겠죠. # name: BECKMANN # language: Osten

수고하셨습니다. 데미안. # name: BECKMANN # language: Osten

~PlaySFX("멀어지는 군화 소리")

(연출) 호위병이 데미안을 숙소 쪽으로 이끈다. # name: NAR

외출과 사적 시설. 베크만이 나를 유지보수 하는 방법을 이미 결정해뒀다는 뜻이다. # name: DEMIAN
그 결정이 나를 위한 건 아니다. # name: DEMIAN
그런데도 — 사회에서 피는 담배 맛이 다르다는 건 전역할 때 느꼈기에 웃음이 났다. # name: DEMIAN

(연출) 숙소 철문이 열린다. 데미안이 들어간다. 문이 닫힌다. # name: NAR

~PlaySFX("자물쇠 잠기는 소리")

~PlayCutScene("FadeOutSTD")
-> END
