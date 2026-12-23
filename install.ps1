<#
.SYNOPSIS
    Установка, регистрация и удаление просмотрщика изображений «Кадр» (скрипт).
    Основной способ установки — dist\Kadr-Setup-1.0.exe; этот скрипт даёт те же возможности из командной строки.

.DESCRIPTION
    Без ключей устанавливает программу в %LOCALAPPDATA%\Programs\Kadr и создаёт ярлык в меню «Пуск».
    Права администратора не требуются: все изменения выполняются в профиле текущего пользователя.

.PARAMETER DesktopShortcut
    Дополнительно создать ярлык на рабочем столе.

.PARAMETER Register
    Добавить «Кадр» в список «Открыть с помощью» и зарегистрировать тип Kadr.Image.

.PARAMETER SetDefault
    Назначить «Кадр» программой по умолчанию для изображений (JPG, PNG, GIF, BMP, TIFF, ICO, WebP,
    AVIF, HEIC, JPEG XR и др.). Включает -Register. Ассоциации предыдущей программы заменяются.

.PARAMETER Uninstall
    Удалить программу, ярлыки, регистрацию и назначенные «Кадру» ассоциации по умолчанию.
    Настройки в %APPDATA%\Kadr не удаляются.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1 -DesktopShortcut -SetDefault

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Programs\Kadr\install.ps1" -Uninstall
#>
param(
    [switch]$DesktopShortcut,
    [switch]$Register,
    [switch]$SetDefault,
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'

$appName = 'Кадр'
$exeName = 'Kadr.exe'
$progId = 'Kadr.Image'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\Kadr'
$targetExe = Join-Path $installDir $exeName
$installedScript = Join-Path $installDir 'install.ps1'
$startMenuLnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'Кадр.lnk'
$desktopLnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Кадр.lnk'

$extensions = @(
    '.jpg', '.jpeg', '.jpe', '.jfif', '.png', '.apng', '.gif', '.bmp', '.dib',
    '.tif', '.tiff', '.ico', '.webp', '.avif', '.heic', '.heif', '.jxr', '.wdp', '.hdp'
)

$classesRoot = 'HKCU:\Software\Classes'
$progKey = Join-Path $classesRoot $progId
$appKey = Join-Path $classesRoot 'Applications\Kadr.exe'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Kadr'
$fileExtsRoot = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts'

function Stop-InstalledKadr {
    try {
        Get-Process -Name 'Kadr' -ErrorAction SilentlyContinue | ForEach-Object {
            $path = $null
            try { $path = $_.Path } catch { }
            if ($path -and $path.StartsWith($installDir, [StringComparison]::OrdinalIgnoreCase)) {
                Write-Host 'Закрываю запущенный «Кадр»...'
                Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
                Start-Sleep -Milliseconds 600
            }
        }
    } catch {
    }
}

function New-KadrShortcut([string]$lnkPath) {
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($lnkPath)
    $shortcut.TargetPath = $targetExe
    $shortcut.WorkingDirectory = $installDir
    $shortcut.IconLocation = "$targetExe,0"
    $shortcut.Description = 'Кадр — просмотр изображений'
    $shortcut.Save()
}

function Remove-KadrRegistry {
    if (Test-Path $progKey) { Remove-Item $progKey -Recurse -Force }
    if (Test-Path $appKey) { Remove-Item $appKey -Recurse -Force }
    if (Test-Path $uninstallKey) { Remove-Item $uninstallKey -Recurse -Force }
    foreach ($ext in $extensions) {
        $openWith = Join-Path $classesRoot ("$ext\OpenWithProgids")
        if (Test-Path $openWith) {
            Remove-ItemProperty -Path $openWith -Name $progId -ErrorAction SilentlyContinue
            $key = Get-Item $openWith -ErrorAction SilentlyContinue
            if ($key -and $key.ValueCount -eq 0 -and $key.SubKeyCount -eq 0) {
                $parent = Split-Path $openWith -Parent
                Remove-Item $openWith -Force -ErrorAction SilentlyContinue
                $parentKey = Get-Item $parent -ErrorAction SilentlyContinue
                if ($parentKey -and $parentKey.SubKeyCount -eq 0 -and $parentKey.ValueCount -le 1) {
                    $default = $parentKey.GetValue('')
                    if ($parentKey.ValueCount -eq 0 -or $default -eq $null -or "$default" -eq '') {
                        Remove-Item $parent -Force -ErrorAction SilentlyContinue
                    }
                }
            }
        }

        $fileExtsOpenWith = Join-Path $fileExtsRoot ("$ext\OpenWithProgids")
        if (Test-Path $fileExtsOpenWith) {
            Remove-ItemProperty -Path $fileExtsOpenWith -Name $progId -ErrorAction SilentlyContinue
        }

        $userChoice = Join-Path $fileExtsRoot ("$ext\UserChoice")
        if (Test-Path $userChoice) {
            $prog = $null
            try { $prog = (Get-ItemProperty -Path $userChoice -ErrorAction Stop).ProgId } catch { }
            if ($prog -eq $progId) {
                Remove-Item -Path $userChoice -Recurse -Force -ErrorAction SilentlyContinue
            }
        }
    }
}

if ($Uninstall) {
    Write-Host 'Удаление «Кадр»...'
    Stop-InstalledKadr
    foreach ($lnk in @($startMenuLnk, $desktopLnk)) {
        if (Test-Path -LiteralPath $lnk) { Remove-Item -LiteralPath $lnk -Force }
    }
    Remove-KadrRegistry
    if (Test-Path -LiteralPath $installDir) {
        Remove-Item -LiteralPath $installDir -Recurse -Force
    }
    Write-Host '«Кадр» удалён. Настройки в %APPDATA%\Kadr сохранены — при желании удалите эту папку вручную.'
    exit 0
}

# ── Поиск исходного exe ──────────────────────────────────────────────────────
$candidates = @(
    (Join-Path $PSScriptRoot "dist\$exeName"),
    (Join-Path $PSScriptRoot $exeName)
)
$sourceExe = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $sourceExe) {
    throw "Не найден $exeName. Сначала соберите программу: powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1"
}
if ([IO.Path]::GetFullPath($sourceExe).Equals([IO.Path]::GetFullPath($targetExe), [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Установочный скрипт уже запущен из папки установки. Запустите его из папки с проектом.'
}

# ── Копирование файлов ───────────────────────────────────────────────────────
Stop-InstalledKadr
if (-not (Test-Path -LiteralPath $installDir)) {
    New-Item -ItemType Directory -Path $installDir -Force | Out-Null
}
Copy-Item -LiteralPath $sourceExe -Destination $targetExe -Force
Copy-Item -LiteralPath $PSCommandPath -Destination $installedScript -Force
Write-Host "Скопировано: $targetExe"

# ── Ярлыки ───────────────────────────────────────────────────────────────────
New-KadrShortcut $startMenuLnk
Write-Host "Ярлык в меню «Пуск»: $startMenuLnk"
if ($DesktopShortcut) {
    New-KadrShortcut $desktopLnk
    Write-Host "Ярлык на рабочем столе: $desktopLnk"
}

# ── Регистрация «Открыть с помощью» ─────────────────────────────────────────
if ($SetDefault) { $Register = $true }
if ($Register) {
    $command = '"' + $targetExe + '" "%1"'

    New-Item -Path (Join-Path $progKey 'shell\open\command') -Force | Out-Null
    New-Item -Path (Join-Path $progKey 'DefaultIcon') -Force | Out-Null
    Set-ItemProperty -Path $progKey -Name '(default)' -Value 'Изображение «Кадр»'
    Set-ItemProperty -Path (Join-Path $progKey 'DefaultIcon') -Name '(default)' -Value "$targetExe,0"
    Set-ItemProperty -Path (Join-Path $progKey 'shell\open\command') -Name '(default)' -Value $command

    New-Item -Path (Join-Path $appKey 'shell\open\command') -Force | Out-Null
    New-Item -Path (Join-Path $appKey 'DefaultIcon') -Force | Out-Null
    New-Item -Path (Join-Path $appKey 'SupportedTypes') -Force | Out-Null
    Set-ItemProperty -Path $appKey -Name 'FriendlyAppName' -Value 'Кадр'
    Set-ItemProperty -Path (Join-Path $appKey 'DefaultIcon') -Name '(default)' -Value "$targetExe,0"
    Set-ItemProperty -Path (Join-Path $appKey 'shell\open\command') -Name '(default)' -Value $command

    foreach ($ext in $extensions) {
        New-ItemProperty -Path (Join-Path $appKey 'SupportedTypes') -Name $ext -Value '' -PropertyType String -Force | Out-Null
        $openWith = Join-Path $classesRoot ("$ext\OpenWithProgids")
        if (-not (Test-Path $openWith)) { New-Item -Path $openWith -Force | Out-Null }
        New-ItemProperty -Path $openWith -Name $progId -Value '' -PropertyType String -Force | Out-Null
        try {
            $sub = "Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\$ext\OpenWithProgids"
            $k = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($sub)
            $k.SetValue($progId, [byte[]]@(), [Microsoft.Win32.RegistryValueKind]::None)
            $k.Close()
        } catch {
        }
    }
    Write-Host 'Программа добавлена в список «Открыть с помощью».'
}

# ── Назначение программы по умолчанию для изображений ───────────────────────
if ($SetDefault) {
    if (-not ('KadrUCHash' -as [type])) {
        Add-Type -TypeDefinition @"
using System;
using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;

public static class KadrUCHash {
    private const string Experience = "user choice set via windows user experience {d18b6dd5-6124-4341-9318-804003bafa0b}";
    private const int HKCU = unchecked((int)0x80000001);

    private static uint WordSwap(uint v) { return (v >> 16) | (v << 16); }

    public static string Compute(string ext, string sid, string progId, long rawFileTime) {
        long clamped = rawFileTime - (rawFileTime % 600000000L);
        string stamp = clamped.ToString("x16");
        string text = (ext + sid + progId).ToLowerInvariant() + stamp + Experience + "\0";
        byte[] data = Encoding.Unicode.GetBytes(text);
        byte[] md5;
        using (MD5 m = MD5.Create()) { md5 = m.ComputeHash(data); }
        byte[] a = Part1(data, md5);
        byte[] b = Part2(data, md5);
        byte[] r = new byte[8];
        for (int i = 0; i < 8; i++) r[i] = (byte)(a[i] ^ b[i]);
        return Convert.ToBase64String(r);
    }

    private static byte[] Part1(byte[] data, byte[] hashedData) {
        byte[] result = new byte[8];
        unchecked {
            uint length = (uint)((((data.Length >> 2) & 1) < 1 ? 1 : 0) + (data.Length >> 2) - 1);
            uint[] dwordData = new uint[length];
            uint[] dwordMd5 = new uint[4];
            for (int i = 0; i < dwordData.Length; i++) dwordData[i] = BitConverter.ToUInt32(data, i * 4);
            dwordMd5[0] = BitConverter.ToUInt32(hashedData, 0);
            dwordMd5[1] = BitConverter.ToUInt32(hashedData, 4);
            dwordMd5[2] = BitConverter.ToUInt32(hashedData, 8);
            dwordMd5[3] = BitConverter.ToUInt32(hashedData, 12);
            if (length <= 1 || (length & 1) == 1) return result;
            uint v5 = 0, v6 = 0;
            uint v7 = (length - 2) >> 1;
            uint v18 = v7++;
            uint v8 = v7;
            uint v19 = v7;
            uint res = 0;
            uint v9 = (dwordMd5[1] | 1) + 0x13DB0000u;
            uint v10 = (dwordMd5[0] | 1) + 0x69FB0000u;
            do {
                uint v11 = dwordData[v6] + res;
                v6 += 2;
                uint v12 = 0x79F8A395u * (v10 * v11 - 0x10FA9605u * (v11 >> 16)) + 0x689B6B9Fu * ((v10 * v11 - 0x10FA9605u * (v11 >> 16)) >> 16);
                uint v13 = 0xEA970001u * v12 - 0x3C101569u * (v12 >> 16);
                uint v14 = v13 + v5;
                uint v15 = v9 * (dwordData[v6 - 1] + v13) - 0x3CE8EC25u * ((dwordData[v6 - 1] + v13) >> 16);
                res = 0x1EC90001u * (0x59C3AF2Du * v15 - 0x2232E0F1u * (v15 >> 16)) + 0x35BD1EC9u * ((0x59C3AF2Du * v15 - 0x2232E0F1u * (v15 >> 16)) >> 16);
                v5 = res + v14;
                --v8;
            } while (v8 != 0);
            if (length - 2 - 2 * v18 == 1) {
                uint v16 = (dwordData[2 * v19] + res) * v10 - 0x10FA9605u * ((dwordData[2 * v19] + res) >> 16);
                uint v17 = 0x39646B9Fu * (v16 >> 16) + 0x28DBA395u * v16 - 0x3C101569u * ((0x689B6B9Fu * (v16 >> 16) + 0x79F8A395u * v16) >> 16);
                res = 0x35BD1EC9u * ((0x59C3AF2Du * (v17 * v9 - 0x3CE8EC25u * (v17 >> 16)) - 0x2232E0F1u * ((v17 * v9 - 0x3CE8EC25u * (v17 >> 16)) >> 16)) >> 16) + 0x2A18AF2Du * (v17 * v9 - 0x3CE8EC25u * (v17 >> 16)) - 0xFD6BE0F1u * ((v17 * v9 - 0x3CE8EC25u * (v17 >> 16)) >> 16);
                v5 += res + v17;
            }
            BitConverter.GetBytes(res).CopyTo(result, 0);
            BitConverter.GetBytes(v5).CopyTo(result, 4);
            return result;
        }
    }

    private static byte[] Part2(byte[] data, byte[] hashedData) {
        byte[] result = new byte[8];
        unchecked {
            uint length = (uint)((((data.Length >> 2) & 1) < 1 ? 1 : 0) + (data.Length >> 2) - 1);
            uint[] dwordData = new uint[length];
            uint[] dwordMd5 = new uint[4];
            for (int i = 0; i < dwordData.Length; i++) dwordData[i] = BitConverter.ToUInt32(data, i * 4);
            dwordMd5[0] = BitConverter.ToUInt32(hashedData, 0);
            dwordMd5[1] = BitConverter.ToUInt32(hashedData, 4);
            dwordMd5[2] = BitConverter.ToUInt32(hashedData, 8);
            dwordMd5[3] = BitConverter.ToUInt32(hashedData, 12);
            if (length <= 1 || (length & 1) == 1) return result;
            uint v5 = 0, v6 = 0, v7 = 0;
            uint v25 = (length - 2) >> 1;
            uint v21 = dwordMd5[0] | 1;
            uint v22 = dwordMd5[1] | 1;
            uint v23 = 0xB1110000u * v21;
            uint v24 = 0x16F50000u * v22;
            uint v8 = v25 + 1;
            do {
                v6 += 2;
                uint v9 = (dwordData[v6 - 2] + v5) * v23 - 0x30674EEFu * (v21 * (dwordData[v6 - 2] + v5) >> 16);
                uint v10 = v9 >> 16;
                uint v11 = 0xE9B30000u * v10 + 0x12CEB96Du * ((0x5B9F0000u * v9 - 0x78F7A461u * v10) >> 16);
                uint v12 = 0x1D830000u * v11 + 0x257E1D83u * (v11 >> 16);
                uint v13 = ((v12 + dwordData[v6 - 1]) * v24 - 0x5D8BE90Bu * ((v22 * (v12 + dwordData[v6 - 1])) >> 16)) >> 16;
                uint v14 = 0x96FF0000u * ((v12 + dwordData[v6 - 1]) * v24 - 0x5D8BE90Bu * ((v22 * (v12 + dwordData[v6 - 1])) >> 16)) - 0x2C7C6901u * v13 >> 16;
                v5 = 0xF2310000u * v14 - 0x405B6097u * ((0x7C932B89u * v14 - 0x5C890000u * v13) >> 16);
                v7 += v5 + v12;
                --v8;
            } while (v8 != 0);
            if (length - 2 - 2 * v25 == 1) {
                uint v15 = 0xB1110000u * v21 * (dwordData[2 * (v25 + 1)] + v5) - 0x30674EEFu * (v21 * (dwordData[2 * (v25 + 1)] + v5) >> 16);
                uint v16 = v15 >> 16;
                uint v17 = (0x5B9F0000u * v15 - 0x78F7A461u * (v15 >> 16)) >> 16;
                uint v18 = 0x257E1D83u * ((0xE9B30000u * v16 + 0x12CEB96Du * v17) >> 16) + 0x3BC70000u * v17;
                uint v19 = (0x16F50000u * v18 * v22 - 0x5D8BE90Bu * (v18 * v22 >> 16)) >> 16;
                uint v20 = (0x96FF0000u * (0x16F50000u * v18 * v22 - 0x5D8BE90Bu * (v18 * v22 >> 16)) - 0x2C7C6901u * v19) >> 16;
                v5 = 0xF2310000u * v20 - 0x405B6097u * ((0x7C932B89u * v20 - 0x5C890000u * v19) >> 16);
                v7 += v5 + v18;
            }
            BitConverter.GetBytes(v5).CopyTo(result, 0);
            BitConverter.GetBytes(v7).CopyTo(result, 4);
            return result;
        }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegOpenKeyEx(IntPtr hKey, string subKey, int options, int samDesired, out IntPtr hkResult);
    [DllImport("advapi32.dll")]
    private static extern int RegQueryInfoKey(IntPtr hKey, IntPtr lpClass, IntPtr lpcchClass, IntPtr lpReserved,
        IntPtr lpcSubKeys, IntPtr lpcbMaxSubKeyLen, IntPtr lpcbMaxClassLen, IntPtr lpcValues,
        IntPtr lpcbMaxValueNameLen, IntPtr lpcbMaxValueLen, IntPtr lpcbSecurityDescriptor, out long lpftLastWriteTime);
    [DllImport("advapi32.dll")]
    private static extern int RegCloseKey(IntPtr hKey);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegDeleteTree(IntPtr hKey, string subKey);

    public static long GetKeyLastWrite(string subKey) {
        IntPtr h;
        if (RegOpenKeyEx(new IntPtr(HKCU), subKey, 0, 0x20019, out h) != 0) return 0;
        try {
            long ft;
            if (RegQueryInfoKey(h, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out ft) != 0) return 0;
            return ft;
        } finally { RegCloseKey(h); }
    }

    // Удаление UserChoice через родительский ключ FileExts\<ext> (работает и для защищённых системой ключей).
    public static int DeleteUserChoice(string ext) {
        IntPtr parent;
        int rc = RegOpenKeyEx(new IntPtr(HKCU), "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\FileExts\\" + ext, 0, 0x20006, out parent);
        if (rc != 0) return rc;
        try { return RegDeleteTree(parent, "UserChoice"); } finally { RegCloseKey(parent); }
    }
}
"@
    }

    $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $okCount = 0
    foreach ($ext in $extensions) {
        $sub = "Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\$ext\UserChoice"
        $key = "HKCU:\$sub"
        $ok = $false
        for ($attempt = 0; $attempt -lt 6 -and -not $ok; $attempt++) {
            try {
                [void][KadrUCHash]::DeleteUserChoice($ext)
                if (Test-Path $key) { Remove-Item -Path $key -Recurse -Force -ErrorAction SilentlyContinue }
                $k = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($sub)
                $k.SetValue('ProgId', $progId, [Microsoft.Win32.RegistryValueKind]::String)
                $ft = [KadrUCHash]::GetKeyLastWrite($sub)
                $hash = [KadrUCHash]::Compute($ext, $sid, $progId, $ft)
                $k.SetValue('Hash', $hash, [Microsoft.Win32.RegistryValueKind]::String)
                $k.Close()
                $ft2 = [KadrUCHash]::GetKeyLastWrite($sub)
                $check = [KadrUCHash]::Compute($ext, $sid, $progId, $ft2)
                $ok = ($check -eq (Get-ItemProperty -Path $key).Hash)
            } catch {
                $ok = $false
            }
            if (-not $ok) { Start-Sleep -Milliseconds 60 }
        }
        if ($ok) { $okCount++ }
    }
    Write-Host ("Программа по умолчанию для изображений: назначено форматов — {0} из {1}." -f $okCount, $extensions.Count)
}

# ── Запись в «Установка и удаление программ» ────────────────────────────────
if (-not (Test-Path $uninstallKey)) { New-Item -Path $uninstallKey -Force | Out-Null }
Set-ItemProperty -Path $uninstallKey -Name 'DisplayName' -Value 'Кадр — просмотр изображений'
Set-ItemProperty -Path $uninstallKey -Name 'DisplayVersion' -Value '1.0'
Set-ItemProperty -Path $uninstallKey -Name 'Publisher' -Value 'Кадр'
Set-ItemProperty -Path $uninstallKey -Name 'DisplayIcon' -Value "$targetExe,0"
Set-ItemProperty -Path $uninstallKey -Name 'InstallLocation' -Value $installDir
Set-ItemProperty -Path $uninstallKey -Name 'UninstallString' -Value ('powershell.exe -NoProfile -ExecutionPolicy Bypass -File "' + $installedScript + '" -Uninstall')
New-ItemProperty -Path $uninstallKey -Name 'NoModify' -Value 1 -PropertyType DWord -Force | Out-Null
New-ItemProperty -Path $uninstallKey -Name 'NoRepair' -Value 1 -PropertyType DWord -Force | Out-Null

Write-Host ''
Write-Host 'Готово! «Кадр» установлен. Запустить:'
Write-Host ("  " + $targetExe)
