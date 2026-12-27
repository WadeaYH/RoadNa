using RoadNa.Web.Services.Auth;

namespace RoadNa.Tests.Services;

/// <summary>The rules for a full name. js/account/name-rules.js has the same ones; .verification/tools/part31-names.mjs compares the two in a browser.</summary>
public class NameRulesTests
{
    [Theory]
    [InlineData("Lina Haddad")]
    [InlineData("Ahmad Al-Zoubi")]
    [InlineData("Sean O'Neil")]
    [InlineData("Sean O’Neil")]
    [InlineData("José Muñoz Peña")]
    [InlineData("محمد العمري")]
    [InlineData("مُحَمَّد بن عبد الله آل خليفة")]
    [InlineData("Abd Al Rahman Bani Yaseen")]
    [InlineData("Abd Al Rahman Mohammad Ahmad Khaled Bani Yaseen")]
    [InlineData("عبد الرحمن محمد أحمد خالد بني ياسين")]
    [InlineData("Mohammad A Khaled")]
    [InlineData("Ali Ng")]
    [InlineData("Bin Li")]
    [InlineData("  Lina   Haddad ")]
    public void Real_names_pass(string name) => Assert.Null(NameRules.Problem(NameRules.Tidy(name)));

    [Theory]
    [InlineData("")]
    [InlineData("Lina")]
    [InlineData("L H")]
    [InlineData("Lina 2")]
    [InlineData("محمد ٣")]
    [InlineData("Lina <b>Haddad</b>")]
    [InlineData("Lina Haddad.")]
    [InlineData("Liiina Haddad")]
    [InlineData("ممم ننن")]
    [InlineData("Lina -Haddad")]
    [InlineData("Lina Haddad 😀")]
    [InlineData("Иван Петров")]
    [InlineData("One Two Three Four Five Six")]
    public void What_cannot_be_a_full_name_does_not(string name) => Assert.NotNull(NameRules.Problem(NameRules.Tidy(name)));

    [Fact]
    public void A_name_is_tidied_and_very_long_text_is_refused()
    {
        Assert.Equal("Sean O'Neil", NameRules.Tidy(" Sean \u200f  O’Neil\n"));
        Assert.Equal("محمد العمري", NameRules.Tidy("محمـــد العمري"));
        Assert.NotNull(NameRules.Problem($"Lina {string.Concat(Enumerable.Repeat("ab", 60))}"));
    }

    [Theory]
    [InlineData("fake")]
    [InlineData("wrong")]
    public void The_words_are_kind(string word)
    {
        foreach (var name in new[] { "", "Lina", "Lina 2", "Liiina Haddad", "One Two Three Four Five Six" })
            Assert.DoesNotContain(word, NameRules.Problem(name)!, StringComparison.OrdinalIgnoreCase);
    }
}
