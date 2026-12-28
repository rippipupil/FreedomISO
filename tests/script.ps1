# Ejecuta los guiones reales de StoreScript contra un Windows de mentira.
# Uso: FREEDOMISO_SCRIPTS=carpeta dotnet test tests ; pwsh tests/script.ps1 carpeta
param([string]$Folder)
$remove = [IO.File]::ReadAllText("$Folder/remove.ps1"); $list = [IO.File]::ReadAllText("$Folder/list.ps1")
$mail = 'microsoft.windowscommunicationsapps'; $me = 'S-1-5-21-1'; $failed = 0

function Fail([int]$code, $text) { throw [Runtime.InteropServices.COMException]::new($text, $code) }
function Get-AppxPackage {
    [CmdletBinding()] param([switch]$AllUsers, $User, $Name = '*', [string[]]$PackageTypeFilter = @('Main'))
    if (!$AllUsers -and $User -ne $me) { Fail 0x80070005 'usuario' }
    foreach ($a in $w.Apps) {
        if ($a.Name -notlike $Name) { continue }
        if (!$AllUsers -and !$a.Users.Contains($User)) { continue }
        if ($AllUsers -and !$a.Users.Count) { continue }
        foreach ($t in $PackageTypeFilter) {
            if ($t -eq 'Bundle' -and !$a.Bundle) { continue }
            [pscustomobject]@{ Name = $a.Name; PackageFullName = "$($a.Name)_$t"; PackageFamilyName = "$($a.Name)_8wekyb3d8bbwe"; InstallLocation = 'C:\x'; SignatureKind = 'Store'; IsFramework = $false }
        }
    }
}
function Remove-AppxPackage {
    [CmdletBinding()] param($Package, [switch]$AllUsers, $User)
    $a = $w.Apps | Where-Object { $Package -in "$($_.Name)_Main", "$($_.Name)_Bundle" }
    if ($a.Locked) { Fail 0x80073CFA "Error`r`n al quitar" }
    if ($AllUsers -and $a.Bundle -and $Package -like '*_Main') { Fail 0x80073CF1 'es un bundle' }
    if ($AllUsers) { $a.Users.Clear() } else { $null = $a.Users.Remove($User) }
}
function Get-AppxProvisionedPackage { [CmdletBinding()] param([switch]$Online) if ($w.DismBroken) { Fail 0x800F0954 'DISM roto' }; foreach ($n in @($w.Factory)) { [pscustomobject]@{ DisplayName = $n; PackageName = "$($n)_Factory" } } }
function Remove-AppxProvisionedPackage { [CmdletBinding()] param([switch]$Online, $PackageName, [switch]$AllUsers) $w.Factory = @($w.Factory | Where-Object { "$($_)_Factory" -ne $PackageName }) }
function Set-NonRemovableAppsPolicy { [CmdletBinding()] param([switch]$Online, $PackageFamilyName, [bool]$NonRemovable) if (!$w.Stuck) { ($w.Apps | Where-Object { "$($_.Name)_8wekyb3d8bbwe" -eq $PackageFamilyName }).Locked = $NonRemovable } }

function World($change) {
    $new = { param($n, $bundle) @{ Name = $n; Bundle = $bundle; Locked = $false; Users = [Collections.Generic.List[string]]@($me, 'S-1-5-21-2') } }
    $script:w = @{ Apps = @((& $new $mail $true), (& $new "$mail.otra" $true)); Factory = @($mail, "$mail.otra"); DismBroken = $false; Stuck = $false }
    if ($change) { . $change }
    $script:out = @(Invoke-Expression $remove)
}
function Check($what, $ok) { if ($ok) { "bien  $what" } else { $script:failed++; "MAL   $what"; $script:out | ForEach-Object { "        $_" } } }
function Left { $out[-1] }

World;                                  Check 'Correo: fuera de tu usuario, de los demás y de fábrica' ((Left) -eq 'QUEDAN 0' -and !$w.Apps[0].Users.Count -and $mail -notin $w.Factory)
                                        Check 'no toca una app con nombre parecido' ($w.Apps[1].Users.Count -eq 2 -and "$mail.otra" -in $w.Factory)
                                        Check 'sin errores en el caso normal' (!($out -match '0x'))
World { $w.Apps[0].Bundle = $false };   Check 'app que no es bundle' ((Left) -eq 'QUEDAN 0' -and !$w.Apps[0].Users.Count)
World { $w.Apps[0].Users.Clear() };     Check 'ya quitada antes por Windows: limpia la copia de fábrica' ((Left) -eq 'QUEDAN 0' -and $mail -notin $w.Factory)
World { $w.Apps[0].Locked = $true };    Check 'bloqueada: la desbloquea y la quita' ((Left) -eq 'QUEDAN 0' -and !$w.Apps[0].Users.Count)
World { $w.Apps[0].Locked = $true; $w.Stuck = $true }; Check 'imposible: lo dice, con su código y en una línea' ((Left) -eq 'QUEDAN 1' -and ($out -match '^PASO tu usuario: 0x80073CFA Error al quitar$'))
World { $w.DismBroken = $true };        Check 'si falla la copia de fábrica, sigue con lo demás' ((Left) -eq 'QUEDAN 0' -and ($out -match '0x800F0954'))
function Remove-AppxProvisionedPackage { [CmdletBinding()] param([switch]$Online, $PackageName) $w.Factory = @($w.Factory | Where-Object { "$($_)_Factory" -ne $PackageName }) }
Remove-Item function:Set-NonRemovableAppsPolicy
World { $w.Apps[0].Locked = $true };    Check 'Windows sin las opciones nuevas: no se cae' ((Left) -eq 'QUEDAN 1' -and $mail -notin $w.Factory)
World;                                  $script:out = @(Invoke-Expression $list); Check 'lista: queda solo la otra app' ($out.Count -eq 1 -and $out[0].Split("`t").Count -eq 7)
exit $failed
