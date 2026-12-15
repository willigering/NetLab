using System.Text.RegularExpressions;
using Xunit;

namespace NetLab.Tests;

/// <summary>
/// NetLab vergleicht Produkt.Version mit dem neuesten Release. Steht dort etwas anderes als in den Projektdateien,
/// hält sich die installierte App für älter und bietet dasselbe Update immer wieder an.
/// </summary>
public class VersionsEinheitTests
{
    static string Wurzel()
    {
        var ordner = new DirectoryInfo(AppContext.BaseDirectory);
        while (ordner != null && !Directory.Exists(Path.Combine(ordner.FullName, "src", "NetLab.App")))
            ordner = ordner.Parent;
        Assert.NotNull(ordner);
        return ordner!.FullName;
    }

    static string Lies(string relativ) => File.ReadAllText(Path.Combine(Wurzel(), relativ));

    static string ProduktVersion()
    {
        var treffer = Regex.Match(Lies("src/NetLab.App/Produkt.cs"), "Version = \"([^\"]+)\"");
        Assert.True(treffer.Success);
        return treffer.Groups[1].Value;
    }

    [Theory]
    [InlineData("src/NetLab.App/NetLab.App.csproj")]
    [InlineData("src/NetLab.Engine/NetLab.Engine.csproj")]
    public void ProjektVersionEntsprichtProduktVersion(string projekt)
    {
        var treffer = Regex.Match(Lies(projekt), "<Version>([^<]+)</Version>");
        Assert.True(treffer.Success);
        Assert.Equal(ProduktVersion(), treffer.Groups[1].Value.Trim());
    }

    [Fact]
    public void VersionshinweiseBeginnenMitDerAktuellenVersion() =>
        Assert.StartsWith("NetLab " + ProduktVersion(), Lies("Versionshinweise.txt"));
}
