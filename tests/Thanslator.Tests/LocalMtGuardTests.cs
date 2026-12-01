using Thanslator.Translation;

namespace Thanslator.Tests;

public sealed class LocalMtGuardTests
{
    [Theory]
    [InlineData("请打开设置。", "zh-Hans")]
    [InlineData("请通过 API https://example.test/docs 访问设置。", "zh-Hans")]
    [InlineData("Restart the app after installing the update.", "en")]
    [InlineData("Please open the settings and change the language.", "en")]
    [InlineData("Ouvrez les paramètres pour modifier la langue.", "fr")]
    [InlineData("Öffnen Sie die Einstellungen, um die Sprache zu ändern.", "de")]
    [InlineData("Abre la configuración para cambiar el idioma.", "es")]
    [InlineData("Откройте настройки, чтобы изменить язык приложения.", "ru")]
    [InlineData("模型 model", null)]
    [InlineData("漢字とかな", "ja")]
    [InlineData("설정 열기", "ko")]
    [InlineData("2026 https://example.test/docs", null)]
    public void OfflineDetection_UsesVisibleTextOnly(string text, string? expected)
    {
        Assert.Equal(expected, OfflineLanguageDetection.Detect(text));
    }

    [Fact]
    public void OfflineDetection_RequiresAnEnabledRouteAndHonorsExclusions()
    {
        var choices = OfflineLanguageDetection.SourceChoices(
            [("en", "zh-Hans"), ("zh-Hans", "en"), ("ja", "zh-Hans"), ("fr", "en")], "en", "zh-Hans");
        Assert.Contains("ja", choices);
        Assert.DoesNotContain("fr", choices);
        Assert.Equal(("ja", "zh-Hans"), OfflineLanguageDetection.Resolve("ja", null, "en", "zh-Hans", choices, []));
        Assert.Equal(("zh-Hans", "en"), OfflineLanguageDetection.Resolve("zh-Hans", null, "en", "zh-Hans", choices, []));
        Assert.Null(OfflineLanguageDetection.Resolve("fr", null, "en", "zh-Hans", choices, []));
        Assert.Null(OfflineLanguageDetection.Resolve("ja", null, "en", "zh-Hans", choices, ["ja"]));
        Assert.Equal(("ja", "zh-Hans"), OfflineLanguageDetection.Resolve(null, "ja", "en", "zh-Hans", choices, ["ja"]));
    }

    [Fact]
    public void ValidateOutput_DoesNotLetSourceMarkerHideAnotherArtifact()
    {
        Assert.Null(LocalMtGuard.ValidateOutput("Read T1 now.", "现在读取 T1。"));
        Assert.NotNull(LocalMtGuard.ValidateOutput("Read T1 now.", "现在读取 T2。"));
    }

    [Theory]
    [InlineData("结果 >>cmn_Hans<< >>cmn_Hans<<")]
    [InlineData("访问 ⟦0 并读取文档")]
    [InlineData("我使用 T0 和 T1")]
    [InlineData("这是错误。这是错误。这是错误。这是错误。")]
    public void ValidateOutput_RejectsModelArtifacts(string output)
    {
        Assert.NotNull(LocalMtGuard.ValidateOutput("Read the documentation.", output));
    }
    [Theory]
    [InlineData("This is a sentence.")]
    [InlineData("Hello, world!")]
    [InlineData("Use GitHub and Docker.")]
    public void ValidateInput_AllowsEnglish(string text)
    {
        Assert.True(LocalMtGuard.ValidateInput(text).Allowed);
    }

    [Theory]
    [InlineData("这是中文句子。")]
    [InlineData("こんにちは世界")]
    [InlineData("안녕하세요 세계")]
    public void ValidateInput_BlocksCjkText(string text)
    {
        var result = LocalMtGuard.ValidateInput(text);

        Assert.False(result.Allowed);
        Assert.Contains("英→中", result.Message);
        Assert.True(result.NeedsLanguageChange);
    }

    [Theory]
    [InlineData("这是中文句子。", "en", true)]
    [InlineData("漢字とかな", "en", false)]
    [InlineData("한국어 안내", "en", false)]
    [InlineData("这是中文句子。", "auto", false)]
    public void ValidateInput_ReverseDirectionIsOnlyOfferedForLikelyChinese(string text, string source, bool expected)
    {
        var validation = LocalMtGuard.ValidateInput(text, source, "zh-Hans");
        Assert.False(validation.Allowed);
        Assert.Equal(expected, validation.CanReverseChineseEnglish);
    }

    [Fact]
    public void ValidateInput_BlocksSymbolsOnly()
    {
        Assert.False(LocalMtGuard.ValidateInput("... !!! ???").Allowed);
    }

    [Fact]
    public void ValidateInput_BlocksEmpty()
    {
        Assert.False(LocalMtGuard.ValidateInput("   ").Allowed);
    }

    [Fact]
    public void ValidateOutput_AcceptsNormalChinese()
    {
        Assert.Null(LocalMtGuard.ValidateOutput("This is a sentence.", "这是一个句子。"));
    }

    [Fact]
    public void ValidateOutput_RejectsEmptyAndGarbage()
    {
        Assert.NotNull(LocalMtGuard.ValidateOutput("Hello world.", ""));
        Assert.NotNull(LocalMtGuard.ValidateOutput("Hello world.", "�"));
        Assert.NotNull(LocalMtGuard.ValidateOutput("Hello world.", "!!!"));
    }

    [Fact]
    public void ValidateOutput_RejectsUnchangedSentence()
    {
        Assert.NotNull(LocalMtGuard.ValidateOutput("Hello world.", "Hello world."));
    }
}
