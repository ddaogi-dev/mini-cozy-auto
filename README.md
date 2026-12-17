# 택배랑 턴테이블 자동으로 받아주는 툴 만들었어요 (비공식)

([English below](#english))

게임 켜두고 딴 거 하다 보면 택배 5개 꽉 차 있고 턴테이블 음표도 안 먹고 있고 해서, 그냥 제가 쓰려고 하나 만들었습니다. 써보니 괜찮아서 공유해요.

하는 건 단순합니다. PC 안 만지고 있을 때 게임 창 잠깐 앞으로 띄워서 택배 받고 턴테이블 누르고, 다시 원래 보던 창으로 돌려놔요. 컴퓨터 쓰는 중에는 안 건드립니다.

개발사(Tesseract Studio, Nugem Studio)나 배급사(Nugem Studio, Smilegate STOVE)랑은 전혀 상관없는 개인 툴이에요. 쓰다가 생기는 문제는 본인 책임이고, 게임 업데이트로 화면 바뀌면 안 될 수도 있습니다.

---

## 악성코드 걱정되시는 분들

이런 거 올리면 다들 제일 먼저 의심하실 것 같아서 따로 적어요.

**게임 화면 보고 클릭하는 거 말고는 진짜 아무것도 안 합니다.** 인터넷 연결하는 코드 자체가 없고, 게임 세이브나 메모리도 안 건드리고, 레지스트리도 안 건드리고, 관리자 권한도 안 씁니다.

그래도 말로만 하면 못 믿으실 테니까 exe 말고 **소스 코드 그대로** 올렸어요. 메모장으로 열어서 보시고 괜찮다 싶으면 그때 직접 빌드해서 쓰시면 됩니다.

코드 보시면 아시겠지만 하는 일은 이 정도예요.

- 게임 창 찾기 (실행 중인 프로그램 중에 MiniCozyRoom 찾음)
- 게임 화면 캡처해서 색 확인 (게이지 초록인지, 음표 숫자 바뀌었는지, 상자 나왔는지). 캡처는 메모리에서만 쓰고 저장 안 해요. 테스트 캡처 버튼 누를 때만 사진 하나 저장됨
- 게임 창 클릭
- 게임 창 앞으로 띄울 때 Alt 키 한 번 누름 (윈도우가 이거 안 하면 창 전환을 막아서요)
- 게임이 원래 남기는 로그 파일(Player.log) 읽기. 읽기만 하고 수정은 안 해요. 턴테이블 음표가 몇 개 나왔는지, 다 받았는지 확인하는 용도예요
- 마지막으로 마우스/키보드 쓴 시간만 확인. 뭘 눌렀는지는 모릅니다. 키로거 아니에요
- 설정이랑 로그 파일은 프로그램 폴더 안에만 저장

직접 확인하고 싶으시면 MiniCozy.cs 메모장으로 열고 Ctrl+F로 http, System.Net, Socket, Registry, WriteProcessMemory 같은 거 검색해보세요. 하나도 안 나와요. 코드 잘 모르시면 ChatGPT나 Claude한테 통째로 붙여넣고 위험한 거 있냐고 물어보셔도 되고요.

---

## 준비물
윈도우 10/11이면 따로 설치할 건 없어요. 파일 3개만 받으시면 됩니다.

- `MiniCozy.cs` (코드)
- `build.bat` (빌드용)
- `minicozy.ico` (아이콘)

이 페이지 위쪽 초록색 **Code** 버튼 → **Download ZIP** 으로 한 번에 받을 수 있어요. 코드는 받기 전에 여기서 `MiniCozy.cs` 눌러서 바로 보셔도 됩니다.

## 빌드
1. 파일 3개 아무 폴더에 같이 넣기
2. MiniCozy.cs랑 build.bat 메모장으로 한번 열어보기. 찜찜하면 여기서 그만두셔도 됩니다
3. 괜찮으면 build.bat 더블클릭
4. OK: MiniCozy.exe 뜨면 끝

윈도우에 원래 들어있는 C# 컴파일러로 빌드하는 거라 뭐 깔 필요 없어요. 남이 만든 exe 받는 게 아니라 내 컴에서 내가 본 코드로 만드는 거라 만들어진 exe는 SmartScreen 경고도 안 뜹니다.

인터넷에서 받은 zip이라 build.bat 실행할 때 "알 수 없는 게시자" 경고가 뜰 수 있어요. 코드 확인하셨으면 실행 누르시면 되고, 아예 안 뜨게 하려면 압축 풀기 전에 zip 파일 우클릭 → 속성 → 아래쪽 "차단 해제" 체크하고 푸시면 됩니다.

## 처음 실행하면
게임 켜놓고 MiniCozy.exe 실행하면 위치 설정 창이 떠요. 왼쪽 그림에 빨간 동그라미 깜빡이는 데에 마우스 올리고 Enter 누르면 됩니다. 클릭은 하지 마시고 올려만 두세요.

- 1번: 게임 화면 왼쪽 위 끝 (제목줄 포함)
- 2번: 게임 화면 오른쪽 아래 끝
- 3번: 방에 있는 턴테이블 가운데

끝나면 테스트 캡처 한번 눌러보세요. test_capture.png에 빨간 점이 레벨 게이지 위에, 초록 원이 턴테이블 위에 있으면 잘 된 거예요.

방 바꾸면 턴테이블 위치도 바뀌니까 위치 설정에서 T 누르면 턴테이블만 다시 잡을 수 있어요.

## 쓰는 법
그냥 켜두면 알아서 합니다. 창 닫으면 트레이로 들어가서 계속 돌아가요. 트레이 아이콘 더블클릭하면 다시 열리고요.

설정은 바꾸면 바로 저장돼요.

- 택배 확인 주기: 기본 30분
- 턴테이블 주기: 기본 25분. 게임 로그 보니까 음표가 1분에 1개씩, 최대 30개까지 쌓여요. 그래서 여유 있게 25분으로 해놨어요
- PC 안 쓸 때 대기: 기본 90초. 이 시간 동안 마우스 키보드 안 만지면 그때 움직여요
- 전체화면 중에도 받기: 기본은 꺼져 있어요. 켜면 유튜브 전체화면 보는 중에도 받는데 영상이 1~2초 끊겨요
- X 누르면 트레이로: 끄면 X가 그냥 종료됩니다
- 한국어 / English

게임할 때는 일시정지 눌러두시는 게 좋아요. 지금 받기 누르면 기다리지 않고 바로 받습니다.

윈도우 켤 때 자동 실행은 프로그램이 알아서 안 해요. 원하시면 Win+R 눌러서 shell:startup 열고 거기에 exe 바로가기 넣으시면 됩니다.

## 참고
- 게임 창 최소화하면 화면을 못 봐서 안 돼요. 다른 창 뒤에 깔아두는 건 괜찮아요
- 화면 잠겨 있으면 안 됩니다
- 직접 우클릭해서 꺼내놓고 안 주운 상자는 안 주워요
- 방마다 상자 떨어지는 위치가 다를 수 있어요. 택배를 꺼냈는데 상자를 못 찾으면 알림이 뜨니까, 그때 상자가 바닥에 있는 상태로 테스트 캡처 찍어서 댓글로 보내주세요
- 턴테이블을 눌러도 반응이 없으면 위치 다시 잡으라고 알림 떠요
- 지울 때는 폴더째 지우면 끝이에요

안 되거나 이상하게 클릭하면 위치 설정 다시 하고 테스트 캡처로 확인해보세요. 빌드 에러 나면 댓글로 에러 내용 남겨주시면 봐드릴게요.

## 업데이트

틈틈이 고치고 있어요. 잘 안 되면 여기서 최신 버전 받아서 build.bat 다시 돌려주세요. 설정이랑 위치는 그대로 남아요.

- 지금 버전: **v2026.12.18** (프로그램 창 제목에 버전이 나와요)
- 바뀐 내용은 위쪽 커밋 목록(Commits)에서 볼 수 있어요

---

<a id="english"></a>

# Made a little tool that auto-collects deliveries and turntable notes (unofficial)

I kept leaving the game running while doing other stuff and coming back to 5 full delivery boxes and a turntable I forgot to click. So I made this for myself, and it's been working well, so here it is.

What it does is simple. When you're not using your PC, it briefly brings the game window up, grabs the deliveries, clicks the turntable, then puts you back on whatever window you had open. It won't do anything while you're actually using your computer.

This is just a personal fan-made tool. Not affiliated with the developers (Tesseract Studio, Nugem Studio) or publishers (Nugem Studio, Smilegate STOVE). Use at your own risk, and it might break if an update changes the screen.

---

## Worried about malware?

Figured this would be everyone's first question, so here's the deal.

**It doesn't do anything except look at the game screen and click on it.** There's no internet code at all. It doesn't touch your save or game memory, doesn't touch the registry, and doesn't need admin rights.

I know "trust me" doesn't mean much, so I'm sharing the **source code** instead of an exe. Open it in Notepad, have a look, and only build it if you're happy with it.

Here's everything it does:

- Finds the game window (looks for MiniCozyRoom in the running programs)
- Captures the game screen to check colors (is the gauge green, did the note count change, did boxes show up). Captures stay in memory and aren't saved, except when you press Test capture
- Clicks on the game window
- Taps the Alt key once when bringing the game to the front (Windows blocks window switching otherwise)
- Reads the log file the game already writes (Player.log). Read-only, never modified. It's used to count how many turntable notes came out and when it's empty
- Checks when you last used your mouse/keyboard. Only the time, not what you pressed. Not a keylogger
- Saves its settings and logs inside its own folder only

If you want to check yourself, open MiniCozy.cs in Notepad and Ctrl+F for http, System.Net, Socket, Registry, WriteProcessMemory. None of them are in there. If you don't read code, you can paste the whole file into ChatGPT or Claude and ask if anything looks dangerous.

---

## What you need
Windows 10/11, nothing to install. Just 3 files:

- `MiniCozy.cs` (the code)
- `build.bat` (builds it)
- `minicozy.ico` (icon)

Grab them all with the green **Code** button at the top of this page → **Download ZIP**. You can also click `MiniCozy.cs` here to read the code before downloading.

## Building it
1. Put the 3 files in the same folder
2. Open MiniCozy.cs and build.bat in Notepad and take a look. If something feels off, just stop here
3. If it looks fine, double-click build.bat
4. When it says OK: MiniCozy.exe, you're done

It uses the C# compiler that already comes with Windows, so there's nothing to install. Since you're building the exe yourself from code you've seen instead of running some stranger's exe, SmartScreen won't complain about it.

Because the zip came from the internet, Windows may show an "unknown publisher" warning when you run build.bat. If you've checked the code, just click Run. To avoid it entirely, right-click the zip → Properties → tick "Unblock" at the bottom before extracting.

## First run
Start the game, then run MiniCozy.exe. A setup window pops up. Move your mouse to where the blinking red circle in the picture points and press Enter. Don't click, just hover.

- 1: top-left corner of the game window (including the title bar)
- 2: bottom-right corner of the game window
- 3: middle of the turntable in your room

Then hit Test capture. If test_capture.png has red dots on the level gauge and a green circle on the turntable, you're good.

The turntable moves when you switch rooms. Press T in the setup to redo just the turntable.

## Using it
Just leave it running. Closing the window sends it to the tray where it keeps working. Double-click the tray icon to bring it back.

Settings save as soon as you change them.

- Delivery check: 30 min by default
- Turntable interval: 25 min by default. According to the game's log, notes build up at 1 per minute up to a max of 30, so 25 leaves some room
- Wait until idle: 90 sec by default. It only moves once you haven't touched the mouse or keyboard for this long
- Collect during fullscreen: off by default. Turn it on and it'll collect even while you're watching fullscreen YouTube, but the video will hitch for a second or two
- X button hides to tray: turn it off and X just closes the app
- English / 한국어

Hit Pause while you're gaming. Collect now does it right away without waiting.

It doesn't add itself to startup. If you want that, press Win+R, type shell:startup, and drop a shortcut to the exe in there.

## Good to know
- If the game is minimized it can't see the screen. Behind other windows is fine
- Won't work while your screen is locked
- Boxes you released yourself and left lying around won't get picked up
- Boxes may land in different spots in different rooms. If it releases a delivery but can't find the boxes, you'll get a notice. Please take a Test capture with the boxes on the floor and post it in the comments
- If the turntable doesn't respond to clicks, it'll remind you to redo the positions
- To uninstall, just delete the folder

If it's clicking in weird places, redo the positions and check with Test capture. If the build fails, drop the error in the comments and I'll take a look.


## Updates

I keep fixing things now and then. If something isn't working, grab the latest version here and run build.bat again. Your settings and positions are kept.

- Current version: **v2026.12.18** (shown in the app's window title)
- See what changed in the commit history (Commits) at the top

---

License: MIT
