using EldenBingoCommon;
using Xunit;

namespace EldenBingo.Tests;

public class LocalizationRuntimeTests
{
    [Fact]
    public void LanguageSwitchChangesDisplayedTextWithoutChangingCanonicalStatus()
    {
        string previous = LocalizationManager.CurrentLanguage;
        try
        {
            LocalizationManager.CurrentLanguage = "en";
            Assert.Equal("Hosting port:", LocalizationManager.GetString("Hosting port:"));
            Assert.Equal("Running", Match.MatchStatusToString(MatchStatus.Running, false, out _, localized: true));

            LocalizationManager.CurrentLanguage = "pt-BR";
            Assert.Equal("Porta de hospedagem:", LocalizationManager.GetString("Hosting port:"));
            Assert.Equal("Em andamento", Match.MatchStatusToString(MatchStatus.Running, false, out _, localized: true));
            Assert.Equal("Running", Match.MatchStatusToString(MatchStatus.Running, false, out _));
            Assert.Equal("Cavaleiro Pesado", LocalizationManager.GetEldenRingClassName(EldenRingClasses.HeavyKnight));

            LocalizationManager.CurrentLanguage = "en";
            Assert.Equal("Hosting port:", LocalizationManager.GetString("Hosting port:"));
        }
        finally
        {
            LocalizationManager.CurrentLanguage = previous;
        }
    }
}
