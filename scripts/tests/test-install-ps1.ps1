# Tests for scripts/install.ps1 on Windows. They mirror the scenarios of scripts/tests/test-install-sh.sh against a fake release
# tree that a local python http.server serves on 127.0.0.1. The fake slnfgen.exe is a real program, compiled with csc.exe from
# the .NET Framework (every Windows runner has it), and it prints the version of its release. Plain asserts, no Pester.
#
# Run it in both editions, from the repository root:
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/tests/test-install-ps1.ps1
#   pwsh -NoProfile -File scripts/tests/test-install-ps1.ps1
# Three of the tests run the installer the way the README does: the raw form (irm | iex, with Invoke-Expression) and the
# scriptblock form with parameters. They run in a child PowerShell of this host, so that a failure of the form itself is
# seen, and they do not change the session of this script. A docs test holds the README's one-liner to its exact text.
# The exit status is 0 when every test passes and 1 otherwise. Each failure prints what was expected. Needs Windows and
# Python 3 (python3 or python). The tests use a scratch folder under %TEMP%, which is removed at the end.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($env:OS -ne 'Windows_NT') {
    Write-Host 'test-install-ps1: these tests run on Windows only.'
    exit 1
}

$script:RepoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$script:Installer = Join-Path $script:RepoRoot 'scripts\install.ps1'
$script:Scratch = Join-Path ([System.IO.Path]::GetTempPath()) ('slnfgen-install-ps1-' + [guid]::NewGuid().ToString('N'))
$script:Server = $null
$script:SavedBase = $env:SLNFGEN_RELEASE_BASE_URL
$script:SavedTemp = $env:TEMP
$script:SavedTmp = $env:TMP
$script:SavedPath = $env:Path
$script:SavedLocalAppData = $env:LOCALAPPDATA
$script:CurrentFolder = ''
$script:Csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'

function Assert-Equal($Expected, $Actual, [string]$Message) {
    if ([string]$Expected -cne [string]$Actual) {
        throw "${Message}: expected [$Expected], got [$Actual]"
    }
}

# A console may break a long message across lines, so the comparison treats every run of white space as one space.
function Assert-Contains([string]$Needle, [string]$Haystack, [string]$Message) {
    $flatNeedle = [regex]::Replace($Needle, '\s+', ' ')
    $flatHaystack = [regex]::Replace($Haystack, '\s+', ' ')
    if (-not $flatHaystack.Contains($flatNeedle)) {
        throw "${Message}: expected the output to contain [$Needle], got [$Haystack]"
    }
}

function Assert-NotContains([string]$Needle, [string]$Haystack, [string]$Message) {
    if ($Haystack.Contains($Needle)) {
        throw "${Message}: the output must not contain [$Needle]"
    }
}

function Assert-Exists([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "expected a file at $Path"
    }
}

function Assert-Missing([string]$Path) {
    if (Test-Path -LiteralPath $Path) {
        throw "a file or folder must not exist at $Path"
    }
}

function Get-Digest([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}

# Runs a program and returns its exit code and its output. PowerShell 5.1 turns native stderr into errors when the preference
# is Stop, so the preference is relaxed for the call.
function Invoke-Native([string]$FilePath, [string[]]$Arguments) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $lines = & $FilePath @Arguments 2>&1 | ForEach-Object { [string]$_ }
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
    return [pscustomobject]@{ ExitCode = $exitCode; Output = (@($lines) -join "`n") }
}

function Find-Python {
    foreach ($name in @('python3', 'python')) {
        $command = Get-Command $name -ErrorAction SilentlyContinue
        if ($null -eq $command) {
            continue
        }
        $probe = Invoke-Native -FilePath $command.Source -Arguments @('-c', 'import sys; sys.exit(0 if sys.version_info[0] >= 3 else 1)')
        if ($probe.ExitCode -eq 0) {
            return $command.Source
        }
    }
    throw 'No Python 3 interpreter (python3 or python) is on PATH.'
}

# Runs install.ps1 in a child process, with the release base and the temporary folder of the current scenario.
function Invoke-Installer([string[]]$Arguments) {
    $hostPath = (Get-Process -Id $PID).Path
    return Invoke-Native -FilePath $hostPath -Arguments (@('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $script:Installer) + $Arguments)
}

# Quotes a value as a PowerShell string literal, so that a path with an apostrophe reaches the child process unchanged.
function Quote-PowerShellLiteral([string]$Value) {
    return "'" + $Value.Replace("'", "''") + "'"
}

# Runs a command in a child PowerShell of this host, the way a user runs a one-liner in a terminal. The command is passed
# encoded, so its quotes reach the child unchanged. The execution policy is Restricted, the default of Windows PowerShell
# on client Windows: the README forms must work under it, because they load no script file.
function Invoke-ChildShell([string]$Command) {
    $hostPath = (Get-Process -Id $PID).Path
    $encoded = [System.Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($Command))
    return Invoke-Native -FilePath $hostPath -Arguments @('-NoProfile', '-ExecutionPolicy', 'Restricted', '-EncodedCommand', $encoded)
}

# The names that install.ps1 defines in a session: its variables and every function of its syntax tree, so that a new
# function is checked too. runFromFile is the one variable that the script defines besides its two parameters.
function Get-InstallerSessionNames {
    $parsed = [System.Management.Automation.Language.Parser]::ParseFile($script:Installer, [ref]$null, [ref]$null)
    $functions = $parsed.FindAll({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true)
    $names = @('variable:Version', 'variable:Dir', 'variable:runFromFile')
    foreach ($function in $functions) {
        $names += "function:$($function.Name)"
    }
    return $names
}

# The command of the raw form: the file is read and passed to Invoke-Expression, which is what "irm | iex" does. Then it
# prints the installer's names that are still defined in the session, as left=<names>.
function Get-RawFormCommand {
    $names = @(Get-InstallerSessionNames | ForEach-Object { Quote-PowerShellLiteral $_ })
    return "Get-Content -Raw -LiteralPath $(Quote-PowerShellLiteral $script:Installer) | Invoke-Expression; " +
        "Write-Output ('left=' + ((@($($names -join ', ')) | Where-Object { Test-Path -LiteralPath `$_ }) -join ','))"
}

# The command of the scriptblock form: the file text becomes a scriptblock, which is called with the given arguments.
function Get-ScriptBlockFormCommand([string]$Arguments) {
    return "& ([scriptblock]::Create((Get-Content -Raw -LiteralPath $(Quote-PowerShellLiteral $script:Installer)))) $Arguments"
}

function Read-RepoText([string]$RelativePath) {
    return [System.IO.File]::ReadAllText((Join-Path $script:RepoRoot $RelativePath), [System.Text.Encoding]::UTF8)
}

# Compiles a fake slnfgen.exe. With --version it prints the version. With --sleep it runs for a minute, so that a test can
# have a running process. It appends to the file named by SLNFGEN_FAKE_MARKER each time it runs.
function New-FakeProgram([string]$Path, [string]$Version) {
    $source = @"
using System;
using System.IO;
class Program
{
    static int Main(string[] args)
    {
        string marker = Environment.GetEnvironmentVariable("SLNFGEN_FAKE_MARKER");
        if (!string.IsNullOrEmpty(marker))
        {
            File.AppendAllText(marker, "ran" + Environment.NewLine);
        }
        if (args.Length == 1 && args[0] == "--sleep")
        {
            System.Threading.Thread.Sleep(60000);
            return 0;
        }
        if (args.Length == 1 && args[0] == "--version")
        {
            Console.WriteLine("$Version");
            return 0;
        }
        Console.WriteLine("fake");
        return 2;
    }
}
"@
    $sourcePath = [System.IO.Path]::ChangeExtension($Path, '.cs')
    [System.IO.File]::WriteAllText($sourcePath, $source, (New-Object System.Text.UTF8Encoding $false))
    if (Test-Path -LiteralPath $script:Csc) {
        $result = Invoke-Native -FilePath $script:Csc -Arguments @('/nologo', '/target:exe', "/out:$Path", $sourcePath)
        if ($result.ExitCode -ne 0) {
            throw "csc.exe failed: $($result.Output)"
        }
    }
    else {
        Add-Type -TypeDefinition $source -OutputAssembly $Path -OutputType ConsoleApplication
    }
    Assert-Exists $Path
}

# Writes a zip with the given entries. The value of each entry is its bytes.
function New-ReleaseArchive([string]$Path, [hashtable]$Entries) {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if (Test-Path -LiteralPath $Path) {
        Remove-Item -LiteralPath $Path -Force
    }
    $zip = [System.IO.Compression.ZipFile]::Open($Path, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($name in $Entries.Keys) {
            $bytes = [byte[]]$Entries[$name]
            $entry = $zip.CreateEntry($name)
            $stream = $entry.Open()
            try {
                $stream.Write($bytes, 0, $bytes.Length)
            }
            finally {
                $stream.Dispose()
            }
        }
    }
    finally {
        $zip.Dispose()
    }
}

# Writes SHA256SUMS for the slnfgen archives of a folder, in sha256sum format with LF line ends and no BOM.
function Write-Checksums([string]$Folder) {
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($file in (Get-ChildItem -LiteralPath $Folder -File | Where-Object { $_.Name.StartsWith('slnfgen-') } | Sort-Object Name)) {
        $lines.Add("$(Get-Digest $file.FullName)".ToLowerInvariant() + '  ' + $file.Name)
    }
    $text = (@($lines) -join "`n") + "`n"
    [System.IO.File]::WriteAllText((Join-Path $Folder 'SHA256SUMS'), $text, (New-Object System.Text.UTF8Encoding $false))
}

# Builds the release folder of one version: a win-x64 zip with the fake program, and for the other platforms a file that
# is never downloaded by the win-x64 tests, which only need its name in SHA256SUMS.
function New-FakeRelease([string]$Site, [string]$Version, [string[]]$Platforms) {
    $folder = Join-Path $Site "download\v$Version"
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    foreach ($platform in $Platforms) {
        if ($platform -eq 'win-x64') {
            $program = Join-Path $script:Scratch "program-$Version.exe"
            New-FakeProgram -Path $program -Version $Version
            $archive = Join-Path $folder "slnfgen-$Version-win-x64.zip"
            New-ReleaseArchive -Path $archive -Entries @{
                'slnfgen.exe' = [System.IO.File]::ReadAllBytes($program)
                'LICENSE'     = [System.Text.Encoding]::UTF8.GetBytes('license')
                'README.md'   = [System.Text.Encoding]::UTF8.GetBytes('readme')
            }
        }
        else {
            [System.IO.File]::WriteAllText((Join-Path $folder "slnfgen-$Version-$platform.tar.gz"), 'not used by the win-x64 tests')
        }
    }
    Write-Checksums $folder
}

function Publish-Latest([string]$Site, [string]$Version) {
    $latest = Join-Path $Site 'latest\download'
    New-Item -ItemType Directory -Force -Path $latest | Out-Null
    Copy-Item -Path (Join-Path $Site "download\v$Version\*") -Destination $latest -Force
}

# Starts python's http.server on a free loopback port, and waits until it answers.
function Start-FakeServer([string]$Site) {
    $python = Find-Python
    $listener = New-Object System.Net.Sockets.TcpListener -ArgumentList @([System.Net.IPAddress]::Loopback, 0)
    $listener.Start()
    $port = ([System.Net.IPEndPoint]$listener.LocalEndpoint).Port
    $listener.Stop()
    $process = Start-Process -FilePath $python -ArgumentList @('-m', 'http.server', '--bind', '127.0.0.1', "$port") `
        -WorkingDirectory $Site -PassThru -WindowStyle Hidden `
        -RedirectStandardOutput "$Site.server.log" -RedirectStandardError "$Site.server.err"
    $base = "http://127.0.0.1:$port"
    for ($attempt = 0; $attempt -lt 50; $attempt++) {
        try {
            Invoke-WebRequest -UseBasicParsing -Uri "$base/" -TimeoutSec 2 | Out-Null
            return [pscustomobject]@{ Process = $process; Base = $base }
        }
        catch {
            Start-Sleep -Milliseconds 200
        }
    }
    throw "the test server did not answer at $base"
}

# Starts a scenario: a fresh folder with a site, a bin folder and a temporary folder, and a server for the site. The
# scenario is stopped by Stop-Scenario, which also restores the environment.
function Start-Scenario([string]$Name, [string[]]$Versions, [string]$Latest, [string[]]$Platforms) {
    $script:CurrentFolder = Join-Path $script:Scratch $Name
    $site = Join-Path $script:CurrentFolder 'site'
    New-Item -ItemType Directory -Force -Path $site, (Join-Path $script:CurrentFolder 'tmp') | Out-Null
    foreach ($version in $Versions) {
        New-FakeRelease -Site $site -Version $version -Platforms $Platforms
    }
    if (-not [string]::IsNullOrEmpty($Latest)) {
        Publish-Latest -Site $site -Version $Latest
    }
    $script:Server = Start-FakeServer -Site $site
    $env:SLNFGEN_RELEASE_BASE_URL = $script:Server.Base
    $env:TEMP = Join-Path $script:CurrentFolder 'tmp'
    $env:TMP = $env:TEMP
    return (Join-Path $script:CurrentFolder 'site')
}

function Stop-Scenario {
    if ($null -ne $script:Server) {
        Stop-Process -Id $script:Server.Process.Id -Force -ErrorAction SilentlyContinue
        $script:Server = $null
    }
    $env:SLNFGEN_RELEASE_BASE_URL = $script:SavedBase
    $env:TEMP = $script:SavedTemp
    $env:TMP = $script:SavedTmp
    $env:Path = $script:SavedPath
    $env:LOCALAPPDATA = $script:SavedLocalAppData
    $env:SLNFGEN_FAKE_MARKER = $null
}

function Test-InstallsTheLatestReleaseIntoTheFolder {
    $null = Start-Scenario -Name 'latest' -Versions @('0.1.0', '0.2.0') -Latest '0.2.0' -Platforms @('win-x64', 'linux-x64', 'osx-arm64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 0 $result.ExitCode 'exit code'
    Assert-Contains 'Installed slnfgen 0.2.0 to' $result.Output 'the install message'
    Assert-Equal '0.2.0' (Invoke-Native (Join-Path $bin 'slnfgen.exe') @('--version')).Output 'the installed version'
    Assert-Equal 'slnfgen.exe' ((Get-ChildItem -LiteralPath $bin | ForEach-Object { $_.Name }) -join ',') 'the folder holds only the executable'
    Assert-Equal '' ((Get-ChildItem -LiteralPath (Join-Path $script:CurrentFolder 'tmp') | ForEach-Object { $_.Name }) -join ',') 'the work folder is removed'
}

function Test-InstallsTheVersionItIsAskedFor {
    $null = Start-Scenario -Name 'pinned' -Versions @('0.1.0', '0.2.0') -Latest '0.2.0' -Platforms @('win-x64', 'linux-x64', 'osx-arm64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $result = Invoke-Installer @('-Version', '0.1.0', '-Dir', $bin)
    Assert-Equal 0 $result.ExitCode 'exit code'
    Assert-Equal '0.1.0' (Invoke-Native (Join-Path $bin 'slnfgen.exe') @('--version')).Output 'the installed version'
}

function Test-InstallsAPrereleaseOnlyWhenAskedFor {
    $null = Start-Scenario -Name 'prerelease' -Versions @('0.2.0', '0.3.0-rc.1') -Latest '0.2.0' -Platforms @('win-x64', 'linux-x64', 'osx-arm64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 0 $result.ExitCode 'the latest install exit code'
    Assert-Equal '0.2.0' (Invoke-Native (Join-Path $bin 'slnfgen.exe') @('--version')).Output 'the latest version'
    $result = Invoke-Installer @('-Version', '0.3.0-rc.1', '-Dir', $bin)
    Assert-Equal 0 $result.ExitCode 'the pre-release install exit code'
    Assert-Equal '0.3.0-rc.1' (Invoke-Native (Join-Path $bin 'slnfgen.exe') @('--version')).Output 'the pre-release version'
}

function Test-UpgradesAnExistingInstallWhenRunAgain {
    $null = Start-Scenario -Name 'upgrade' -Versions @('0.1.0', '0.2.0') -Latest '0.2.0' -Platforms @('win-x64', 'linux-x64', 'osx-arm64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $null = Invoke-Installer @('-Version', '0.1.0', '-Dir', $bin)
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 0 $result.ExitCode 'exit code of the upgrade'
    Assert-Equal '0.2.0' (Invoke-Native (Join-Path $bin 'slnfgen.exe') @('--version')).Output 'the upgraded version'
}

function Test-RefusesAChecksumMismatchAndKeepsTheInstalledFile {
    $site = Start-Scenario -Name 'mismatch' -Versions @('0.1.0', '0.2.0') -Latest '0.2.0' -Platforms @('win-x64', 'linux-x64', 'osx-arm64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $null = Invoke-Installer @('-Version', '0.1.0', '-Dir', $bin)
    $before = Get-Digest (Join-Path $bin 'slnfgen.exe')
    $marker = Join-Path $script:CurrentFolder 'ran.txt'
    $env:SLNFGEN_FAKE_MARKER = $marker

    $archive = Join-Path $site 'download\v0.2.0\slnfgen-0.2.0-win-x64.zip'
    $bytes = [System.IO.File]::ReadAllBytes($archive)
    $bytes[100] = $bytes[100] -bxor 0xFF
    [System.IO.File]::WriteAllBytes($archive, $bytes)
    Publish-Latest -Site $site -Version '0.2.0'

    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 1 $result.ExitCode 'exit code'
    Assert-Contains 'does not match its SHA-256 digest' $result.Output 'the message'
    Assert-Equal $before (Get-Digest (Join-Path $bin 'slnfgen.exe')) 'the installed file is unchanged'
    Assert-Missing $marker
    Assert-Equal '' ((Get-ChildItem -LiteralPath (Join-Path $script:CurrentFolder 'tmp') | ForEach-Object { $_.Name }) -join ',') 'no work folder is left'
}

function Test-RefusesAReleaseWithNoArchiveForWindows {
    $null = Start-Scenario -Name 'no-win' -Versions @('0.2.0') -Latest '0.2.0' -Platforms @('linux-x64', 'osx-arm64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 1 $result.ExitCode 'exit code'
    Assert-Contains 'lists no archive for win-x64' $result.Output 'the message'
    Assert-Missing (Join-Path $bin 'slnfgen.exe')
}

function Test-RefusesAChecksumListWithTwoVersions {
    $site = Start-Scenario -Name 'two-versions' -Versions @('0.1.0', '0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $both = (Get-Content -LiteralPath (Join-Path $site 'download\v0.1.0\SHA256SUMS') -Raw) + (Get-Content -LiteralPath (Join-Path $site 'download\v0.2.0\SHA256SUMS') -Raw)
    [System.IO.File]::WriteAllText((Join-Path $site 'latest\download\SHA256SUMS'), $both, (New-Object System.Text.UTF8Encoding $false))
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 1 $result.ExitCode 'exit code'
    Assert-Contains 'lists archives of more than one version (0.1.0 and 0.2.0)' $result.Output 'the message'
    Assert-Missing (Join-Path $bin 'slnfgen.exe')
}

function Test-RefusesAnOversizedChecksumFile {
    $site = Start-Scenario -Name 'oversized' -Versions @('0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $sums = Join-Path $site 'latest\download\SHA256SUMS'
    # Blank lines are valid lines, so only the size limit can refuse this file.
    $padding = [System.Text.Encoding]::ASCII.GetBytes("`n" * 1048577)
    $appended = [System.IO.File]::Open($sums, [System.IO.FileMode]::Append, [System.IO.FileAccess]::Write)
    try {
        $appended.Write($padding, 0, $padding.Length)
    }
    finally {
        $appended.Dispose()
    }
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 1 $result.ExitCode 'exit code'
    Assert-Contains 'SHA256SUMS' $result.Output 'the message'
    Assert-Missing (Join-Path $bin 'slnfgen.exe')
}

function Test-RefusesAnArchiveWithAnExtraMember {
    $site = Start-Scenario -Name 'extra-member' -Versions @('0.2.0') -Latest $null -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $folder = Join-Path $site 'download\v0.2.0'
    New-ReleaseArchive -Path (Join-Path $folder 'slnfgen-0.2.0-win-x64.zip') -Entries @{
        'slnfgen.exe' = [System.Text.Encoding]::UTF8.GetBytes('MZ')
        'extra.txt'   = [System.Text.Encoding]::UTF8.GetBytes('extra')
    }
    Write-Checksums $folder
    Publish-Latest -Site $site -Version '0.2.0'
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 1 $result.ExitCode 'exit code'
    Assert-Contains 'must hold slnfgen.exe, LICENSE and README.md' $result.Output 'the message'
    Assert-Contains 'extra.txt' $result.Output 'the message names the extra member'
    Assert-Missing (Join-Path $bin 'slnfgen.exe')
}

function Test-RefusesAnArchiveWithAMemberThatLeavesTheFolder {
    $site = Start-Scenario -Name 'traversal' -Versions @('0.2.0') -Latest $null -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $folder = Join-Path $site 'download\v0.2.0'
    New-ReleaseArchive -Path (Join-Path $folder 'slnfgen-0.2.0-win-x64.zip') -Entries @{
        '../escaped.exe' = [System.Text.Encoding]::UTF8.GetBytes('MZ')
        'slnfgen.exe'    = [System.Text.Encoding]::UTF8.GetBytes('MZ')
    }
    Write-Checksums $folder
    Publish-Latest -Site $site -Version '0.2.0'
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 1 $result.ExitCode 'exit code'
    Assert-Contains 'must hold slnfgen.exe, LICENSE and README.md' $result.Output 'the message'
    Assert-Missing (Join-Path $bin 'slnfgen.exe')
}

function Test-RefusesAReleaseBaseThatIsNotHttps {
    $null = Start-Scenario -Name 'base' -Versions @('0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $env:SLNFGEN_RELEASE_BASE_URL = 'http://example.com/releases'
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 1 $result.ExitCode 'exit code'
    Assert-Contains 'SLNFGEN_RELEASE_BASE_URL must start with https://' $result.Output 'the message'
    Assert-Missing $bin
}

function Test-RefusesAReleaseBaseWithAUserNameAQueryOrAFragment {
    $null = Start-Scenario -Name 'base-parts' -Versions @('0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    foreach ($base in @('https://user:pw@github.com/Endrelur/slnfgen/releases', 'https://x/?a=b', 'https://x/#f', 'http://localhost@evil.com', 'http://127.0.0.1:80@evil')) {
        $env:SLNFGEN_RELEASE_BASE_URL = $base
        $result = Invoke-Installer @('-Dir', $bin)
        Assert-Equal 1 $result.ExitCode "exit code for $base"
        Assert-Contains 'may not contain a user name, a query or a fragment' $result.Output "the message for $base"
    }
    Assert-Missing $bin
}

# A name in SHA256SUMS that holds an escape and a bell is printed as question marks, so no control character reaches the
# terminal. The line is valid except for its name, so the message is the one about the name.
function Test-PrintsNoControlCharactersFromTheReleaseFiles {
    $site = Start-Scenario -Name 'control' -Versions @('0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $badName = 'slnfgen-' + [char]27 + [char]7 + '.zip'
    $line = ('0' * 64) + '  ' + $badName + "`n"
    [System.IO.File]::AppendAllText((Join-Path $site 'latest\download\SHA256SUMS'), $line, (New-Object System.Text.UTF8Encoding $false))
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 1 $result.ExitCode 'exit code'
    Assert-Contains 'is not a slnfgen archive name' $result.Output 'the message'
    # PowerShell 7 colours its own error text with SGR sequences (ESC [ ... m). Those are removed first, so that any other
    # escape character in the output is one that came from the release file.
    $withoutColours = [regex]::Replace($result.Output, [string][char]27 + '\[[0-9;]*m', '')
    Assert-NotContains ([string][char]27) $withoutColours 'the message holds an escape character'
    Assert-NotContains ([string][char]7) $withoutColours 'the message holds a bell character'
}

function Test-RefusesAVersionThatIsNotExact {
    $null = Start-Scenario -Name 'version' -Versions @('0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $result = Invoke-Installer @('-Version', '1.2', '-Dir', $bin)
    Assert-Equal 1 $result.ExitCode 'exit code'
    # The console wraps long messages, so the line breaks are folded before the text is looked up.
    Assert-Contains 'does not match' ($result.Output -replace '\s+', ' ') 'the message'
    Assert-Missing $bin
}

function Test-PrintsThePathHintOnlyWhenTheFolderIsNotOnPath {
    $null = Start-Scenario -Name 'path-hint' -Versions @('0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 0 $result.ExitCode 'exit code'
    Assert-Contains 'is not on your PATH' $result.Output 'the hint when the folder is not on PATH'
    $env:Path = "$bin;$env:Path"
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 0 $result.ExitCode 'exit code when the folder is on PATH'
    Assert-NotContains 'is not on your PATH' $result.Output 'the hint when the folder is on PATH'
}

function Test-RefusesToReplaceARunningExecutable {
    $null = Start-Scenario -Name 'running' -Versions @('0.1.0', '0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $null = Invoke-Installer @('-Version', '0.1.0', '-Dir', $bin)
    $running = Start-Process -FilePath (Join-Path $bin 'slnfgen.exe') -ArgumentList '--sleep' -PassThru -WindowStyle Hidden
    try {
        Start-Sleep -Seconds 1
        $result = Invoke-Installer @('-Dir', $bin)
        Assert-Equal 1 $result.ExitCode 'exit code'
        Assert-Contains 'is running' $result.Output 'the message'
        Assert-Equal '0.1.0' (Invoke-Native (Join-Path $bin 'slnfgen.exe') @('--version')).Output 'the installed version is unchanged'
    }
    finally {
        Stop-Process -Id $running.Id -Force -ErrorAction SilentlyContinue
    }
}

function Test-RefusesToReplaceAnExecutableThatIsLocked {
    $null = Start-Scenario -Name 'locked' -Versions @('0.1.0', '0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $null = Invoke-Installer @('-Version', '0.1.0', '-Dir', $bin)
    $before = Get-Digest (Join-Path $bin 'slnfgen.exe')
    $lock = New-Object System.IO.FileStream -ArgumentList @((Join-Path $bin 'slnfgen.exe'), [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
    try {
        $result = Invoke-Installer @('-Dir', $bin)
        Assert-Equal 1 $result.ExitCode 'exit code'
        Assert-Contains 'could not replace' $result.Output 'the message'
    }
    finally {
        $lock.Dispose()
    }
    Assert-Equal $before (Get-Digest (Join-Path $bin 'slnfgen.exe')) 'the locked file is unchanged'
    Assert-Equal '0.1.0' (Invoke-Native (Join-Path $bin 'slnfgen.exe') @('--version')).Output 'the installed version is unchanged'
}

function Test-ContainsNoSudoOrElevation {
    $text = [System.IO.File]::ReadAllText($script:Installer)
    Assert-NotContains 'sudo' $text.ToLowerInvariant() 'the script'
    Assert-NotContains 'runas' $text.ToLowerInvariant() 'the script'
}

# Finds the first occurrence of a byte sequence at or after a start offset, and fails when there is none.
function Find-Bytes([byte[]]$Haystack, [byte[]]$Needle, [int]$Start) {
    for ($index = $Start; $index -le $Haystack.Length - $Needle.Length; $index++) {
        $matched = $true
        for ($offset = 0; $offset -lt $Needle.Length; $offset++) {
            if ($Haystack[$index + $offset] -ne $Needle[$offset]) {
                $matched = $false
                break
            }
        }
        if ($matched) {
            return $index
        }
    }
    throw 'the zip signature was not found'
}

# Writes a zip whose slnfgen.exe holds ActualSize zero bytes, then sets the uncompressed size in its local and central headers
# to DeclaredSize. A zip can declare a size that its data does not have, so the copy must count the bytes itself.
function New-ZipWithFalseDeclaredSize([string]$Path, [long]$ActualSize, [uint32]$DeclaredSize) {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if (Test-Path -LiteralPath $Path) {
        Remove-Item -LiteralPath $Path -Force
    }
    $zip = [System.IO.Compression.ZipFile]::Open($Path, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        $entry = $zip.CreateEntry('slnfgen.exe', [System.IO.Compression.CompressionLevel]::Optimal)
        $stream = $entry.Open()
        try {
            $zeros = New-Object byte[] 65536
            $left = $ActualSize
            while ($left -gt 0) {
                $count = [int][Math]::Min([long]$zeros.Length, $left)
                $stream.Write($zeros, 0, $count)
                $left -= $count
            }
        }
        finally {
            $stream.Dispose()
        }
    }
    finally {
        $zip.Dispose()
    }
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    $declared = [System.BitConverter]::GetBytes($DeclaredSize)
    $localOffset = Find-Bytes -Haystack $bytes -Needle ([byte[]](0x50, 0x4b, 0x03, 0x04)) -Start 0
    $centralOffset = Find-Bytes -Haystack $bytes -Needle ([byte[]](0x50, 0x4b, 0x01, 0x02)) -Start 0
    [Array]::Copy($declared, 0, $bytes, $localOffset + 22, 4)
    [Array]::Copy($declared, 0, $bytes, $centralOffset + 24, 4)
    [System.IO.File]::WriteAllBytes($Path, $bytes)
}

# The declared size is 1000 bytes and the member holds 400 MiB. A runtime may trust the declared size, and then the install
# is refused by the zip reader; a runtime that does not trust it is refused by the count in Copy-Bounded. Either way nothing
# may be installed.
function Test-RefusesAnExecutableLargerThanTheLimitWhoseDeclaredSizeIsFalse {
    $site = Start-Scenario -Name 'bomb' -Versions @('0.2.0') -Latest $null -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $folder = Join-Path $site 'download\v0.2.0'
    New-ZipWithFalseDeclaredSize -Path (Join-Path $folder 'slnfgen-0.2.0-win-x64.zip') -ActualSize 419430400 -DeclaredSize 1000
    Write-Checksums $folder
    Publish-Latest -Site $site -Version '0.2.0'
    $result = Invoke-Installer @('-Dir', $bin)
    Assert-Equal 1 $result.ExitCode "exit code (the output was: $($result.Output))"
    Assert-Missing (Join-Path $bin 'slnfgen.exe')
}

# Copy-Bounded stops at the limit even when the source has more bytes than it. The file keeps at most the limit.
function Test-CopyBoundedStopsAtTheLimit {
    # install.ps1 runs the installer when it is dot-sourced, so the function is lifted out of the script with the parser.
    $parsed = [System.Management.Automation.Language.Parser]::ParseFile($script:Installer, [ref]$null, [ref]$null)
    $definition = $parsed.Find({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Copy-Bounded' }, $true)
    . ([scriptblock]::Create($definition.Extent.Text))
    $source = New-Object System.IO.MemoryStream
    $source.SetLength(2MB)
    $destination = Join-Path $script:Scratch 'bounded.bin'
    try {
        Copy-Bounded -Source $source -Destination $destination -Limit 1MB -Subject 'The test source'
        throw 'a source longer than the limit was copied'
    }
    catch {
        if ($_.Exception.Message -notlike '*is larger than*') {
            throw
        }
    }
    $written = (Get-Item -LiteralPath $destination).Length
    if ($written -gt 1MB) {
        throw "the destination holds $written bytes, more than the limit"
    }
}

# The raw form of the README, "irm | iex", in a child PowerShell with this scenario's LOCALAPPDATA and release base. It must
# install the latest release, print no attribute error, and leave none of the installer's variables or functions behind.
function Test-RawOneLinerInstallsWithoutTheAttributeError {
    $null = Start-Scenario -Name 'raw-form' -Versions @('0.1.0', '0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $localAppData = Join-Path $script:CurrentFolder 'local'
    $env:LOCALAPPDATA = $localAppData
    $result = Invoke-ChildShell (Get-RawFormCommand)
    Assert-Equal 0 $result.ExitCode 'exit code'
    Assert-NotContains 'The attribute cannot be added' $result.Output 'the message'
    Assert-Contains 'Installed slnfgen 0.2.0 to' $result.Output 'the install message'
    Assert-Equal '0.2.0' (Invoke-Native (Join-Path $localAppData 'slnfgen\bin\slnfgen.exe') @('--version')).Output 'the installed version'
    $left = [regex]::Match($result.Output, 'left=[^\r\n]*').Value
    Assert-Equal 'left=' $left 'the names left in the session'
}

# The scriptblock form with parameters installs the version it is asked for.
function Test-ScriptBlockFormInstallsTheRequestedVersion {
    $null = Start-Scenario -Name 'scriptblock-form' -Versions @('0.1.0', '0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $result = Invoke-ChildShell (Get-ScriptBlockFormCommand ('-Version ' + (Quote-PowerShellLiteral '0.1.0') + ' -Dir ' + (Quote-PowerShellLiteral $bin)))
    Assert-Equal 0 $result.ExitCode 'exit code'
    Assert-Contains 'Installed slnfgen 0.1.0 to' $result.Output 'the install message'
    Assert-Equal '0.1.0' (Invoke-Native (Join-Path $bin 'slnfgen.exe') @('--version')).Output 'the installed version'
}

# The scriptblock form with a version that is not exact fails with the rule in its message, and installs nothing.
function Test-ScriptBlockFormRefusesAVersionThatIsNotExact {
    $null = Start-Scenario -Name 'scriptblock-bad-version' -Versions @('0.2.0') -Latest '0.2.0' -Platforms @('win-x64')
    $bin = Join-Path $script:CurrentFolder 'bin'
    $result = Invoke-ChildShell (Get-ScriptBlockFormCommand ('-Version ' + (Quote-PowerShellLiteral '1.2') + ' -Dir ' + (Quote-PowerShellLiteral $bin)))
    Assert-Equal 1 $result.ExitCode 'exit code'
    # The console wraps long messages, so the line breaks are folded before the text is looked up.
    Assert-Contains 'does not match' ($result.Output -replace '\s+', ' ') 'the message'
    Assert-Contains 'X.Y.Z or X.Y.Z-suffix' ($result.Output -replace '\s+', ' ') 'the message names the accepted forms'
    Assert-Missing $bin
}

# The README and docs/install.md recommend one Windows one-liner. The test holds its exact text, so the docs and the test
# cannot drift apart. The README and the install guide must not pipe the script into iex, which breaks on the parameter block.
function Test-DocsRecommendTheScriptBlockOneLiner {
    $oneLiner = '& ([scriptblock]::Create((irm https://github.com/Endrelur/slnfgen/releases/latest/download/install.ps1)))'
    $withParameters = $oneLiner + ' -Version 0.1.0 -Dir C:\Tools\slnfgen'
    Assert-Contains $oneLiner (Read-RepoText 'README.md') 'README.md'
    Assert-Contains $oneLiner (Read-RepoText 'docs\install.md') 'docs\install.md'
    Assert-Contains $withParameters (Read-RepoText 'docs\install.md') 'docs\install.md, the parameter form'
    foreach ($path in @('README.md', 'docs\install.md', 'AGENTS.md', 'skills\slnfgen\SKILL.md')) {
        Assert-NotContains '| iex' (Read-RepoText $path) $path
    }
}

# The error that a user of the raw form sees is documented, with its fix, in the install guide and the troubleshooting guide.
function Test-DocsShowTheAttributeErrorAndItsFix {
    $message = 'The attribute cannot be added because variable Version with value  would no longer be valid'
    Assert-Contains $message (Read-RepoText 'docs\install.md') 'docs\install.md'
    Assert-Contains $message (Read-RepoText 'docs\troubleshooting.md') 'docs\troubleshooting.md'
}

$tests = @(
    'Test-RawOneLinerInstallsWithoutTheAttributeError',
    'Test-ScriptBlockFormInstallsTheRequestedVersion',
    'Test-ScriptBlockFormRefusesAVersionThatIsNotExact',
    'Test-DocsRecommendTheScriptBlockOneLiner',
    'Test-DocsShowTheAttributeErrorAndItsFix',
    'Test-InstallsTheLatestReleaseIntoTheFolder',
    'Test-InstallsTheVersionItIsAskedFor',
    'Test-InstallsAPrereleaseOnlyWhenAskedFor',
    'Test-UpgradesAnExistingInstallWhenRunAgain',
    'Test-RefusesAChecksumMismatchAndKeepsTheInstalledFile',
    'Test-RefusesAReleaseWithNoArchiveForWindows',
    'Test-RefusesAChecksumListWithTwoVersions',
    'Test-RefusesAnOversizedChecksumFile',
    'Test-RefusesAnArchiveWithAnExtraMember',
    'Test-RefusesAnArchiveWithAMemberThatLeavesTheFolder',
    'Test-RefusesAnExecutableLargerThanTheLimitWhoseDeclaredSizeIsFalse',
    'Test-CopyBoundedStopsAtTheLimit',
    'Test-RefusesAReleaseBaseThatIsNotHttps',
    'Test-RefusesAReleaseBaseWithAUserNameAQueryOrAFragment',
    'Test-PrintsNoControlCharactersFromTheReleaseFiles',
    'Test-RefusesAVersionThatIsNotExact',
    'Test-PrintsThePathHintOnlyWhenTheFolderIsNotOnPath',
    'Test-RefusesToReplaceARunningExecutable',
    'Test-RefusesToReplaceAnExecutableThatIsLocked',
    'Test-ContainsNoSudoOrElevation'
)

$passed = 0
$failed = 0
New-Item -ItemType Directory -Force -Path $script:Scratch | Out-Null
try {
    foreach ($test in $tests) {
        try {
            & $test
            $passed++
            Write-Host "ok    $test"
        }
        catch {
            $failed++
            Write-Host "FAIL  $test"
            Write-Host "      $($_.Exception.Message)"
        }
        finally {
            Stop-Scenario
        }
    }
}
finally {
    Remove-Item -LiteralPath $script:Scratch -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host "install ps1 tests: $passed passed, $failed failed"
if ($failed -gt 0) {
    exit 1
}
exit 0
