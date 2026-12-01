using System.Windows;
using System.Windows.Controls;
using Thanslator.Core;

namespace Thanslator.App;

public partial class OverlayWindow
{
    private const int MaxInputLength = 8000;

    public event Action? InputEdited;
    public event Action<string>? InputSubmitted;

    public void OpenInput(SelectionSnapshot snapshot)
    {
        if (!IsInputVisible)
        {
            ShowCore("输入翻译", "", "", "", SurfaceMode.Panel, snapshot);
            ClearInputResult();
        }
        Activate();
        InputText.Focus();
    }

    public void ClearInputResult()
    {
        ResetAdjustment();
        DetailsText.Text = "";
        ResultDetailsText.Text = "";
        KnowledgeDetails.Visibility = Visibility.Collapsed;
        ResultActions.Visibility = Visibility.Collapsed;
        ResultDetails.Visibility = Visibility.Collapsed;
        ModelSettingsButton.Visibility = Visibility.Collapsed;
        BadgeText.Text = "输入翻译";
        HintText.Text = InputText.Text.Length > MaxInputLength ? "原文最多 8000 字符，请缩短后重试。" : "";
    }

    private void InputText_Changed(object sender, TextChangedEventArgs e)
    {
        if (InputTranslateButton is null) return;
        InputTranslateButton.IsEnabled = !string.IsNullOrWhiteSpace(InputText.Text) && InputText.Text.Length <= MaxInputLength;
        if (!IsInputVisible) return;
        InputEdited?.Invoke();
        ClearInputResult();
    }

    private void InputTranslate_Click(object sender, RoutedEventArgs e)
    {
        if (IsInputVisible && InputTranslateButton.IsEnabled)
            InputSubmitted?.Invoke(InputText.Text.Trim());
    }
}
