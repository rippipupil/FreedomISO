using System;
using System.Linq;
using FreedomISO.Core;
using Xunit;

public class ProfileTests
{
    [Fact]
    public void Profiles_only_choose_safe_tweaks_that_exist()
    {
        foreach (var profile in Profile.All)
        {
            Assert.Equal(profile.Tweaks.Count, profile.Tweaks.Distinct().Count());
            Assert.All(profile.Tweaks, id => Assert.Equal(Level.Safe, TweakCatalog.All.Single(t => t.Id == id).Level));
        }
        Assert.Equal(Profile.All.Count, Profile.All.Select(p => string.Join(",", p.Tweaks.OrderBy(t => t))).Distinct().Count());
    }

    [Theory]
    [InlineData("Portátil", "pantalla")] // gasta batería
    [InlineData("Trabajo", "navegadores")] // corta los avisos del correo web
    [InlineData("Trabajo", "grabacion")]
    public void Profiles_leave_out_what_would_get_in_the_way(string profile, string tweak) =>
        Assert.DoesNotContain(tweak, Profile.All.Single(p => p.Name == profile).Tweaks);
}

public class ComparisonTests
{
    static readonly DateTime Since = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
    static string Boot(int day, int milliseconds) => $"DATO\tarranque\t{new DateTime(2026, 12, day, 8, 0, 0, DateTimeKind.Utc).ToFileTimeUtc()}~{milliseconds}";
    static string[] Lines(params string[] facts) => Comparison.Lines("5,8 GB y 210 procesos", "4,6 GB y 208 procesos", Since, facts).Select(l => l.Text).ToArray();

    [Fact]
    public void One_slow_boot_does_not_spoil_the_comparison()
    {
        var lines = Lines(Boot(1, 48000), Boot(2, 300000), Boot(3, 50000), Boot(11, 31000), Boot(12, 32000), Boot(13, 95000), "DATO\tram\t1~2~3~4");
        Assert.Equal("Antes: 50 s. Ahora: 32 s. 18 s menos (3 arranques de antes y 3 de ahora)", lines[0]);
        Assert.Equal("Antes: 5,8 GB. Ahora: 4,6 GB. 1,2 GB menos", lines[1]);
        Assert.Equal("Antes: 210. Ahora: 208. Casi igual", lines[2]);
    }

    [Fact]
    public void Getting_worse_is_said_too() => Assert.Contains("10 s más (1 arranque de antes y 1 de ahora)", Lines(Boot(1, 30000), Boot(11, 40000))[0]);

    [Fact]
    public void Only_the_last_five_of_each_side_count() =>
        Assert.StartsWith("Antes: 20 s. Ahora: 10 s", Lines(Enumerable.Range(1, 9).Select(d => Boot(d, d <= 4 ? 90000 : 20000)).Concat(Enumerable.Range(11, 9).Select(d => Boot(d, d <= 14 ? 90000 : 10000))).ToArray())[0]);

    [Fact]
    public void Missing_data_is_explained_instead_of_invented()
    {
        Assert.StartsWith("Windows no tiene apuntado", Lines()[0]);
        Assert.StartsWith("Windows no tiene apuntado", Lines("DATO\tarranque\t~", "DATO\tarranque\t123~", "DATO\tarranque\tx~y")[0]);
        Assert.StartsWith("Todavía no", Lines(Boot(1, 30000))[0]);
        Assert.StartsWith("Ahora: 30 s. No hay", Lines(Boot(11, 30000))[0]);
        Assert.Single(Comparison.Lines("algo raro", "4,6 GB y 208 procesos", Since, new string[0]));
    }

    [Fact]
    public void Understands_what_the_app_shows_with_the_total() =>
        Assert.Equal(3, Comparison.Lines("5,8 GB y 210 procesos", "4,6 de 15,7 GB y 208 procesos", Since, new string[0]).Count);
}
