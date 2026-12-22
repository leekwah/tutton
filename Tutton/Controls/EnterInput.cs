using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Tutton.Controls;

/// <summary>
/// TextBox에서 Enter를 눌렀을 때 할 일을 실행하되, 한글을 조합하는 중이면 마지막 글자가 확정된 뒤에 실행한다.
/// 조합 중에 누른 Enter는 입력기가 먼저 받아 Key.ImeProcessed로 온다. 이때는 표시만 해 둔다.
/// 입력기에 따라 확정 뒤에 진짜 Enter가 한 번 더 올 수 있다. 그래서 submit은 두 번 불려도 괜찮아야 한다.
/// </summary>
public sealed class EnterInput
{
    private readonly TextBox _box;
    private readonly Action _submit;
    private bool _submitAfterComposition;

    public EnterInput(TextBox box, Action submit)
    {
        _box = box;
        _submit = submit;
        box.PreviewKeyDown += OnPreviewKeyDown;
        // TextBox가 이 이벤트들을 Handled로 만들기 때문에 handledEventsToo로 받아야 한다.
        box.AddHandler(TextCompositionManager.PreviewTextInputStartEvent, new TextCompositionEventHandler(OnComposing), true);
        box.AddHandler(TextCompositionManager.PreviewTextInputUpdateEvent, new TextCompositionEventHandler(OnComposing), true);
        box.AddHandler(TextCompositionManager.TextInputEvent, new TextCompositionEventHandler(OnComposed), true);
    }

    public bool IsComposing { get; private set; }

    /// <summary>조합 중인 글자가 생기거나 없어졌을 때.</summary>
    public event Action? CompositionChanged;

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.ImeProcessed)
        {
            _submitAfterComposition = e.ImeProcessedKey == Key.Enter;
            return;
        }

        _submitAfterComposition = false;
        if (e.Key != Key.Enter)
            return;
        e.Handled = true;
        if (IsComposing)
        {
            _submitAfterComposition = true;
            SubmitWhenIdle();
        }
        else
        {
            _submit();
        }
    }

    private void OnComposing(object sender, TextCompositionEventArgs e)
    {
        IsComposing = e.TextComposition.CompositionText.Length > 0;
        CompositionChanged?.Invoke();
    }

    private void OnComposed(object sender, TextCompositionEventArgs e)
    {
        IsComposing = false;
        if (_submitAfterComposition)
            SubmitWhenIdle();
    }

    /// <summary>지금 처리 중인 입력이 TextBox에 모두 반영된 다음에 실행한다.</summary>
    private void SubmitWhenIdle() => _box.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
    {
        if (!_submitAfterComposition)
            return;
        _submitAfterComposition = false;
        _submit();
    });
}
