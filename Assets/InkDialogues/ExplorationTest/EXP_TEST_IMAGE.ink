// 이미지 컷씬 테스트용. 그림은 CutSceneImageTable 의 TEST_A / TEST_B / TEST_C.
EXTERNAL ShowImage(string)
EXTERNAL HideImage()
EXTERNAL Wait(float)
EXTERNAL PlayCutScene(string)

평소 대화창에 나오는 대사다.

~ShowImage("TEST_A")
그림 위의 텍스트 박스에 나오는 대사다.

~ShowImage("TEST_B")
같은 비율의 그림으로 서서히 바뀐 뒤의 대사다.

~ShowImage("TEST_C")
~Wait(2)
대사 없이 그림만 2초 보여 준 뒤의 대사다. 이 그림은 4:3 비율이다.

~PlayCutScene("FadeInSTD")
검은 화면에 나오는 대사다.

~ShowImage("TEST_A")
~PlayCutScene("FadeOutSTD")
검은 화면 뒤에서 그림을 바꾼 다음 걷었다.

~HideImage()
다시 평소 대화창이다.
-> END
