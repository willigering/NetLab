using NetLab.Engine;
using Xunit;

namespace NetLab.Tests;

public class AufgabenfolgeTests
{
    static Szenario S(string id) => new(id, id, "", "", () => new Projekt(), _ => null);

    [Fact]
    public void NimmtDieNaechsteOffeneNachDerAktuellen()
    {
        var alle = new[] { S("a"), S("b"), S("c") };
        Assert.Equal("c", Aufgabenfolge.NaechsteOffene(alle, "a", id => id == "b")!.Id);
    }

    [Fact]
    public void GehtAmEndeVonVornWeiter()
    {
        var alle = new[] { S("a"), S("b"), S("c") };
        Assert.Equal("a", Aufgabenfolge.NaechsteOffene(alle, "c", id => id != "a")!.Id);
    }

    [Fact]
    public void LeerWennAllesGeloestIst()
    {
        var alle = new[] { S("a"), S("b") };
        Assert.Null(Aufgabenfolge.NaechsteOffene(alle, "a", _ => true));
    }

    [Fact]
    public void DieAktuelleAufgabeSelbstWirdNichtVorgeschlagen()
    {
        var alle = new[] { S("a"), S("b") };
        Assert.Equal("b", Aufgabenfolge.NaechsteOffene(alle, "a", _ => false)!.Id);
        Assert.Null(Aufgabenfolge.NaechsteOffene(new[] { S("a") }, "a", _ => false));
    }
}
