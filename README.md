# 할 일

화면 한쪽에 두고 쓰는 작은 Windows 투두리스트. 작업표시줄에는 나오지 않고 트레이 아이콘으로 열고 닫습니다. .NET 10, WPF, MVVM으로 만들었고 외부 NuGet 패키지는 쓰지 않습니다.

## 실행

.NET 10을 대상으로 빌드하려면 Visual Studio 2026(18.0 이상)과 ".NET 데스크톱 개발" 워크로드가 필요합니다.

- **Visual Studio:** `Tutton.sln`을 열고 F5
- **명령줄:** `dotnet run --project Tutton`

데이터는 `%AppData%\TodoList\data.json`에 저장됩니다.

## 단축키

| 키 | 동작 |
| --- | --- |
| Enter | 입력한 할 일 추가 |
| Tab / Shift+Tab | 다음 / 이전 컨트롤 |
| ↑ ↓ | 입력칸과 할 일 사이 이동 |
| Space | 완료 표시, 버튼 누르기 |
| Delete | 선택한 할 일 삭제 |
| F2 | 제목 고치기 (Enter 저장, Esc 취소). 제목을 클릭해도 된다 |
| Alt+방향키 | 창 옮기기 |
| Alt+F4 | 트레이로 숨기기 |

## 폴더 구조

```
Tutton.sln
Tutton/
├─ App.xaml(.cs)          앱의 수명: 단일 실행, 트레이, 종료
├─ MainWindow.xaml(.cs)   화면과 창 동작: 끌기, 숨기기, 위치, 포커스, 제목 고치기
├─ ViewModels/            할 일 데이터와 명령. 창을 알지 못함
├─ Models/AppState.cs     data.json에 저장되는 모양
├─ Services/
│  ├─ StateStore.cs       읽기, 안전한 저장, 손상 백업
│  ├─ WindowPlacement.cs  화면 밖 판단(순수 계산)
│  ├─ SingleInstance.cs   중복 실행 막기
│  ├─ TrayIcon.cs         NotifyIcon
│  └─ FontCatalog.cs      포함한 글꼴 + PC 글꼴 목록
├─ Controls/
│  ├─ InsetSurface.cs     안으로 들어간 면을 그리는 요소
│  └─ EnterInput.cs       한글 조합이 끝난 뒤 Enter 처리
├─ Themes/
│  ├─ Theme.xaml          색, 모서리, 그림자 값은 모두 여기
│  └─ Styles.xaml         컨트롤 템플릿
└─ Assets/Fonts/          글꼴과 라이선스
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

**닫기는 한곳에서 막는다** (`MainWindow.OnClosing`)
X 버튼과 Alt+F4가 모두 `OnClosing`을 지나므로 여기서만 숨기기로 바꿉니다. `ShutdownMode="OnExplicitShutdown"`이라 창이 없어도 앱은 계속 돌고, 트레이의 "종료"만 `Shutdown()`을 부릅니다.

**취소선을 직접 긋는다** (`MainWindow.xaml`의 `DoneStrike`)
기본 취소선은 글꼴 파일에 적힌 높이를 쓰는데, 포함한 글꼴들은 그 값이 글자 위쪽입니다. 기준선에서 글자 크기에 비례해 올린 위치에 그어 글꼴이 바뀌어도 가운데를 지나게 했습니다.

## 글꼴

글꼴 파일은 `Tutton/Assets/Fonts/`에 이미 들어 있습니다. 모두 SIL Open Font License 1.1이라 앱에 포함해 배포할 수 있고, 라이선스 전문(`OFL-*.txt`)이 빌드 결과의 `Licenses` 폴더에 함께 복사됩니다. 파일을 지워도 빌드되며 맑은 고딕으로 표시됩니다.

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
- [ ] 조합 중이던 글자를 지우면 안내 문구가 다시 보인다
- [ ] 창 그림자가 부드럽고 글자가 또렷하다 (배율 100%, 125%, 150%)
- [ ] 마우스로 눌렀을 때는 포커스 테두리가 없고, Tab으로 옮기면 보인다
- [ ] 완료할 때 글자색이 부드럽게 옅어진다
- [ ] 핀을 켜면 다른 창 위에 남고, 끄면 가려진다
- [ ] 창이 열려 있어도 작업표시줄에는 나오지 않고, X와 Alt+F4로 숨긴 뒤 트레이 아이콘으로 다시 열린다
- [ ] 숨긴 상태에서 앱을 다시 실행하면 기존 창이 맨 앞으로 나온다
- [ ] PC 글꼴 목록이 뜨고, 고른 글꼴이 다시 실행해도 유지된다
- [ ] 배율이 다른 모니터로 옮겼다가 다시 실행해도 같은 자리에 뜬다
- [ ] 모니터를 뺀 뒤 트레이로 열면 보이는 곳에 뜬다
- [ ] 앱이 켜진 채로 Windows가 정상 종료된다
