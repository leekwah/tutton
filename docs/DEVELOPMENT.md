# 개발 문서

Tutton을 고치거나 코드를 읽는 사람을 위한 문서입니다. 쓰는 법은 [README](../README.md)에 있습니다. .NET 10, WPF, MVVM으로 만들었고 외부 NuGet 패키지는 쓰지 않습니다.

## 실행

.NET 10을 대상으로 빌드하려면 Visual Studio 2026(18.0 이상)과 ".NET 데스크톱 개발" 워크로드가 필요합니다.

- **Visual Studio:** `Tutton.sln`을 열고 F5
- **명령줄:** `dotnet run --project Tutton`

## 배포용 exe 만들기

```
dotnet publish Tutton -p:PublishProfile=SingleFile
```

`artifacts\Tutton.exe` 하나가 만들어집니다(약 70MB, 64비트 Windows용). .NET까지 들어 있어서 받는 사람은 아무것도 설치하지 않아도 됩니다. 설정과 이유는 `Tutton/Properties/PublishProfiles/SingleFile.pubxml`에 있습니다.

- WPF의 네이티브 DLL은 처음 실행할 때 `%Temp%\.net` 아래에 풀립니다.
- .NET 보안 업데이트는 exe에 자동으로 반영되지 않습니다. 새 SDK로 다시 만들어 배포해야 합니다.

### 새 버전 공개하기

1. `Tutton/Tutton.csproj`의 `Version`을 올립니다(예: `1.0.1`). 버전은 이곳에서만 정합니다.
2. 위의 명령으로 exe를 만듭니다.
3. GitHub Release를 태그 `v1.0.1`처럼 `v` + 버전으로 만들고 `Tutton.exe`와 `licenses/THIRD-PARTY-NOTICES.txt`를 올립니다.

앱은 최신 Release에서 이름이 정확히 `Tutton.exe`인 파일을 찾습니다. 이름이 다르거나 태그와 exe의 버전이 다르면 업데이트하지 않습니다. Pre-release로 표시한 것은 최신으로 보지 않습니다.

## 배포할 때 함께 올릴 고지

앱에 글꼴이나 외부 패키지는 들어 있지 않지만, `Tutton.exe`에는 .NET이 통째로 들어 있습니다. exe를 나누어 줄 때는 `licenses/THIRD-PARTY-NOTICES.txt`를 함께 올립니다.

- .NET의 대부분은 MIT 라이선스이지만, Windows용 단일 파일 exe에 들어간 런타임과 WPF의 일부 DLL은 .NET Library License, `D3DCompiler_47_cor3.dll`은 Windows SDK License입니다([Microsoft의 안내](https://github.com/dotnet/core/blob/main/license-information-windows.md)).
- 이 파일은 .NET 10.0.16에 맞춘 것입니다. SDK를 올려 런타임 버전이 바뀌면 고지도 새 버전의 것으로 바꿉니다.

## 폴더 구조

```
Tutton.sln
Tutton/
├─ App.xaml(.cs)          앱의 수명: 단일 실행, 트레이, 종료
├─ ListWindows.cs         여러 창을 열기, 숨기기, 닫기. 목록과 창을 짝짓는다
├─ MainWindow.xaml(.cs)   할 일 목록 하나의 화면과 창 동작: 끌기, 숨기기, 위치와 크기, 포커스, 제목과 할 일 고치기, 색 고르기, 마감일과 반복 정하기, 모아 보기
├─ ListsWindow.xaml(.cs)   "할 일 목록": 숨긴 창까지 모두 보고 열거나 지우기
├─ ViewModels/            할 일 데이터와 명령. 창을 알지 못함
├─ Models/AppState.cs     data.json에 저장되는 모양
├─ Services/
│  ├─ StateStore.cs       읽기, 안전한 저장, 손상 백업
│  ├─ WindowPlacement.cs  화면 밖 판단, 새 창의 자리, 키보드로 크기 바꾸기(순수 계산)
│  ├─ ResizeBorder.cs     마우스가 창의 어느 가장자리에 있는지(순수 계산)
│  ├─ ThemeResources.cs   테마 파일을 창의 리소스에 덧입히기
│  ├─ WindowsMode.cs      Windows가 다크 모드인지(레지스트리 읽기)
│  ├─ DueDates.cs         마감일과 반복의 날짜 계산과 문장, 시간 읽기(순수 계산)
│  ├─ ColorMath.cs        색 값 읽기, 읽히는 글자색 찾기(순수 계산)
│  ├─ SingleInstance.cs   중복 실행 막기
│  ├─ TrayIcon.cs         NotifyIcon
│  ├─ Updater.cs          새 버전 찾기, 내려받아 확인하기, exe 바꾸기
│  ├─ FontCatalog.cs      PC에 설치된 글꼴 목록
│  └─ StartupRegistration.cs  Windows 시작 시 자동 실행(레지스트리)
├─ Controls/
│  ├─ InsetSurface.cs     안으로 들어간 면을 그리는 요소
│  ├─ SmoothText.cs       글자색을 부드럽게 바꾸기
│  ├─ ColorPad.cs         색을 만드는 네모판과 색상 막대
│  ├─ EnterInput.cs       한글 조합이 끝난 뒤 Enter 처리
│  └─ DeletePrompt.xaml(.cs) 창을 지우기 전에 묻는 내용. MainWindow와 ListsWindow가 함께 쓴다
├─ Themes/
│  ├─ Theme.xaml          기본 테마. 색, 모서리, 그림자, 간격 값은 모두 여기
│  ├─ Dark.xaml 등        다른 테마. 기본과 다른 값만 적는다
│  └─ Styles.xaml         컨트롤 템플릿
├─ Properties/PublishProfiles/  배포용 exe 설정
└─ Assets/                아이콘
docs/DEVELOPMENT.md       이 문서
licenses/                 exe에 들어가는 .NET의 고지. 배포할 때 exe와 함께 올린다
```

## 핵심 코드가 이렇게 된 이유

**그림자와 글자를 형제로 나눴다** (`Themes/Styles.xaml`)
Effect를 건 요소는 자식까지 비트맵으로 그려집니다. 글자의 부모에 그림자를 걸면 글자도 흐려지므로, 그림자용 Border를 글자 뒤에 따로 둡니다. 안쪽 그림자는 WPF에 없어서 `InsetSurface.OnRender`에서 벡터로 직접 그립니다.

**테마는 값만 덧입힌다** (`Services/ThemeResources.cs`, `Themes/`)
`Theme.xaml`에 모든 값이 있고, `Dark.xaml` 같은 파일에는 그와 다른 값만 같은 이름으로 적습니다. WPF는 리소스를 나중에 넣은 사전부터 찾기 때문에, 테마를 고르면 그 파일을 맨 뒤에 넣는 것만으로 값이 바뀝니다. 컨트롤의 구조는 `Styles.xaml` 하나를 모든 테마가 함께 씁니다.

- `StaticResource`는 처음 한 번만 값을 가져오고 `DynamicResource`는 바뀔 때마다 다시 가져옵니다. 그래서 테마의 값은 모두 `DynamicResource`로 씁니다.
- 테마 파일에는 `TextColor`처럼 색만 적습니다. 화면에 쓰는 `TextBrush`는 `ThemeResources`가 만듭니다.
- 새 테마를 만들려면 파일을 하나 더하고 `Theme.xaml`의 `Themes`에 한 줄을 더합니다.
- 앱에는 기본 테마만 있고, 고른 테마는 창의 `Resources`에 덧입힙니다. WPF는 창의 리소스를 앱보다 먼저 찾으므로 창마다 테마가 달라도 됩니다.

**완료한 할 일은 눌린 면을 겹쳐 보여 준다** (`MainWindow.xaml`의 `Pressed`)
튀어나온 면 위에 안으로 들어간 면(`InsetSurface`)을 투명하게 겹쳐 두고, 완료하면 그 면을 서서히 나타내면서 그림자를 없앱니다. 면의 색은 테마의 `DoneItemColor`입니다. 글자는 두 바탕 모두에서 읽혀야 하므로 `ItemBackColor`에는 둘 중 읽기 어려운 쪽의 색을 적습니다.

**글자색은 Storyboard 대신 `SmoothText`로 바꾼다** (`Controls/SmoothText.cs`)
템플릿 안의 Storyboard는 미리 굳혀 두기 때문에 `DynamicResource`를 넣으면 오류가 납니다. 완료할 때 글자가 부드럽게 옅어지는 효과를 테마마다 다른 색으로 하려고, 색이 바뀌는 순간 코드에서 애니메이션을 만듭니다.

**Windows 설정은 바뀔 때 알림을 받는다** (`MainWindow.WndProc`, `Services/WindowsMode.cs`)
다크 모드를 바꾸면 Windows가 모든 창에 `WM_SETTINGCHANGE`를 보냅니다. 트레이로 숨긴 창도 받으므로 주기적으로 확인할 필요가 없습니다.

**창이 여러 개여도 프로세스는 하나다** (`ListWindows.cs`, `ViewModels/TodoLists.cs`)
프로세스를 여러 개 띄우면 같은 `data.json`을 서로 덮어씁니다. 그래서 한 프로세스가 목록마다 `MainViewModel`과 `MainWindow`를 하나씩 만들고 파일은 한 번에 씁니다. 창마다 다른 값(할 일, 제목, 자리, 크기, 핀, 테마)은 `ListState`에, 함께 쓰는 값은 `AppState`에 있습니다. 창이 하나뿐이던 0.0.1의 파일에는 `lists`가 없으므로, 바깥에 적힌 값을 첫 번째 목록으로 읽습니다.

**한글 Enter는 조합이 끝난 뒤 추가한다** (`Controls/EnterInput.cs`)
조합 중의 Enter는 `Key.ImeProcessed`로 옵니다. 그때 바로 추가하면 마지막 글자가 빠질 수 있어서 표시만 해 두고 `TextInput` 이벤트 뒤에 추가합니다. 추가할 때 입력칸을 비우므로 Enter가 한 번 더 와도 빈 입력이 되어 무시됩니다. 같은 이유로 바인딩 대신 `InputBox.Text`를 직접 읽어 명령의 매개변수로 넘깁니다.

**제목에서는 클릭과 끌기를 구별한다** (`MainWindow.xaml.cs`)
제목 줄은 창을 끄는 곳이기도 합니다. 제목 글자를 누르면 바로 `DragMove`를 부르지 않고 기다렸다가, 누른 채 조금 움직이면 창을 끌고 그 전에 놓으면 제목을 고치게 합니다.

**지운 할 일은 자리와 함께 쌓아 둔다** (`ViewModels/MainViewModel.cs`)
지울 때마다 할 일과 그 번호를 `Stack`에 넣고, Ctrl+Z를 누르면 마지막에 넣은 것부터 꺼냅니다. 새 할 일은 항상 맨 위에 들어가 나머지를 한 칸씩 밀기 때문에, 추가할 때마다 쌓아 둔 번호도 하나씩 밀어서 자리를 맞춥니다.

**Ctrl+Z는 마지막에 한 일을 되돌린다** (`MainWindow.UndoesDelete`)
글자를 고치는 중에는 `TextBox`의 글자 되돌리기에 맡깁니다. 새 할 일 입력칸은 할 일을 추가하거나 지울 때 글자 기록을 비우므로, 그 뒤로 쓴 글자가 있으면 글자를, 없으면 지운 할 일을 되돌립니다.

**"삭제 취소"는 방금 지운 것만 되돌린다** (`MainViewModel.UndoOffers`)
버튼과 Ctrl+Z는 같은 `Stack`을 씁니다. 다만 버튼은 나와 있는 동안 지운 횟수만큼만 되돌립니다. 버튼을 연달아 눌렀을 때 오래전에 지운 것까지 되살아나면 놀랄 수 있기 때문입니다. 시간이 지나도 사라지지 않고, 할 일을 추가하거나 고치거나 체크하면, 또는 창을 숨기면 사라집니다. 반복하는 할 일의 체크가 저절로 풀리는 것은 사용자가 한 일이 아니므로 버튼을 그대로 둡니다. 누르면 옆 버튼의 자리가 바뀌므로, 두 번 눌렀을 때 두 번째 클릭이 다른 버튼에 떨어지지 않게 잠깐 무시합니다.

**임시 파일에 쓴 뒤 이름을 바꾼다** (`Services/StateStore.cs`)
`data.json`에 바로 쓰다가 꺼지면 반만 쓰인 파일이 남습니다. 임시 파일을 디스크까지 다 쓴 다음 이름만 바꿉니다. 파일이 잠겨서 못 읽은 경우는 손상으로 보지 않습니다. 빈 목록으로 시작하면 멀쩡한 파일을 덮어쓰기 때문입니다.

**위치는 실제 픽셀로 저장한다** (`MainWindow.xaml.cs`)
`Window.Left/Top`은 모니터 배율에 따라 뜻이 달라집니다. 배율이 다른 모니터를 섞어 써도 같은 자리에 돌아오도록 Win32 좌표를 씁니다. 화면 밖인지 판단하는 계산은 화면 API와 떼어 놓아 따로 테스트할 수 있습니다.

**어디가 창의 가장자리인지 직접 알려 준다** (`MainWindow.WndProc`, `Services/ResizeBorder.cs`)
창 둘레에는 그림자를 그릴 투명한 여백이 20px 있어서, WPF의 기본 크기 조절을 켜면 보이는 가장자리가 아니라 그 여백의 끝을 잡아야 합니다. 그래서 Windows가 "마우스가 창의 어느 부분에 있나?"(`WM_NCHITTEST`)라고 물을 때 보이는 카드를 기준으로 직접 답합니다. 커서 모양을 바꾸고 크기 조절을 시작하는 것도 직접 하지만, 마우스를 따라 창을 바꾸고 최소 크기를 지키는 일은 Windows가 처리합니다. 크기는 위치와 달리 논리 단위로 저장해서 모니터 배율이 바뀌어도 같은 크기로 보입니다.

**닫기는 한곳에서 정한다** (`MainWindow.OnClosing`)
X 버튼과 Alt+F4가 모두 `OnClosing`을 지나므로 여기서만 묻기, 숨기기, 종료를 나눕니다. 다른 창이 떠 있으면 그 창만 숨기고, 묻거나 종료하는 것은 마지막 창에서만 합니다. "모두 숨기기"는 앱을 끝내지 않으므로 `OnClosing`을 거치지 않고 `HideToTray`로 숨깁니다. 아직 고르지 않은 상태는 `data.json`의 `closeToTray`가 `null`인 것으로 구별합니다. `ShutdownMode="OnExplicitShutdown"`이라 창을 숨겨도 앱은 계속 돌고, `ListWindows.Exit`가 모든 창을 닫았을 때만 `App`이 `Shutdown()`을 부릅니다. `Shutdown()`은 숨은 창의 `OnClosing`도 부르므로 그 전에 `IsExiting`을 켜 둡니다.

**취소선을 직접 긋는다** (`MainWindow.xaml`의 `DoneStrike`)
기본 취소선은 글꼴 파일에 적힌 높이를 쓰는데, 그 값이 글자 위쪽인 글꼴도 있습니다. 기준선에서 글자 크기에 비례해 올린 위치에 그어 글꼴이 바뀌어도 가운데를 지나게 했습니다.

**할 일에는 색 값이 아니라 색의 이름을 저장한다** (`ViewModels/ColorList.cs`)
`data.json`의 할 일에는 `red`처럼 이름을 적고, 실제 값은 `colors` 목록에 한 번만 적습니다. 그래서 색을 고치면 할 일을 하나씩 바꾸지 않아도 모두 따라 바뀝니다. 추가한 색의 이름은 처음 만들 때의 값(`#5DAFA0`)이고, 나중에 색을 고쳐도 이름은 그대로입니다. 색을 건드린 적이 없으면 `colors`는 `null`이고 `Theme.xaml`의 `DefaultColors`를 씁니다. 색 목록은 모든 창이 함께 쓰고, 읽히는 글자색은 창의 바탕마다 다르므로 창마다 `ColorPalette`가 따로 계산합니다.

**색의 글자는 읽힐 만큼만 밝기를 바꾼다** (`Services/ColorMath.cs`)
띠는 고른 색 그대로 쓰고, 글자는 바탕과의 명도 대비가 4.5:1이 될 때까지 밝기만 바꿉니다. 밝은 테마에서는 낮추고 다크에서는 높입니다. 테마를 바꾸면 `ColorPalette.UseSurface`가 새 바탕에 맞춰 다시 계산합니다. RGB 숫자를 그냥 바꾸는 대신 사람이 느끼는 밝기에 맞춘 OKLab에서 바꿔 색의 느낌이 덜 변합니다.

**꾹 누르기는 마우스를 잡아 두고 시간을 잰다** (`MainWindow.BeginHold`)
WPF에는 "길게 누름" 이벤트가 없습니다. 줄을 누르면 타이머를 켜고, 0.5초 안에 떼거나 움직이면 끕니다. 마우스를 잡아 두면(`Mouse.Capture`) 창 밖에서 떼어도 알 수 있고, 떼기, 움직이기, 다른 앱으로 넘어가기가 모두 `LostMouseCapture` 한곳으로 모입니다. 두 번 눌러 고치기는 첫 번째 누름이 0.5초 안에 끝나므로 서로 겹치지 않습니다.

- `StaysOpen="False"`인 `Popup`은 바깥에서 마우스를 떼는 것도 바깥을 누른 것으로 보고 닫힙니다. 아직 누르고 있을 때 열리므로, 뗄 때까지만 `StaysOpen`을 켜 둡니다.

**정하는 동안에는 할 일을 바꾸지 않는다** (`ViewModels/DueEditorViewModel.cs`)
창에서 고르는 값은 `DueEditorViewModel`에만 있고, 저장을 누르면 `Due` 하나를 새로 만들어 할 일에 넣습니다. 취소는 그냥 닫으면 됩니다. `Due`는 바꿀 수 없는 `record`라서 반쯤 바뀐 상태가 저장되지 않습니다.

**반복은 완료한 날을 적어 두었다가 푼다** (`DueDates.ComesBack`, `App.RenewDaily`)
자정에 앱이 켜져 있다는 보장이 없습니다. 그래서 완료한 날(`doneOn`)을 저장하고, 켤 때와 날짜가 바뀔 때 "그 뒤로 반복하는 날이 있었는지"를 셉니다. 며칠 만에 켜도 결과가 같습니다.

**창을 비치게 할 때는 화면 전체를 한 번에 비치게 한다** (`MainWindow.xaml`의 `Fade`)
`Opacity`를 부모 하나에 걸면 WPF가 안의 것을 모두 그린 다음 한 장의 그림처럼 비치게 합니다. 배경, 할 일, 글자에 하나씩 걸면 겹친 곳만 덜 비쳐 얼룩져 보입니다. `Opacity`는 자식에게 곱해지기만 하므로 안의 일부만 다시 또렷하게 할 수는 없습니다. 그래서 항상 보여야 하는 "X를 누르면 어떻게 할까요?"와, 옅어지면 마우스를 못 받는 크기 조절용 테두리는 `Fade` 밖에 두었습니다. 슬라이더를 끄는 동안에는 값이 쉴 새 없이 바뀌므로, 창은 바로 바꾸고 파일에는 멈춘 뒤 0.4초가 지나면 한 번만 씁니다.

**모아 보기는 목록을 거르기만 한다** (`MainViewModel.VisibleItems`)
할 일은 늘 `Items`에 모두 있고, 화면은 그 위에 필터를 씌운 `ListCollectionView`를 봅니다. 그래서 저장과 되돌리기는 걸러 보는 중에도 전체를 기준으로 합니다. 화면의 줄 번호는 `Items`의 번호와 다를 수 있어서 `MainWindow`는 `ItemAt`으로 할 일을 찾습니다.

**실행 중인 exe는 덮어쓰지 않고 이름을 바꾼다** (`Services/Updater.cs`)
Windows는 실행 중인 exe를 덮어쓰거나 지우지 못하게 하지만 이름은 바꾸게 해 줍니다. 그래서 새 파일을 `Tutton.exe.tutton-new`로 받아 확인을 마친 뒤, 지금 exe를 `.tutton-old`로 바꾸고 새 파일을 그 자리에 넣습니다. 중간에 실패하면 이름을 되돌립니다. 경로와 이름이 그대로라서 자동 실행 등록도 그대로 맞습니다. `.tutton-old`는 새 앱이 켜진 뒤에 지웁니다.

**받은 파일은 SHA-256으로 확인한다** (`Updater.VerifyAsync`)
GitHub는 올라온 파일마다 SHA-256 값을 알려 줍니다. 한 바이트만 달라도 값이 달라지므로, 받은 파일로 직접 계산한 값과 비교하면 끊기거나 깨진 것을 알 수 있습니다. 주소와 값이 모두 GitHub에서 오기 때문에 GitHub 계정이 도용된 경우까지 막지는 못합니다. 그것을 막으려면 코드 서명이 필요합니다.

**다시 켜진 앱은 이전 앱을 기다린다** (`SingleInstance.TryAcquire`)
새 앱은 이전 앱이 끝나기 조금 전에 켜집니다. 그대로 두면 중복 실행으로 보고 바로 꺼지므로, `--updated`로 켜졌을 때만 이전 앱이 끝날 때까지 최대 20초 기다립니다. 입력칸에 쓰던 글자는 `data.json`의 `draft`에 잠깐 적어 두었다가 다시 채웁니다.

## 기본 색

분홍, 살구, 노랑, 초록, 하늘, 보라 여섯 색은 이 앱을 위해 직접 정했습니다. 어느 색 하나만 튀지 않도록 사람이 느끼는 밝기와 선명함(OKLCH)을 비슷하게 맞췄고, 글자색은 바탕과의 명도 대비가 4.5:1을 넘습니다. 값은 `Themes/Theme.xaml`의 `DefaultColors`에 있습니다.

## Windows에서 점검할 목록

컴파일은 Linux의 .NET 10 SDK로 했고(경고 0, 오류 0), 화면과 동작은 Windows 호환 환경인 Wine에서 확인했습니다. 실제 Windows에서는 빌드, 창 표시, 중복 실행 방지까지 확인했습니다. 아래는 Wine으로 확인할 수 없었거나 결과가 다를 수 있는 항목입니다.

- [ ] Visual Studio에서 `Tutton.sln`이 열리고 F5로 실행된다
- [ ] 한글을 조합하는 중에 Enter를 눌러도 마지막 글자가 남고 한 번만 추가된다 (예: "우유", "값", "빨래 널기")
- [ ] 할 일을 더블클릭해 한글로 고치고, 조합 중에 Enter를 누르거나 바깥을 클릭해도 마지막 글자까지 저장된다
- [ ] 제목을 클릭해 한글로 고치고 Enter를 누르면 마지막 글자까지 저장된다
- [ ] 제목을 끌면 창이 움직이고 고치기는 시작되지 않는다
- [ ] 창의 네 변과 네 모서리를 끌면 크기가 바뀌고, 다시 실행해도 그 크기로 뜬다
- [ ] 조합 중이던 글자를 지우면 안내 문구가 다시 보인다
- [ ] 창 그림자가 부드럽고 글자가 또렷하다 (배율 100%, 125%, 150%)
- [ ] 마우스로 눌렀을 때는 포커스 테두리가 없고, Tab으로 옮기면 보인다
- [ ] 완료할 때 글자색이 부드럽게 옅어진다
- [ ] 할 일을 우클릭하면 그 아래에 색 창이 뜨고, 바깥을 누르면 닫힌다
- [ ] 할 일을 꾹 누르면 줄이 차오르고 창 옆에 마감일을 정하는 창이 뜨며, 손을 떼어도 닫히지 않는다
- [ ] 그 창에서 "반복"의 시작일과 종료일을 누르면 달력이 잘리지 않고 펼쳐진다 (배율 100%, 125%, 150%)
- [ ] 시간 칸에 한글로 "오후 3시 반"을 적고 Enter를 누르면 저장된다
- [ ] 앱을 켠 채 자정이 지나면 완료한 반복 할 일의 체크가 풀린다
- [ ] 색을 만들거나 고칠 때 네모판과 색상 막대를 마우스로 끌면 색이 따라 바뀐다
- [ ] 설정의 투명도를 끌면 창이 끊김 없이 따라 비치고, 90%에서도 가장자리를 끌어 크기를 바꿀 수 있다
- [ ] 테마를 바꾸면 바로 바뀌고 다시 실행해도 유지된다
- [ ] "Windows 설정 따르기"를 켠 채 Windows의 다크 모드를 바꾸면 앱도 따라 바뀐다
- [ ] 핀을 켜면 다른 창 위에 남고, 끄면 가려진다
- [ ] 설정에서 켜지 않으면 창이 떠 있어도 작업표시줄에는 나오지 않고, "트레이로 숨기기"를 고르면 X와 Alt+F4로 숨긴 뒤 트레이 아이콘으로 다시 열린다
- [ ] 창이 둘 이상이면 트레이 아이콘을 눌렀을 때 창 목록이 나오고, 바깥을 누르면 닫힌다
- [ ] Shift를 누른 채 X를 누르면 모든 창이 숨고, 트레이 메뉴의 "모두 열기"로 다시 열린다
- [ ] "창" 버튼을 누르면 메뉴가 버튼들의 오른쪽 끝에 맞춰 뜨고, 한 번 더 누르거나 바깥을 누르면 닫힌다
- [ ] 처음으로 창을 숨기면 트레이에서 다시 열 수 있다는 알림이 한 번만 나온다
- [ ] 여러 창을 띄운 채 Windows를 껐다 켜거나 앱을 다시 켜면 떠 있던 창만 그 자리에 뜬다
- [ ] 숨긴 상태에서 앱을 다시 실행하면 기존 창이 맨 앞으로 나온다
- [ ] PC 글꼴 목록이 뜨고, 고른 글꼴이 다시 실행해도 유지된다
- [ ] 배율이 다른 모니터로 옮겼다가 다시 실행해도 같은 자리에 뜬다
- [ ] 모니터를 뺀 뒤 트레이로 열면 보이는 곳에 뜬다
- [ ] 공개된 Release로 업데이트하면 새 버전으로 다시 켜진다 (실제 GitHub에서는 새 버전 찾기와 내려받아 확인하기까지 확인했다)
- [ ] 앱이 켜진 채로 Windows가 정상 종료된다
