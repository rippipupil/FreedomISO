using System;
using System.Linq;
using FreedomISO.Core;
using Xunit;

public class ReleaseTests
{
    static readonly string Hash = new('a', 64);

    [Fact]
    public void Reads_version_hash_and_news()
    {
        var release = Release.Read($"\uFEFF0.8.0\r\n{Hash.ToUpper()}\r\nPerfiles nuevos\r\n\r\nArreglo del ratón\r\n")!;
        Assert.Equal(new Version(0, 8, 0), release.Version);
        Assert.Equal(Hash, release.Sha256);
        Assert.Equal(new[] { "Perfiles nuevos", "Arreglo del ratón" }, release.News);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0.8.0")]
    [InlineData("<html>\n<body>Entra en el Wi-Fi del hotel")]
    [InlineData("0.8.0\nno es un sha")]
    [InlineData("99999.0.0\naaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Anything_odd_is_not_a_release(string text) => Assert.Null(Release.Read(text));

    [Theory]
    [InlineData("0.7.0", false)]
    [InlineData("0.6.9", false)]
    [InlineData("0.7.1", true)]
    [InlineData("0.10.0", true)] // no es menor que la 0.7 aunque lo parezca
    [InlineData("1.0.0", true)]
    public void Only_goes_forward(string version, bool newer) => Assert.Equal(newer, Release.Read(version + "\n" + Hash)!.IsNewerThan(new Version(0, 7, 0, 0)));

    [Theory]
    [InlineData(@"C:\Users\Ana\AppData\Local\Temp\1a2b_FreedomISO.zip.1a2\FreedomISO.exe", true)]
    [InlineData(@"C:\Users\Ana\Desktop\FreedomISO.exe", false)]
    public void Knows_when_it_runs_from_inside_the_zip(string exe, bool temporary) => Assert.Equal(temporary, Release.IsTemporary(exe));
}
