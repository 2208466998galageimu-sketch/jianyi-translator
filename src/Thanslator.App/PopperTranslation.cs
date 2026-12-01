using System.Windows;
using Thanslator.Core;

namespace Thanslator.App;

public partial class PopperWindow
{
    internal void UpdateKnowledgeComboVisibility()
    {
        KnowledgeComboPicker.Visibility = !_settings.LiteralMode && _settings.TranslationMode != SentenceTranslationMode.LocalMt
            ? Visibility.Visible : Visibility.Collapsed;
    }
}
