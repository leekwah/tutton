# 할 일

화면 한쪽에 두고 쓰는 작은 Windows 투두리스트. .NET 10, WPF, MVVM으로 만들었고 외부 NuGet 패키지는 쓰지 않습니다.

## 실행

.NET 10을 대상으로 빌드하려면 Visual Studio 2026(18.0 이상)과 ".NET 데스크톱 개발" 워크로드가 필요합니다.

- **Visual Studio:** `Tutton.sln`을 열고 F5
- **명령줄:** `dotnet run --project Tutton`

데이터는 `%AppData%\TodoList\data.json`에 저장됩니다.

창의 가장자리나 모서리를 끌면 크기가 바뀌고, 다음에 열어도 그 크기로 뜹니다. 글자 크기는 그대로이고 목록과 입력칸이 넓어집니다. 가장 작게는 260×280입니다(처음 크기는 320×400).

## 배포용 exe 만들기

```
dotnet publish Tutton -p:PublishProfile=SingleFile
```

`artifacts\Tutton.exe` 하나가 만들어집니다(약 75MB, 64비트 Windows용). .NET까지 들어 있어서 받는 사람은 아무것도 설치하지 않아도 됩니다. 설정과 이유는 `Tutton/Properties/PublishProfiles/SingleFile.pubxml`에 있습니다.

- WPF의 네이티브 DLL은 처음 실행할 때 `%Temp%\.net` 아래에 풀립니다.
- .NET 보안 업데이트는 exe에 자동으로 반영되지 않습니다. 새 SDK로 다시 만들어 배포해야 합니다.

## 설정
제목줄의 톱니바퀴를 누르면 열립니다. 바꾼 값은 바로 저장됩니다.

- **Windows 시작 시 자동 실행:** 기본값은 꺼짐. 지금 실행 중인 `Tutton.exe`의 경로를 현재 사용자의 `Run` 레지스트리 키에 적습니다. 파일을 옮기거나 이름을 바꾸면 다시 켜야 합니다.
- **X를 눌러도 트레이에 남기기:** X나 Alt+F4를 처음 누르면 트레이로 숨길지 종료할지 한 번 묻고, 고른 것을 저장합니다. 여기서 바꿀 수 있습니다.
- **작업표시줄에 아이콘 보이기:** 기본값은 꺼짐. 켜면 창이 보이는 동안 작업표시줄에도 나오고, 트레이로 숨기면 함께 사라집니다.
- **글꼴:** 포함한 글꼴과 PC에 설치된 글꼴 중에서 고릅니다.
- **할 일 색:** 누르면 펼쳐집니다. 색 조합 다섯 가지와 띠의 굵기(얇게 1px, 보통 2px, 굵게 3px)를 고릅니다. 조합을 바꾸면 이미 색을 고른 할 일도 새 조합의 같은 자리 색으로 바뀝니다.
- **문구 설정:** 누르면 펼쳐집니다. 입력칸의 안내 문구와 할 일이 없을 때의 문구. 비우면 기본 문구로 돌아갑니다.
- **라이선스:** 앱에 들어 있는 글꼴, 색 조합, .NET의 라이선스 전문을 보여 줍니다.

## 단축키

| 키 | 동작 |
| --- | --- |
| Enter | 입력한 할 일 추가 |
| Tab / Shift+Tab | 다음 / 이전 컨트롤 |
| ↑ ↓ | 입력칸과 할 일 사이 이동 |
| Space | 완료 표시, 버튼 누르기 |
| Delete | 선택한 할 일 삭제 |
| Shift+F10 / 메뉴 키 | 선택한 할 일의 색 고르기 (← → 이동, Enter 선택, Esc 취소). 할 일을 우클릭해도 된다 |
| F2 | 제목 고치기 (Enter 저장, Esc 취소). 제목을 클릭해도 된다 |
| Esc | 설정 화면에서 할 일로 돌아가기 |
| Alt+방향키 | 창 옮기기 |
| Alt+Shift+방향키 | 창 크기 바꾸기 (→ ↓ 크게, ← ↑ 작게) |
| Alt+F4 | X 버튼과 같음. 트레이로 숨기기 또는 종료 |

## 폴더 구조

```
Tutton.sln
Tutton/
├─ App.xaml(.cs)          앱의 수명: 단일 실행, 트레이, 종료
├─ MainWindow.xaml(.cs)   화면과 창 동작: 끌기, 숨기기, 위치와 크기, 포커스, 제목 고치기, 색 고르기
├─ ViewModels/            할 일 데이터와 명령. 창을 알지 못함
├─ Models/AppState.cs     data.json에 저장되는 모양
├─ Services/
│  ├─ StateStore.cs       읽기, 안전한 저장, 손상 백업
│  ├─ WindowPlacement.cs  화면 밖 판단, 키보드로 크기 바꾸기(순수 계산)
│  ├─ ResizeBorder.cs     마우스가 창의 어느 가장자리에 있는지(순수 계산)
│  ├─ SingleInstance.cs   중복 실행 막기
│  ├─ TrayIcon.cs         NotifyIcon
│  ├─ FontCatalog.cs      포함한 글꼴 + PC 글꼴 목록
│  ├─ LicenseNotices.cs   exe 안의 라이선스 전문 읽기
│  └─ StartupRegistration.cs  Windows 시작 시 자동 실행(레지스트리)
├─ Controls/
│  ├─ InsetSurface.cs     안으로 들어간 면을 그리는 요소
│  └─ EnterInput.cs       한글 조합이 끝난 뒤 Enter 처리
├─ Themes/
│  ├─ Theme.xaml          색, 모서리, 그림자 값은 모두 여기
│  └─ Styles.xaml         컨트롤 템플릿
├─ Properties/PublishProfiles/  배포용 exe 설정
└─ Assets/                글꼴(Fonts), 색 조합과 .NET 라이선스(Licenses), 아이콘
```

## 핵심 코드가 이렇게 된 이유

**그림자와 글자를 형제로 나눴다** (`Themes/Styles.xaml`)
Effect를 건 요소는 자식까지 비트맵으로 그려집니다. 글자의 부모에 그림자를 걸면 글자도 흐려지므로, 그림자용 Border를 글자 뒤에 따로 둡니다. 안쪽 그림자는 WPF에 없어서 `InsetSurface.OnRender`에서 벡터로 직접 그립니다.

**한글 Enter는 조합이 끝난 뒤 추가한다** (`Controls/EnterInput.cs`)
조합 중의 Enter는 `Key.ImeProcessed`로 옵니다. 그때 바로 추가하면 마지막 글자가 빠질 수 있어서 표시만 해 두고 `TextInput` 이벤트 뒤에 추가합니다. 추가할 때 입력칸을 비우므로 Enter가 한 번 더 와도 빈 입력이 되어 무시됩니다. 같은 이유로 바인딩 대신 `InputBox.Text`를 직접 읽어 명령의 매개변수로 넘깁니다.

**제목에서는 클릭과 끌기를 구별한다** (`MainWindow.xaml.cs`)
제목 줄은 창을 끄는 곳이기도 합니다. 제목 글자를 누르면 바로 `DragMove`를 부르지 않고 기다렸다가, 누른 채 조금 움직이면 창을 끌고 그 전에 놓으면 제목을 고치게 합니다.

**임시 파일에 쓴 뒤 이름을 바꾼다** (`Services/StateStore.cs`)
`data.json`에 바로 쓰다가 꺼지면 반만 쓰인 파일이 남습니다. 임시 파일을 디스크까지 다 쓴 다음 이름만 바꿉니다. 파일이 잠겨서 못 읽은 경우는 손상으로 보지 않습니다. 빈 목록으로 시작하면 멀쩡한 파일을 덮어쓰기 때문입니다.

**위치는 실제 픽셀로 저장한다** (`MainWindow.xaml.cs`)
`Window.Left/Top`은 모니터 배율에 따라 뜻이 달라집니다. 배율이 다른 모니터를 섞어 써도 같은 자리에 돌아오도록 Win32 좌표를 씁니다. 화면 밖인지 판단하는 계산은 화면 API와 떼어 놓아 따로 테스트할 수 있습니다.

**어디가 창의 가장자리인지 직접 알려 준다** (`MainWindow.WndProc`, `Services/ResizeBorder.cs`)
창 둘레에는 그림자를 그릴 투명한 여백이 20px 있어서, WPF의 기본 크기 조절을 켜면 보이는 가장자리가 아니라 그 여백의 끝을 잡아야 합니다. 그래서 Windows가 "마우스가 창의 어느 부분에 있나?"(`WM_NCHITTEST`)라고 물을 때 보이는 카드를 기준으로 직접 답합니다. 커서 모양을 바꾸고 크기 조절을 시작하는 것도 직접 하지만, 마우스를 따라 창을 바꾸고 최소 크기를 지키는 일은 Windows가 처리합니다. 크기는 위치와 달리 논리 단위로 저장해서 모니터 배율이 바뀌어도 같은 크기로 보입니다.

**닫기는 한곳에서 정한다** (`MainWindow.OnClosing`)
X 버튼과 Alt+F4가 모두 `OnClosing`을 지나므로 여기서만 묻기, 숨기기, 종료를 나눕니다. 아직 고르지 않은 상태는 `data.json`의 `closeToTray`가 `null`인 것으로 구별합니다. `ShutdownMode="OnExplicitShutdown"`이라 창을 숨겨도 앱은 계속 돌고, 창이 정말 닫혔을 때만 `App`이 `Shutdown()`을 부릅니다.

**취소선을 직접 긋는다** (`MainWindow.xaml`의 `DoneStrike`)
기본 취소선은 글꼴 파일에 적힌 높이를 쓰는데, 포함한 글꼴들은 그 값이 글자 위쪽입니다. 기준선에서 글자 크기에 비례해 올린 위치에 그어 글꼴이 바뀌어도 가운데를 지나게 했습니다.

**할 일에는 색 값이 아니라 자리 이름을 저장한다** (`ViewModels/ColorSet.cs`)
`data.json`에는 `#E78284` 대신 `red`를 적습니다. 모든 색 조합이 같은 여섯 자리(red, orange, yellow, green, blue, purple)를 가지므로, 조합을 바꾸면 `MainViewModel`이 각 할 일의 실제 색만 다시 찾아 줍니다. 색 값은 `Theme.xaml`의 `ColorSets`에 모여 있습니다.

## 할 일 색 조합

| 이름 | 띠 | 글자와 체크 | 진하게 바꾼 글자색 |
| --- | --- | --- | --- |
| [Catppuccin](https://github.com/catppuccin/palette)(기본값) | Frappé | Latte | 4개 |
| [Open Color](https://github.com/yeun/open-color) | 4~6단계 | 9단계 | 3개 |
| [Flexoki](https://stephango.com/flexoki) | 400 | 600, 700 | 1개 |
| [Rosé Pine](https://github.com/rose-pine/palette) | Moon | Dawn | 5개 |
| [Radix Colors](https://github.com/radix-ui/colors) | 8단계 | 11단계 | 4개 |

모두 MIT 라이선스이고 전문은 `Tutton/Assets/Licenses/ColorSets.txt`에 있습니다. 띠는 출처의 값 그대로이고, 글자색은 바탕과의 명도 대비가 4.5:1보다 낮은 것만 같은 계열로 진하게 했습니다.

## 글꼴

글꼴 파일은 `Tutton/Assets/Fonts/`에 이미 들어 있습니다. 모두 SIL Open Font License 1.1이라 앱에 포함해 배포할 수 있고, 라이선스 전문(`OFL-*.txt`)은 exe 안에 들어가 설정 화면의 "라이선스"에서 볼 수 있습니다. 글꼴 파일(`.ttf`)을 지워도 빌드되며 맑은 고딕으로 표시됩니다.

| 이름 | 파일 | 한글 |
| --- | --- | --- |
| 푸어스토리(기본값) | `PoorStory-Regular.ttf` | 11,172자 |
| 하이멜로디 | `HiMelody-Regular.ttf` | 11,172자 |
| 개구 Light | `Gaegu-Light.ttf` | 2,350자. 없는 글자는 맑은 고딕 |

## Windows에서 점검할 목록

컴파일은 Linux의 .NET 10 SDK로 했고(경고 0, 오류 0), 화면과 동작은 Windows 호환 환경인 Wine에서 확인했습니다. 실제 Windows에서는 빌드, 창 표시, 중복 실행 방지까지 확인했습니다. 아래는 Wine으로 확인할 수 없었거나 결과가 다를 수 있는 항목입니다.

- [ ] Visual Studio에서 `Tutton.sln`이 열리고 F5로 실행된다
- [ ] 한글을 조합하는 중에 Enter를 눌러도 마지막 글자가 남고 한 번만 추가된다 (예: "우유", "값", "빨래 널기")
- [ ] 제목을 클릭해 한글로 고치고 Enter를 누르면 마지막 글자까지 저장된다
- [ ] 제목을 끌면 창이 움직이고 고치기는 시작되지 않는다
- [ ] 창의 네 변과 네 모서리를 끌면 크기가 바뀌고, 다시 실행해도 그 크기로 뜬다
- [ ] 조합 중이던 글자를 지우면 안내 문구가 다시 보인다
- [ ] 창 그림자가 부드럽고 글자가 또렷하다 (배율 100%, 125%, 150%)
- [ ] 마우스로 눌렀을 때는 포커스 테두리가 없고, Tab으로 옮기면 보인다
- [ ] 완료할 때 글자색이 부드럽게 옅어진다
- [ ] 할 일을 우클릭하면 그 아래에 색 창이 뜨고, 바깥을 누르면 닫힌다
- [ ] 핀을 켜면 다른 창 위에 남고, 끄면 가려진다
- [ ] 설정에서 켜지 않으면 창이 떠 있어도 작업표시줄에는 나오지 않고, "트레이로 숨기기"를 고르면 X와 Alt+F4로 숨긴 뒤 트레이 아이콘으로 다시 열린다
- [ ] 숨긴 상태에서 앱을 다시 실행하면 기존 창이 맨 앞으로 나온다
- [ ] PC 글꼴 목록이 뜨고, 고른 글꼴이 다시 실행해도 유지된다
- [ ] 배율이 다른 모니터로 옮겼다가 다시 실행해도 같은 자리에 뜬다
- [ ] 모니터를 뺀 뒤 트레이로 열면 보이는 곳에 뜬다
- [ ] 앱이 켜진 채로 Windows가 정상 종료된다
