using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FreedomISO.Core;
using Microsoft.Win32;
using Xunit;

public class CommandLineTests
{
    static CommandLine? Parse(string? raw, params string[] files) => CommandLine.Parse(raw, f => files.Contains(f));

    [Theory]
    [InlineData(@"""C:\Program Files\A B\un.exe"" /S _x", @"C:\Program Files\A B\un.exe", "/S _x")]
    [InlineData(@"""C:\A\un.exe""", @"C:\A\un.exe", "")]
    [InlineData(@"C:\Program Files\A B\un.exe /S", @"C:\Program Files\A B\un.exe", "/S")]
    [InlineData(@"C:\A\un.exe", @"C:\A\un.exe", "")]
    [InlineData(@"rundll32.exe C:\x\y.dll,Quitar", "rundll32.exe", @"C:\x\y.dll,Quitar")]
    public void Splits_file_and_arguments(string raw, string file, string arguments)
    {
        var c = Parse(raw)!;
        Assert.Equal((file, arguments), (c.File, c.Arguments));
    }

    [Fact]
    public void Unquoted_path_prefers_the_file_that_exists()
    {
        var c = Parse(@"C:\My.exe Tools\un.exe /S", @"C:\My.exe Tools\un.exe")!;
        Assert.Equal((@"C:\My.exe Tools\un.exe", "/S"), (c.File, c.Arguments));
    }

    [Theory]
    [InlineData("MsiExec.exe /I{AC76BA86-7AD7-1033-7B44-AC0F074E4100}")]
    [InlineData(@"""C:\Windows\System32\msiexec.exe"" /X{AC76BA86-7AD7-1033-7B44-AC0F074E4100}")]
    public void Msi_always_uninstalls_never_repairs(string raw) =>
        Assert.Equal("/x {AC76BA86-7AD7-1033-7B44-AC0F074E4100} /passive /norestart", Parse(raw)!.Arguments);

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("\"")]
    [InlineData("nada útil")]
    public void Unusable_text_gives_nothing(string? raw) => Assert.Null(Parse(raw));
}

public class DesktopEntryTests
{
    static AppItem? Read(params (string, object)[] extra)
    {
        var values = new Dictionary<string, object?> { ["DisplayName"] = "Prueba", ["UninstallString"] = @"C:\p\un.exe" };
        foreach (var (k, v) in extra) values[k] = v;
        return DesktopEntry.Read("id", "Prueba", values, _ => false);
    }

    [Fact]
    public void Reads_a_normal_program()
    {
        var app = Read(("EstimatedSize", 2048), ("Publisher", "ACME"), ("DisplayIcon", @"C:\p\a.exe,0"))!;
        Assert.Equal(("Prueba", "ACME", 2048L * 1024, @"C:\p\a.exe,0"), (app.Name, app.Publisher, app.SizeBytes, app.Icon));
    }

    [Theory]
    [InlineData("SystemComponent", 1)]
    [InlineData("NoRemove", 1)]
    [InlineData("ParentKeyName", "Office")]
    [InlineData("ReleaseType", "Security Update")]
    [InlineData("DisplayName", "")]
    [InlineData("UninstallString", "")]
    [InlineData("DisplayName", "Microsoft Edge WebView2 Runtime")]
    public void Hides_what_must_not_be_removed(string key, object value) => Assert.Null(Read((key, value)));

    [Fact]
    public void Uses_the_quiet_uninstaller_when_there_is_one()
    {
        Assert.Null(Read()!.QuietUninstaller);
        Assert.Equal("/S", Read(("QuietUninstallString", @"""C:\p\un.exe"" /S"))!.QuietUninstaller!.Arguments);
        var copilot = Read(("UninstallString", @"""C:\Program Files (x86)\Microsoft\Copilot\Application\1.2\Installer\setup.exe"" --uninstall --system-level"))!;
        Assert.Equal("--uninstall --system-level --force-uninstall", copilot.QuietUninstaller!.Arguments);
        Assert.Equal("--uninstall --system-level", copilot.Uninstaller!.Arguments);
    }

    [Fact]
    public void Msi_is_quiet_first()
    {
        const string code = "{AC76BA86-7AD7-1033-7B44-AC0F074E4100}";
        var app = DesktopEntry.Read("id", code, new Dictionary<string, object?> { ["DisplayName"] = "M", ["WindowsInstaller"] = 1 }, _ => false)!;
        Assert.Equal(($"/x {code} /qn /norestart", $"/x {code} /passive /norestart"), (app.QuietUninstaller!.Arguments, app.Uninstaller!.Arguments));
    }

    [Fact]
    public void Same_program_in_both_registries_appears_once() =>
        Assert.Single(DesktopEntry.Deduplicate(new[] { Read()!, Read()! }));

    [Theory]
    [InlineData(@"C:\a,b\x.exe,-101", @"C:\a,b\x.exe", -101)]
    [InlineData(@"""C:\x.exe"",2", @"C:\x.exe", 2)]
    [InlineData(@"C:\x.ico", @"C:\x.ico", 0)]
    public void Splits_icon(string raw, string file, int index) => Assert.Equal((file, index), DesktopEntry.SplitIcon(raw));

    [Fact]
    public void Packs_product_code_like_windows_installer() =>
        Assert.Equal("68AB67CA7DA73301B744CAF070E41400", DesktopEntry.PackProductCode("{AC76BA86-7AD7-1033-7B44-AC0F074E4100}"));
}

public class CatalogTests
{
    [Theory]
    [InlineData("Microsoft.WindowsStore")]
    [InlineData("Microsoft.DesktopAppInstaller")]
    [InlineData("Microsoft.SecHealthUI")]
    [InlineData("Microsoft.MicrosoftEdge.Stable")]
    [InlineData("Microsoft.LanguageExperiencePackes-ES")]
    public void Essential_packages_are_protected(string p) => Assert.True(Catalog.IsProtectedStore(p));

    [Theory]
    [InlineData("Microsoft.BingNews", Verdict.Expendable)]
    [InlineData("king.com.CandyCrushSaga", Verdict.Expendable)]
    [InlineData("Microsoft.XboxIdentityProvider", Verdict.Careful)]
    [InlineData("NVIDIACorp.NVIDIAControlPanel", Verdict.Careful)]
    [InlineData("Alguien.OtraApp", Verdict.None)]
    public void Store_verdicts(string p, Verdict v)
    {
        Assert.False(Catalog.IsProtectedStore(p));
        Assert.Equal(v, Catalog.ForStore(p).Verdict);
    }

    [Theory]
    [InlineData("McAfee LiveSafe", Verdict.Expendable)]
    [InlineData("Driver Booster 11", Verdict.Expendable)]
    [InlineData("Copilot", Verdict.Expendable)]
    [InlineData("Microsoft Copilot", Verdict.Expendable)]
    [InlineData("GitHub Copilot CLI", Verdict.None)]
    [InlineData("NVIDIA Controlador de gráficos 560.94", Verdict.Careful)]
    [InlineData("Microsoft Visual C++ 2015-2022 Redistributable (x64)", Verdict.Careful)]
    [InlineData("VLC media player", Verdict.None)]
    public void Desktop_verdicts(string n, Verdict v) => Assert.Equal(v, Catalog.ForDesktop(n).Verdict);
}

public class PackageManifestTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("freedomiso").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    void Files(params string[] names)
    {
        Directory.CreateDirectory(Path.Combine(_dir, "Assets"));
        foreach (var n in names) File.WriteAllText(Path.Combine(_dir, "Assets", n), "");
    }

    PackageManifest Manifest(string attributes)
    {
        File.WriteAllText(Path.Combine(_dir, "AppxManifest.xml"), $"""
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10" xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10">
              <Applications><Application Id="App"><uap:VisualElements DisplayName="x" Square44x44Logo="Assets\Logo.png" {attributes}/></Application></Applications>
            </Package>
            """);
        return PackageManifest.Read(_dir);
    }

    [Fact]
    public void Picks_the_sharp_variant_for_dark_backgrounds_and_never_high_contrast()
    {
        Files("Logo.scale-200.png", "Logo.targetsize-16_altform-unplated.png", "Logo.targetsize-256_altform-unplated.png",
              "Logo.targetsize-96_altform-lightunplated.png", "Logo.targetsize-96_altform-unplated.png", "Logo.targetsize-96_altform-unplated_contrast-black.png", "LogoWide.scale-400.png");
        var m = Manifest("""BackgroundColor="#0078D7" """);
        Assert.Equal("Logo.targetsize-96_altform-unplated.png", Path.GetFileName(m.IconFile));
        Assert.Null(m.IconPlate);
    }

    [Fact]
    public void Plated_icon_keeps_its_background_colour()
    {
        Files("Logo.scale-200.png");
        Assert.Equal("#0078D7", Manifest("""BackgroundColor="#0078D7" """).IconPlate);
        Assert.Null(Manifest("""BackgroundColor="transparent" """).IconPlate);
    }

    [Fact]
    public void Knows_which_apps_are_visible()
    {
        Assert.True(Manifest("").HasVisibleApp);
        Assert.False(Manifest("""AppListEntry="none" """).HasVisibleApp);
        File.Delete(Path.Combine(_dir, "AppxManifest.xml"));
        Assert.False(PackageManifest.Read(_dir).HasVisibleApp);
    }
}

public class InstallFolderTests
{
    [Theory]
    [InlineData(@"C:\Program Files (x86)\Microsoft\Copilot\Application", @"C:\Program Files (x86)\Microsoft\Copilot\Application\mscopilot.exe", true)]
    [InlineData(@"""C:\Program Files\ACME\""", @"c:\program files\acme\bin\a.exe", true)]
    [InlineData(@"C:\Users\ana\AppData\Local\ACME", @"C:\Users\ana\AppData\Local\ACME\a.exe", true)]
    [InlineData(@"C:\Juegos", @"C:\Juegos\j.exe", true)]
    [InlineData(@"C:\Program Files\ACME", @"C:\Program Files\ACME Pro\a.exe", false)]
    [InlineData(@"C:\Program Files", @"C:\Program Files\Otro\a.exe", false)]
    [InlineData(@"C:\Program Files (x86)\Microsoft", @"C:\Program Files (x86)\Microsoft\Edge\msedge.exe", false)]
    [InlineData(@"C:\Windows\System32", @"C:\Windows\System32\lsass.exe", false)]
    [InlineData(@"C:\Users\ana", @"C:\Users\ana\x.exe", false)]
    [InlineData(@"C:\", @"C:\x.exe", false)]
    [InlineData(@"C:\a\..\Windows", @"C:\a\..\Windows\x.exe", false)]
    [InlineData("", @"C:\x.exe", false)]
    [InlineData(null, @"C:\x.exe", false)]
    public void Only_claims_what_is_clearly_its_own(string? folder, string exe, bool own) => Assert.Equal(own, InstallFolder.Owns(folder, exe));
}

public class StoreErrorTests
{
    [Theory]
    [InlineData(0x80073CFA, "0x80073CFA")]
    [InlineData(0x80070005, "0x80070005")]
    [InlineData(0x80073D02, "0x80073D02")]
    [InlineData(0x80073CF1, "0x80073CF1")]
    public void Always_shows_the_code(uint code, string text)
    {
        var result = StoreError.Explain(unchecked((int)code));
        Assert.Contains(text, result.Message);
        Assert.False(result.Removed);
    }
}

public class StoreScriptTests
{
    const string Family = "microsoft.windowscommunicationsapps_8wekyb3d8bbwe";

    [Theory]
    [InlineData("Microsoft.WindowsStore", "Microsoft.WindowsStore_8wekyb3d8bbwe")]
    [InlineData("a'; rm x; '", Family)]
    [InlineData("*", Family)]
    [InlineData("ok", "sin-identidad")]
    public void Refuses_protected_or_strange_names(string name, string family) =>
        Assert.Throws<ArgumentException>(() => StoreScript.Remove(name, family, "S-1-5-21-1"));

    [Fact]
    public void Scripts_survive_being_quoted()
    {
        Assert.DoesNotContain("\"", StoreScript.Remove("microsoft.windowscommunicationsapps", Family, "S-1-5-21-1"));
        Assert.DoesNotContain("\"", StoreScript.List("S-1-5-21-1"));
    }

    [Fact]
    public void Reads_what_is_left_and_the_last_error()
    {
        var (left, code, text) = StoreScript.ReadOutcome(new[] { "PASO copia de fábrica: ok", "PASO todos los usuarios (Bundle): 0x80073CFA No se puede", "QUEDAN 1" });
        Assert.Equal((1, unchecked((int)0x80073CFA), "No se puede"), (left, code, text));
        Assert.Null(StoreScript.ReadOutcome(new[] { "PASO x: ok" }).Left);
    }

    [Fact]
    public void Lists_only_what_a_person_installed_or_got_from_the_factory()
    {
        var list = StoreScript.ReadList(new[] { "APP\tA\tA_1\tA_x\tC:\\a\tStore\tFalse", "APP\tB\tB_1\tB_x\tC:\\b\tSystem\tFalse", "APP\tC\tC_1\tC_x\tC:\\c\tStore\tTrue", "ruido" });
        Assert.Equal(new[] { "A" }, list.Select(p => p.Name));
    }

    /// <summary>Deja los guiones en disco para poder ejecutarlos de verdad con un Windows de mentira (tests/script.ps1).</summary>
    [Fact]
    public void Writes_scripts_for_the_powershell_test()
    {
        if (Environment.GetEnvironmentVariable("FREEDOMISO_SCRIPTS") is not { } folder) return;
        File.WriteAllText(Path.Combine(folder, "remove.ps1"), StoreScript.Remove("microsoft.windowscommunicationsapps", Family, "S-1-5-21-1"));
        File.WriteAllText(Path.Combine(folder, "list.ps1"), StoreScript.List("S-1-5-21-1"));
    }
}

public class TweakTests
{
    const string Sid = "S-1-5-21-1";

    [Fact]
    public void Every_tweak_is_complete_and_honest()
    {
        Assert.Equal(TweakCatalog.All.Count, TweakCatalog.All.Select(t => t.Id).Distinct().Count());
        foreach (var t in TweakCatalog.All)
        {
            Assert.Contains(t.Group, TweakCatalog.Groups);
            Assert.True(t.Name.Length is > 0 and <= 40 && t.Detail.Length is > 0 and <= 95 && t.Impact.Length > 0, t.Id);
            Assert.True((t.Once ? t.Clean.Length > 0 || t.Id is TweakCatalog.TempFiles or TweakCatalog.ShaderCache or TweakCatalog.RecycleBin : t.Id == TweakCatalog.Screen || t.Registry.Length + t.Scripts.Length > 0), t.Id + " no hace nada");
            Assert.False(t.Cost.EndsWith("."), t.Id);
            if (t.Level == Level.Safe) continue;
            Assert.False(t.Recommended, t.Id + ": lo arriesgado no se recomienda");
            Assert.True(t.Cost.Length > 0, t.Id + ": hay que decir lo que cuesta");
        }
    }

    [Fact]
    public void Nothing_takes_the_background_permission_away_from_store_apps()
    {
        // Sin él, Recortes no llega a capturar. Ver TweakCatalog.QuietStoreApps.
        Assert.DoesNotContain(TweakCatalog.All, t => t.Id == TweakCatalog.QuietStoreApps);
        Assert.DoesNotContain(TweakCatalog.All.SelectMany(t => t.Registry), r => r.Name.StartsWith("LetAppsRunInBackground") || r.Name == "GlobalUserDisabled");
        Assert.All(TweakCatalog.QuietStoreAppsRegistry, r => Assert.Equal(Saved.Absent, r.FactoryText));
        Assert.Equal(Verdict.Careful, Catalog.ForStore("Microsoft.ScreenSketch").Verdict);
    }

    [Fact]
    public void Registry_settings_never_restore_to_the_tweaked_value() =>
        Assert.All(TweakCatalog.All.SelectMany(t => t.Registry), r => Assert.NotEqual(r.WantedText, r.FactoryText));

    [Fact]
    public void No_two_tweaks_fight_over_the_same_thing()
    {
        // Si dos ajustes tocaran lo mismo, deshacer uno rompería el otro.
        var values = TweakCatalog.All.SelectMany(t => t.Registry).Select(r => $"{r.User}\\{r.Key}\\{r.Name}".ToLowerInvariant()).ToList();
        Assert.Equal(values.Distinct(), values);
        var reads = TweakCatalog.All.SelectMany(t => t.Scripts).Select(s => s.Read).ToList();
        Assert.Equal(reads.Distinct(), reads);
    }

    [Fact]
    public void Shows_the_groups_in_order_and_none_is_empty() =>
        Assert.Equal(TweakCatalog.Groups, TweakCatalog.All.Select(t => t.Group).Distinct());

    [Fact]
    public void Scripts_fit_in_a_command_line_and_survive_being_quoted()
    {
        var scripts = TweakCatalog.All.SelectMany(t => t.Scripts.SelectMany((_, i) => new[] { true, false }.Select(on => TweakScript.Change(t, i, on, "\"raro' $x\"", Sid))))
            .Concat(new[] { TweakScript.ReadAll(TweakCatalog.All, Sid), TweakScript.RestorePoint, TweakScript.Facts, TweakScript.CleanDownloads }).Concat(TweakCatalog.All.Where(t => t.Clean.Length > 0).Select(TweakScript.Clean));
        foreach (var script in scripts)
        {
            Assert.DoesNotContain("\"", script);
            Assert.False(script.EndsWith("\\"));
            Assert.InRange(script.Length, 1, 32000);
        }
    }

    [Fact]
    public void Reads_states_and_results()
    {
        var states = TweakScript.ReadStates(new[] { "LEE\tdns.0\tno\t{a}~~", "ruido", "LEE\tcable.0\tna\tNo hay", "LEE\treserva.0\tsi\t" });
        Assert.Equal(("no", "{a}~~"), states["dns.0"]);
        Assert.Equal(("na", "No hay"), states["cable.0"]);
        Assert.Equal(("si", ""), states["reserva.0"]);
        Assert.Equal((true, "", "Quad9: 9 ms"), TweakScript.ReadChange(new[] { "HECHO", "NOTA\tQuad9: 9 ms" }));
        Assert.Equal((false, "roto", ""), TweakScript.ReadChange(new[] { "FALLO\troto" }));
        Assert.False(TweakScript.ReadChange(new string[0]).Done);
    }

    [Theory]
    [InlineData(0, RegistryValueKind.DWord)]
    [InlineData(-1, RegistryValueKind.DWord)]
    [InlineData(5L, RegistryValueKind.QWord)]
    [InlineData("", RegistryValueKind.String)]
    [InlineData("a:b;%x%", RegistryValueKind.ExpandString)]
    [InlineData(new byte[] { 3, 0, 255 }, RegistryValueKind.Binary)]
    [InlineData(new[] { "a", "b" }, RegistryValueKind.MultiString)]
    public void Saved_values_come_back_the_same(object value, RegistryValueKind kind) 
    {
        var back = Saved.Decode(Saved.Encode(value, kind))!.Value;
        Assert.Equal(value, back.Value);
        Assert.Equal(kind, back.Kind);
    }

    [Fact]
    public void A_missing_value_stays_missing() => Assert.Null(Saved.Decode(Saved.Encode(null, RegistryValueKind.None)));

    [Fact]
    public void Writes_scripts_for_the_powershell_test()
    {
        if (Environment.GetEnvironmentVariable("FREEDOMISO_SCRIPTS") is not { } folder) return;
        File.WriteAllText(Path.Combine(folder, "read.ps1"), TweakScript.ReadAll(TweakCatalog.All, Sid));
        foreach (var t in TweakCatalog.All)
            for (var i = 0; i < t.Scripts.Length; i++)
                foreach (var on in new[] { true, false })
                    File.WriteAllText(Path.Combine(folder, $"{t.Id}.{i}.{(on ? "si" : "no")}.ps1"), TweakScript.Change(t, i, on, "ANTES", Sid));
        foreach (var t in TweakCatalog.All.Where(t => t.Clean.Length > 0)) File.WriteAllText(Path.Combine(folder, t.Id + ".ps1"), TweakScript.Clean(t));
        File.WriteAllText(Path.Combine(folder, "datos.ps1"), TweakScript.Facts);
        File.WriteAllText(Path.Combine(folder, "piezas.ps1"), TweakScript.Parts);
        File.WriteAllText(Path.Combine(folder, "punto.ps1"), TweakScript.RestorePoint);
        File.WriteAllText(Path.Combine(folder, "descargas.ps1"), TweakScript.CleanDownloads);
    }
}

public class AdviceTests
{
    static string[] Titles(params string[] facts) => Advice.From(facts.Select(f => "DATO\t" + f.Replace(' ', '\t'))).Select(a => a.Title).ToArray();

    [Fact]
    public void A_healthy_pc_gets_no_advice() =>
        Assert.Empty(Titles("version 26300", "ram 17179869184~6000~6000~8", "ram 17179869184~6000~6000~8", "disco SSD", "cable 1000000000"));

    [Theory]
    [InlineData("version 26200", "26H2")]
    [InlineData("disco HDD", "SSD")]
    [InlineData("ram 17179869184~3200~3200~12", "segundo módulo")]
    [InlineData("cable 100000000", "cable")]
    [InlineData("nvidia 1", "NVIDIA")]
    [InlineData("cifrado FullyEncrypted~XtsAes128", "cifrado")]
    public void Each_problem_gives_one_advice(string fact, string word) => Assert.Contains(word, Assert.Single(Titles(fact)));

    [Fact]
    public void On_a_hard_disk_encryption_is_not_the_problem() => Assert.Contains("SSD", Assert.Single(Titles("disco HDD", "cifrado FullyEncrypted~XtsAes128")));

    [Fact]
    public void Slow_memory_says_both_speeds()
    {
        var advice = Assert.Single(Advice.From(new[] { "DATO\tram\t17179869184~6000~4800~8", "DATO\tram\t17179869184~6000~4800~8" }));
        Assert.Contains("Va a 4800 y admite 6000", advice.Detail);
    }

    static List<string> Details(params string[] facts) => Advice.From(facts.Select(f => "DATO\t" + f)).Select(a => a.Title + ": " + a.Detail).ToList();

    [Theory]
    [InlineData("salud\tSamsung SSD 980~Warning", "Samsung SSD 980")]
    [InlineData("grafica\tMicrosoft Basic Display Adapter~1024~display.inf", "driver de tu gráfica")]
    [InlineData("paginacion\tno", "memoria virtual")]
    [InlineData("libre\t5368709120", "Quedan 5,0 GB")]
    [InlineData("dias\t12", "12 días")]
    [InlineData("uso\tmsedge~1610612736", "Edge (1,5 GB)")]
    public void Each_thing_that_slows_the_pc_is_explained(string fact, string text) => Assert.Contains(text, Assert.Single(Details(fact)));

    [Fact]
    public void An_outdated_26H2_is_told_to_update()
    {
        Assert.Contains("al día", Assert.Single(Titles("version 26300", "revision 9711")));
        Assert.Empty(Titles("version 26300", "revision 9818"));
    }

    [Fact]
    public void A_monitor_on_the_motherboard_is_noticed_only_on_a_desktop()
    {
        const string strong = "grafica\tNVIDIA GeForce RTX 4070~0~oem7.inf", weak = "grafica\tIntel(R) UHD Graphics 770~1920~oem9.inf";
        Assert.Contains("RTX 4070", Assert.Single(Details(strong, weak)));
        Assert.Empty(Details(strong, weak, "bateria\t1"));
        Assert.Empty(Details(strong.Replace("~0~", "~2560~"), weak));
        Assert.Empty(Details(weak));
        Assert.Empty(Details("grafica\tAMD Radeon(TM) Graphics~1920~oem1.inf", "grafica\tMonitor virtual~0~oem2.inf"));
    }

    [Fact]
    public void Two_antivirus_besides_the_one_in_windows_are_too_many()
    {
        Assert.Contains("Avast y McAfee", Assert.Single(Details("antivirus\tAvast", "antivirus\tMcAfee", "antivirus\tWindows Defender")));
        Assert.Empty(Details("antivirus\tAvast", "antivirus\tAvast", "antivirus\tMicrosoft Defender Antivirus"));
    }

    [Fact]
    public void Slow_starters_need_to_repeat_and_be_removable() =>
        Assert.Contains("normal: Lento (3 s de más) y Otro (1,5 s de más).", Assert.Single(Details("lento\tOtro~1500~X", "lento\tOtro~1500~X", "lento\tLento~2000~X", "lento\tLento~4000~X",
            "lento\tUna vez~9000~X", "lento\tDe Windows~9000~Microsoft Corporation", "lento\tDe Windows~9000~Microsoft Corporation", "lento\tRápido~200~X", "lento\tRápido~200~X")));

    [Fact]
    public void Only_the_three_hungriest_programs_and_none_of_windows() =>
        Assert.Contains("ahora: Chrome (3,0 GB), Juego (2,0 GB) y Discord (1,0 GB).", Assert.Single(Details("uso\tDiscord~1073741824", "uso\tchrome~3221225472", "uso\tsvchost~9221225472", "uso\tJuego~2147483648", "uso\tslack~600000000", "uso\t_Total~99221225472")));

    [Theory]
    [InlineData("salud Disco~Healthy")]
    [InlineData("salud Disco~Unknown")]
    [InlineData("libre 107374182400")]
    [InlineData("libre")]
    [InlineData("dias 2")]
    [InlineData("grafica ~~")]
    [InlineData("lento ~~")]
    [InlineData("uso ~")]
    [InlineData("uso Discord~200000000")]
    [InlineData("version 19045")] // Windows 10
    [InlineData("version 28000")] // 26H1, solo para PC nuevos: no puede pasar a 26H2
    [InlineData("ram 17179869184~6400~6400~0")] // soldada
    [InlineData("ram ~~~")]
    [InlineData("ram 17179869184~0~0~0")]
    [InlineData("disco Unspecified")]
    [InlineData("cifrado FullyDecrypted~None")]
    [InlineData("cifrado FullyEncrypted~HardwareXtsAes256")]
    [InlineData("cifrado ~")]
    [InlineData("version")]
    public void Unknown_or_odd_facts_say_nothing(string fact) => Assert.Empty(Titles(fact));
}

public class HertzTests
{
    static ScreenMode M(int w, int h, int hz, string rest = "") => new(w, h, hz, rest);

    [Fact]
    public void Picks_the_fastest_mode_without_changing_resolution() =>
        Assert.Equal(144, Hertz.Best(M(1920, 1080, 60), new[] { M(1920, 1080, 60), M(1920, 1080, 144), M(1280, 720, 240), M(1920, 1080, 165, "entrelazado") }));

    [Fact]
    public void Fifty_nine_and_sixty_are_the_same() => Assert.Equal(59, Hertz.Best(M(1920, 1080, 59), new[] { M(1920, 1080, 59), M(1920, 1080, 60) }));

    [Fact]
    public void Leaves_virtual_screens_alone() => Assert.Equal(1, Hertz.Best(M(1920, 1080, 1), new[] { M(1920, 1080, 60) }));

    [Fact]
    public void Remembers_each_screen()
    {
        var back = Hertz.Decode(Hertz.Encode(new Dictionary<string, int> { [@"\\.\DISPLAY1"] = 60, [@"\\.\DISPLAY2"] = 75 }));
        Assert.Equal(75, back[@"\\.\DISPLAY2"]);
        Assert.Equal(2, back.Count);
        Assert.Empty(Hertz.Decode(""));
    }
}

public class StartupTests
{
    [Fact]
    public void Same_marks_as_the_task_manager()
    {
        Assert.True(StartupApproval.IsOn(null));
        Assert.True(StartupApproval.IsOn(new byte[] { 2, 0 }));
        Assert.True(StartupApproval.IsOn(new byte[] { 6, 0 }));
        Assert.False(StartupApproval.IsOn(new byte[] { 3, 0 }));
        Assert.True(StartupApproval.IsOn(StartupApproval.Write(true, DateTime.Now)));
        var off = StartupApproval.Write(false, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.False(StartupApproval.IsOn(off));
        Assert.Equal(12, off.Length);
        Assert.Equal(new DateTime(2026, 1, 1), DateTime.FromFileTimeUtc(BitConverter.ToInt64(off, 4)));
    }

    [Theory]
    [InlineData("OneDrive", Verdict.Expendable)]
    [InlineData("SecurityHealth", Verdict.Careful)]
    [InlineData("RtkAudUService", Verdict.Careful)]
    [InlineData("MiPrograma", Verdict.None)]
    public void Judges(string name, Verdict verdict) => Assert.Equal(verdict, StartupApproval.Judge(name).Verdict);
}

public class BackgroundTests
{
    static bool Offer(string name, string company, string file = @"C:\Program Files\X\x.exe") => BackgroundRules.Offer(name, name, file, company, @"C:\Windows");

    [Theory]
    [InlineData("AdobeARMservice", "Adobe Inc.", true)]
    [InlineData("Preset Manager", "Placer Ltd", true)] // lleva "eset" y "acer" dentro
    [InlineData("ekrn", "ESET", false)]
    [InlineData("vgc", "Riot Vanguard", false)]
    [InlineData("EasyAntiCheat_EOS", "Epic Games", false)]
    [InlineData("OneDrive Updater Service", "Microsoft Corporation", false)]
    [InlineData("nvtelemetrycontainer", "NVIDIA Corporation", false)] // lo lleva un ajuste
    public void Offers_only_what_is_safe_to_touch(string name, string company, bool offered) => Assert.Equal(offered, Offer(name, company));

    [Fact]
    public void Never_offers_pieces_of_windows()
    {
        Assert.False(Offer("NVDisplay", "NVIDIA", @"c:\windows\System32\DriverStore\nv.exe"));
        Assert.True(Offer("Otro", "ACME", @"C:\WindowsTools\x.exe"));
        Assert.False(Offer("Otro", "ACME", ""));
    }

    [Theory]
    [InlineData("AdobeARMservice", "Adobe Inc.", Verdict.Expendable)]
    [InlineData("GoogleUpdaterService140", "Google LLC", Verdict.Expendable)]
    [InlineData("LogiOptionsPlus", "Logitech", Verdict.Careful)]
    [InlineData("NordVPN Service", "nordvpn s.a.", Verdict.Careful)]
    [InlineData("Intelligent Placer", "ACME", Verdict.None)]
    [InlineData("SupportAssistAgent", "Dell Inc.", Verdict.Expendable)]
    public void Judges_background(string name, string company, Verdict verdict) => Assert.Equal(verdict, BackgroundRules.Judge(name, name, @"C:\X\x.exe", company).Verdict);

    [Fact]
    public void Company_ending_in_a_dot() => Assert.StartsWith("De Ejemplo S.L. Si", BackgroundRules.Judge("x", "x", "x.exe", "Ejemplo S.L.").Note);

    static string Xml(string trigger, string on = "true", string command = @"""C:\X\x.exe""") =>
        $"\uFEFF<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><Triggers>{trigger}</Triggers><Settings><Enabled>{on}</Enabled></Settings><Actions><Exec><Command>{command}</Command></Exec></Actions></Task>";

    [Fact]
    public void Reads_only_tasks_that_open_with_windows()
    {
        Assert.Equal((true, @"C:\X\x.exe"), BackgroundRules.Task(Xml("<LogonTrigger/>")));
        Assert.Equal((false, @"C:\X\x.exe"), BackgroundRules.Task(Xml("<BootTrigger><Enabled>true</Enabled></BootTrigger>", "false")));
        Assert.Null(BackgroundRules.Task(Xml("<LogonTrigger><Enabled>false</Enabled></LogonTrigger>")));
        Assert.Null(BackgroundRules.Task(Xml("<CalendarTrigger/>")));
        Assert.Null(BackgroundRules.Task(Xml("<LogonTrigger/>", command: "")));
        Assert.Null(BackgroundRules.Task("esto no es xml"));
        Assert.Null(BackgroundRules.Task(""));
    }

    [Fact]
    public void Footer_says_kind_and_memory()
    {
        Assert.Equal("Servicio", BackgroundRules.Foot("Servicio", 0));
        Assert.StartsWith("Servicio · 45", BackgroundRules.Foot("Servicio", 45L << 20));
        Assert.True(BackgroundRules.WasDelayed("2,1"));
        Assert.False(BackgroundRules.WasDelayed("2,0"));
        Assert.False(BackgroundRules.WasDelayed(null));
    }

    static bool Says(string title, params string[] facts) => Advice.From(facts.Select(f => "DATO\t" + f)).Any(a => a.Title.Contains(title));

    [Fact]
    public void Hardware_trouble_needs_to_repeat()
    {
        Assert.False(Says("sin contestar", "reintento\t20261201", "reintento\t20261201"));
        Assert.True(Says("sin contestar", "reintento\t20261201", "reintento\t20261205"));
        Assert.False(Says("dando errores", "fallo\t20261201~19", "fallo\t20261201~47"));
        Assert.True(Says("dando errores", "fallo\t20261201~19", "fallo\t20261202~19"));
        Assert.True(Says("dando errores", "fallo\t20261201~18"));
    }

    [Fact]
    public void Lights_linux_and_xbox_mode()
    {
        Assert.True(Says("sin luces", "uso\tsignalrgb~50000000")); Assert.False(Says("sin luces", "uso\tchrome~50000000"));
        Assert.True(Says("tope a Linux", "uso\tvmmemWSL~3221225472")); Assert.False(Says("tope a Linux", "uso\tvmmemWSL~1073741824"));
        const string strong = "grafica\tNVIDIA GeForce RTX 4070~2560~oem7.inf";
        Assert.True(Says("modo Xbox", "version\t26300", "xbox\t1", strong));
        Assert.False(Says("modo Xbox", "version\t26300", strong)); Assert.False(Says("modo Xbox", "version\t22631", "xbox\t1", strong)); Assert.False(Says("modo Xbox", "version\t26300", "xbox\t1"));
    }

    [Fact]
    public void Old_graphics_driver()
    {
        const string card = "grafica\tNVIDIA GeForce RTX 4070~2560~oem7.inf", weak = "grafica\tIntel(R) UHD Graphics 770~1920~oem9.inf";
        Assert.True(Says("driver nuevo", card, "driver\tNVIDIA GeForce RTX 4070~400"));
        Assert.False(Says("driver nuevo", card, "driver\tNVIDIA GeForce RTX 4070~300"));
        Assert.False(Says("driver nuevo", card));
        Assert.False(Says("driver nuevo", weak, "driver\tIntel(R) UHD Graphics 770~900"));
    }

    [Fact]
    public void Little_memory()
    {
        Assert.True(Says("Pon más RAM", "ram\t8589934592~3200~3200~8"));
        Assert.False(Says("segundo módulo", "ram\t8589934592~3200~3200~8"));
        Assert.True(Says("Pon más RAM", "ram\t4294967296~3200~3200~12", "ram\t4294967296~3200~3200~12"));
        Assert.False(Says("Pon más RAM", "ram\t8589934592~6400~6400~0")); // soldada
        Assert.False(Says("Pon más RAM", "ram\t17179869184~3200~3200~8"));
        Assert.True(Says("segundo módulo", "ram\t17179869184~3200~3200~8"));
    }

    [Fact]
    public void Slow_wifi_and_programs_that_hide()
    {
        Assert.True(Says("Wi-Fi", "wifi\t72200000"));
        Assert.False(Says("Wi-Fi", "wifi\t433300000"));
        Assert.False(Says("Wi-Fi"));
        Assert.True(Says("al cerrar su ventana", "uso\tms-teams~314572800"));
        Assert.False(Says("al cerrar su ventana", "uso\tms-teams~1048576", "uso\tchrome~3221225472"));
    }

    [Theory]
    [InlineData("13th Gen Intel(R) Core(TM) i7-13700K~Intel64 Family 6 Model 183 Stepping 1~297", true)] // 0x129
    [InlineData("13th Gen Intel(R) Core(TM) i7-13700K~Intel64 Family 6 Model 183 Stepping 1~299", false)] // 0x12B
    [InlineData("Intel(R) Core(TM) i9-14900HX~Intel64 Family 6 Model 183 Stepping 1~297", false)]
    [InlineData("13th Gen Intel(R) Core(TM) i5-13400~Intel64 Family 6 Model 191 Stepping 2~50", false)]
    [InlineData("AMD Ryzen 7 7800X3D 8-Core Processor~AMD64 Family 25 Model 97 Stepping 2~174", false)]
    public void Old_intel_microcode(string cpu, bool told) => Assert.Equal(told, Says("Actualiza la BIOS", "procesador\t" + cpu));

    [Fact]
    public void Resizable_bar()
    {
        const string card = "grafica\tNVIDIA GeForce RTX 4070~2560~oem7.inf";
        Assert.True(Says("Resizable BAR", card, "barra\t256"));
        Assert.False(Says("Resizable BAR", card, "barra\t16384"));
        Assert.False(Says("Resizable BAR", card, "barra\t256", "bateria\t1"));
        Assert.False(Says("Resizable BAR", "grafica\tNVIDIA GeForce RTX 2070~2560~oem7.inf", "barra\t256"));
    }
}

public class CleanerTests
{
    [Fact]
    public void Deletes_only_old_files_and_never_follows_links()
    {
        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
        try
        {
            string Make(string name, bool old)
            {
                var file = Path.Combine(root, name);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, "12345");
                if (old) { File.SetCreationTime(file, DateTime.Now.AddDays(-9)); File.SetLastWriteTime(file, DateTime.Now.AddDays(-9)); }
                return file;
            }
            var oldFile = Make("temp/viejo", true); var newFile = Make("temp/nuevo", false); var inner = Make("temp/a/b/viejo", true); var mine = Make("documentos/importante", true);
            Directory.CreateSymbolicLink(Path.Combine(root, "temp", "enlace"), Path.Combine(root, "documentos"));
            File.CreateSymbolicLink(Path.Combine(root, "temp", "enlace2"), mine);

            Assert.Equal(10, Cleaner.Clean(Path.Combine(root, "temp"), DateTime.Now.AddDays(-1)));
            Assert.False(File.Exists(oldFile) || File.Exists(inner));
            Assert.True(File.Exists(newFile) && File.Exists(mine));
            Assert.Equal(0, Cleaner.Clean(Path.Combine(root, "temp", "enlace"), DateTime.Now.AddDays(-1)));
            Assert.True(File.Exists(mine));
            Assert.Equal(0, Cleaner.Clean(Path.Combine(root, "no-existe"), DateTime.Now));

            var local = Path.Combine(root, "AppData", "Local");
            var shader = Make("AppData/Local/NVIDIA/DXCache/a.nvph", false); var low = Make("AppData/LocalLow/Intel/ShaderCache/b", false); var other = Make("AppData/Local/NVIDIA/ajustes", true);
            Assert.Equal(10, Cleaner.ShaderCaches(local).Sum(f => Cleaner.Clean(f, DateTime.MaxValue)));
            Assert.True(!File.Exists(shader) && !File.Exists(low) && File.Exists(other));
        }
        finally { Directory.Delete(root, true); }
    }
}

public class FormatTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData(500_000L, "< 1 MB")]
    [InlineData(52_428_800L, "50 MB")]
    [InlineData(1_610_612_736L, "1,5 GB")]
    public void Sizes(long? bytes, string text) => Assert.Equal(text, Format.Size(bytes));
}
