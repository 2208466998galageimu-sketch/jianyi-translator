using Thanslator.Core;

namespace Thanslator.App;

public partial class App
{
    private bool _changingRetryDirection;

    private SelectionSnapshot HoldTranslationForRetry(SelectionSnapshot snapshot)
    {
        var retained = snapshot with { RetainedForRetry = true };
        _captureGeneration++;
        _captureCancellation?.Cancel();
        _dwellTimer?.Stop();
        _hideTimer?.Stop();
        CancelLookup();
        _hoverSnapshot = retained;
        _overlay?.HoldResultForRetry(retained);
        return retained;
    }

    private async Task RetryTranslationAsync(SelectionSnapshot snapshot, TranslationRetry action)
    {
        if (!_settings.Enabled || _changingRetryDirection || _lookupCancellation is { IsCancellationRequested: false }) return;
        var changeDirection = action == TranslationRetry.ReverseDirection;
        var retained = HoldTranslationForRetry(action == TranslationRetry.TryWord || changeDirection
            ? snapshot with { UseModelTranslation = true } : snapshot);
        if (changeDirection)
        {
            _changingRetryDirection = true;
            try
            {
                await ApplyQuickTranslationAsync(models =>
                {
                    if (!ReferenceEquals(_hoverSnapshot, retained) || _settings.LiteralMode ||
                        _settings.TranslationMode != SentenceTranslationMode.LocalMt ||
                        (_settings.SourceLang, _settings.TargetLang) != ("en", "zh-Hans"))
                        throw new ArgumentException("翻译方向已变化，请重新选择。");
                    return Task.FromResult(TranslationSelection.ChangeLanguages(_settings, models, "zh-Hans", "en"));
                });
            }
            catch (Exception error)
            {
                if (ReferenceEquals(_hoverSnapshot, retained))
                    ShowToast(error is ArgumentException ? error.Message : "切换失败，请在翻译设置中检查语言方向。");
                return;
            }
            finally { _changingRetryDirection = false; }
        }
        if (_settings.Enabled && ReferenceEquals(_hoverSnapshot, retained))
            await LookupAndShowAsync(retained, ++_lookupGeneration);
    }

    private async Task<bool> CanUseReverseTranslationAsync(CancellationToken token)
    {
        if (_localMt is not { IsConfigured: true } || _moreSettingsRepository is null) return false;
        var models = await TranslationSelection.LoadModelsAsync(_moreSettingsRepository, _settings, token);
        var active = models.FirstOrDefault(model => TranslationSelection.IsCurrent(model, _settings));
        return active is not null && TranslationSelection.OfflineLanguages(active).Contains(("zh-Hans", "en"));
    }
}
