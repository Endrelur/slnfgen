<#
.SYNOPSIS
Installs slnfgen from its GitHub release on Windows (win-x64).

.DESCRIPTION
Downloads SHA256SUMS and the win-x64 archive of the release over HTTPS, checks the archive's SHA-256 digest, lists the
archive, and extracts only slnfgen.exe. The extracted copy is run once to check its version, and then it is moved into the
install folder. The downloaded program is not run before the digest check passes. The script needs no administrator rights,
and it does not change the user PATH: when the folder is not on PATH it prints the line to add.

Works in Windows PowerShell 5.1 and in PowerShell 7 on Windows. Run it as a file with:
  powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1
or, to run the latest release from the web, as a scriptblock. Parameters go after the closing parenthesis:
  & ([scriptblock]::Create((irm https://github.com/Endrelur/slnfgen/releases/latest/download/install.ps1)))
  & ([scriptblock]::Create((irm https://github.com/Endrelur/slnfgen/releases/latest/download/install.ps1))) -Version 0.1.0 -Dir C:\Tools\slnfgen

.PARAMETER Version
The exact version to install, such as 0.1.0 or 0.2.0-rc.1. The default is the latest stable release.

.PARAMETER Dir
The folder to install into. The default is slnfgen\bin in %LOCALAPPDATA%. The folder is created when it does not exist.

.NOTES
The environment variable SLNFGEN_RELEASE_BASE_URL replaces the release base, for a mirror. It must start with https://, or be
http://127.0.0.1 or http://localhost, which the tests use. A failure names its cause. Run as a file, a failure ends the script
with exit code 1. Run in a session (the scriptblock form, or Get-Content | Invoke-Expression), it is an error message, and
the session stays open. The archive layout and the file names are described in docs/releasing.md.
#>
param(
    # The version is checked in Install-Slnfgen, not here. A [ValidatePattern] attribute on this block breaks the raw form:
    # Invoke-Expression runs the block as plain statements, and the attribute cannot be attached to a variable that holds ''.
    [string]$Version = '',
    # In a session, these two assignments replace a user's variables with the same names. The script removes them when it
    # ends there (see the end of this file), so the names are not left changed. The scriptblock form has its own scope.
    [string]$Dir = ''
)

# The script body is in a function, so that Set-StrictMode and $ErrorActionPreference apply to the install only. In a
# session the script runs in the user's own session, and a session-wide setting would outlive the install.
function Install-Slnfgen {
    param(
        [string]$RequestedVersion,
        [string]$TargetFolder
    )

    Set-StrictMode -Version Latest
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'

    $maxChecksumBytes = [long]1048576
    $maxArchiveBytes = [long]209715200
    $maxExecutableBytes = [long]314572800
    $releaseVersionPattern = '^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$'

    # Checked before anything else, so that a bad version installs nothing and makes no request.
    if ($RequestedVersion -ne '' -and $RequestedVersion -notmatch $releaseVersionPattern) {
        throw "Version '$(Get-PrintableText $RequestedVersion)' does not match X.Y.Z or X.Y.Z-suffix, such as 0.1.0 or 0.2.0-rc.1. Nothing was installed."
    }

    # Windows PowerShell 5.1 negotiates TLS 1.0 unless TLS 1.2 is added, and the release host needs TLS 1.2.
    [System.Net.ServicePointManager]::SecurityProtocol = `
        [System.Net.ServicePointManager]::SecurityProtocol -bor [System.Net.SecurityProtocolType]::Tls12

    $architecture = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture
    if ($architecture -ne [System.Runtime.InteropServices.Architecture]::X64) {
        throw "slnfgen has no build for Windows $architecture. Supported: win-x64 (x64 Windows)."
    }

    $releaseBase = Get-ReleaseBase
    $installFolder = Resolve-InstallFolder $TargetFolder
    $workFolder = Join-Path ([System.IO.Path]::GetTempPath()) ('slnfgen-install-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $workFolder | Out-Null

    $client = New-HttpClient
    try {
        if ($RequestedVersion -ne '') {
            $checksumUrl = "$releaseBase/download/v$RequestedVersion/SHA256SUMS"
        }
        else {
            $checksumUrl = "$releaseBase/latest/download/SHA256SUMS"
        }
        $checksumPath = Join-Path $workFolder 'SHA256SUMS'
        Write-Host "Downloading $checksumUrl"
        Save-Download -Client $client -Url $checksumUrl -Destination $checksumPath -Limit $maxChecksumBytes -ReleaseBase $releaseBase

        $checksumText = [System.IO.File]::ReadAllText($checksumPath, [System.Text.Encoding]::UTF8)
        $archive = Read-ChecksumList -Text $checksumText -Rid 'win-x64' -RequestedVersion $RequestedVersion

        $archiveUrl = "$releaseBase/download/v$($archive.Version)/$($archive.Name)"
        $archivePath = Join-Path $workFolder $archive.Name
        Write-Host "Downloading $archiveUrl"
        Save-Download -Client $client -Url $archiveUrl -Destination $archivePath -Limit $maxArchiveBytes -ReleaseBase $releaseBase
        Assert-FileDigest -Path $archivePath -ExpectedDigest $archive.Digest -Name $archive.Name
        Assert-ArchiveMembers -Path $archivePath

        $stagedPath = Join-Path $workFolder 'slnfgen.exe'
        Copy-ExecutableFromArchive -ArchivePath $archivePath -Destination $stagedPath -Limit $maxExecutableBytes
        Assert-ReportedVersion -Path $stagedPath -ExpectedVersion $archive.Version -Before 'Nothing was installed.'

        $targetPath = Put-Executable -StagedPath $stagedPath -FolderPath $installFolder -ExpectedVersion $archive.Version
        Write-Host "Installed slnfgen $($archive.Version) to $targetPath"
        Write-PathHint -FolderPath $installFolder
    }
    finally {
        $client.Dispose()
        Remove-Item -LiteralPath $workFolder -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# Makes text that came from a release file or from the downloaded program safe to print in a message: each control character
# is shown as '?', so an escape sequence or a bell cannot reach the terminal.
function Get-PrintableText([string]$Text) {
    return [regex]::Replace($Text, '[\x00-\x1f\x7f]', '?')
}

# Returns the release base. Only https, and the loopback http addresses that the tests use, are accepted.
function Get-ReleaseBase {
    $base = 'https://github.com/Endrelur/slnfgen/releases'
    if (-not [string]::IsNullOrEmpty($env:SLNFGEN_RELEASE_BASE_URL)) {
        $base = $env:SLNFGEN_RELEASE_BASE_URL
    }
    $base = $base.TrimEnd('/')
    if ($base -match '[\x00-\x20\x7f]') {
        throw 'SLNFGEN_RELEASE_BASE_URL contains a space or a control character.'
    }
    if ($base -match '[@?#]') {
        throw "SLNFGEN_RELEASE_BASE_URL may not contain a user name, a query or a fragment: $base"
    }
    if ($base -cmatch '^https://.+') {
        return $base
    }
    if ($base -cmatch '^http://(127\.0\.0\.1|localhost)(:[0-9]+)?(/|$)') {
        return $base
    }
    throw "SLNFGEN_RELEASE_BASE_URL must start with https:// (http://127.0.0.1 and http://localhost are for tests): $base"
}

function Resolve-InstallFolder([string]$RequestedFolder) {
    if ($RequestedFolder -ne '') {
        return [System.IO.Path]::GetFullPath([System.IO.Path]::Combine((Get-Location).ProviderPath, $RequestedFolder))
    }
    if ([string]::IsNullOrEmpty($env:LOCALAPPDATA)) {
        throw 'LOCALAPPDATA is not set, so the default folder is unknown. Give a folder with -Dir, in the scriptblock form (see docs/install.md).'
    }
    return Join-Path $env:LOCALAPPDATA 'slnfgen\bin'
}

# Uses HttpClient, which follows the system proxy settings. Redirects are limited to five, and a request times out after 300
# seconds as a whole, because HttpClient has no separate connect timeout.
function New-HttpClient {
    # Windows PowerShell 5.1 does not load System.Net.Http by default; PowerShell 7 already has it.
    Add-Type -AssemblyName System.Net.Http
    $handler = New-Object System.Net.Http.HttpClientHandler
    $handler.MaxAutomaticRedirections = 5
    $client = New-Object System.Net.Http.HttpClient -ArgumentList $handler
    $client.Timeout = [TimeSpan]::FromSeconds(300)
    $client.DefaultRequestHeaders.UserAgent.ParseAdd('slnfgen-install-ps1')
    return $client
}

# Writes the body of a URL to a file, and stops as soon as the body is larger than the limit. The Content-Length header is
# checked first, and the bytes are counted as they are read, because a server can send a body without that header.
function Save-Download {
    param(
        [System.Net.Http.HttpClient]$Client,
        [string]$Url,
        [string]$Destination,
        [long]$Limit,
        [string]$ReleaseBase
    )

    $response = $Client.GetAsync($Url, [System.Net.Http.HttpCompletionOption]::ResponseHeadersRead).GetAwaiter().GetResult()
    try {
        if (-not $response.IsSuccessStatusCode) {
            throw "could not download $Url (HTTP $([int]$response.StatusCode)). Nothing was installed."
        }
        Assert-AddressAllowed -Uri $response.RequestMessage.RequestUri -ReleaseBase $ReleaseBase
        $declaredLength = $response.Content.Headers.ContentLength
        if ($null -ne $declaredLength -and $declaredLength -gt $Limit) {
            throw "$Url is larger than $Limit bytes. Nothing was installed."
        }
        $source = $response.Content.ReadAsStreamAsync().GetAwaiter().GetResult()
        try {
            Copy-Bounded -Source $source -Destination $Destination -Limit $Limit -Subject $Url
        }
        finally {
            $source.Dispose()
        }
    }
    finally {
        $response.Dispose()
    }
}

# Copies a stream to a new file and counts the bytes as it goes, so that a copy stops at the limit whatever the source
# declares. Subject names what is copied, for the message.
function Copy-Bounded {
    param(
        [System.IO.Stream]$Source,
        [string]$Destination,
        [long]$Limit,
        [string]$Subject
    )

    $buffer = New-Object byte[] 65536
    $total = [long]0
    $file = [System.IO.File]::Create($Destination)
    try {
        while ($true) {
            $count = $Source.Read($buffer, 0, $buffer.Length)
            if ($count -le 0) {
                break
            }
            $total += $count
            if ($total -gt $Limit) {
                throw "$Subject is larger than $Limit bytes. Nothing was installed."
            }
            $file.Write($buffer, 0, $count)
        }
    }
    finally {
        $file.Dispose()
    }
}

# A redirect may move the download to another host, so the address that answered must be https, or a loopback address.
function Assert-AddressAllowed([System.Uri]$Uri, [string]$ReleaseBase) {
    if ($Uri.Scheme -eq 'https') {
        return
    }
    if ($ReleaseBase -cmatch '^http://(127\.0\.0\.1|localhost)' -and $Uri.Scheme -eq 'http' -and $Uri.Host -match '^(127\.0\.0\.1|localhost)$') {
        return
    }
    throw "A redirect to $Uri is not allowed. Nothing was installed."
}

# Reads SHA256SUMS and returns the archive of this platform. The rules are the ones of install.sh: every line has a digest,
# two spaces or a space and an asterisk, and a file name; every slnfgen archive has one version; and the list holds the
# archive of this platform, with the requested version when one was asked for. Comparisons are case-sensitive.
function Read-ChecksumList([string]$Text, [string]$Rid, [string]$RequestedVersion) {
    $names = New-Object 'System.Collections.Generic.HashSet[string]' -ArgumentList ([System.StringComparer]::Ordinal)
    $entryCount = 0
    $listedVersion = ''
    $archive = $null
    $lineNumber = 0
    foreach ($rawLine in ($Text -split "`n")) {
        $lineNumber++
        $line = $rawLine.TrimEnd("`r")
        if ([string]::IsNullOrWhiteSpace($line)) {
            continue
        }
        $match = [regex]::Match($line, '^([0-9a-f]{64}) [ *](.+)$')
        if (-not $match.Success -or $match.Groups[2].Value.IndexOfAny([char[]]@('/', '\')) -ge 0) {
            throw "SHA256SUMS line $lineNumber is not in the sha256sum format: a digest, two spaces and a file name. Nothing was installed."
        }
        $digest = $match.Groups[1].Value
        $name = $match.Groups[2].Value
        if (-not $names.Add($name)) {
            throw "SHA256SUMS lists $(Get-PrintableText $name) twice. Nothing was installed."
        }
        $entryCount++
        if ($name.StartsWith('slnfgen-', [System.StringComparison]::Ordinal) -and ($name.EndsWith('.zip', [System.StringComparison]::Ordinal) -or $name.EndsWith('.tar.gz', [System.StringComparison]::Ordinal))) {
            $split = Split-ArchiveName -Name $name
            if ($null -eq $split) {
                throw "SHA256SUMS lists '$(Get-PrintableText $name)', which is not a slnfgen archive name for a supported platform. Nothing was installed."
            }
            if ($listedVersion -eq '') {
                $listedVersion = $split.Version
            }
            elseif ($listedVersion -cne $split.Version) {
                throw "SHA256SUMS lists archives of more than one version ($listedVersion and $($split.Version)). The release is damaged. Nothing was installed."
            }
            if ($split.Rid -ceq $Rid) {
                $archive = [pscustomobject]@{ Name = $name; Digest = $digest; Version = $split.Version }
            }
        }
    }

    if ($entryCount -eq 0) {
        throw 'SHA256SUMS lists no files. Nothing was installed.'
    }
    if ($RequestedVersion -ne '') {
        if ($listedVersion -ne '' -and $listedVersion -cne $RequestedVersion) {
            throw "Release $RequestedVersion lists archives for $listedVersion. Nothing was installed."
        }
        if ($null -eq $archive) {
            throw "Release $RequestedVersion lists no archive for $Rid. Nothing was installed."
        }
        return $archive
    }
    if ($listedVersion -match '-') {
        throw "The latest release is the pre-release $listedVersion. install.ps1 installs stable releases. Use -Version to install a pre-release."
    }
    if ($null -eq $archive) {
        throw "The latest release lists no archive for $Rid. Nothing was installed."
    }
    return $archive
}

# Splits slnfgen-<version>-<rid>.<ext> into the version and the platform, or returns null for any other name.
function Split-ArchiveName([string]$Name) {
    $platforms = @(
        @{ Rid = 'linux-x64'; Suffix = '-linux-x64.tar.gz' },
        @{ Rid = 'osx-arm64'; Suffix = '-osx-arm64.tar.gz' },
        @{ Rid = 'win-x64'; Suffix = '-win-x64.zip' }
    )
    $prefix = 'slnfgen-'
    foreach ($platform in $platforms) {
        $suffix = [string]$platform.Suffix
        if (-not ($Name.StartsWith($prefix, [System.StringComparison]::Ordinal) -and $Name.EndsWith($suffix, [System.StringComparison]::Ordinal))) {
            continue
        }
        if ($Name.Length -le $prefix.Length + $suffix.Length) {
            return $null
        }
        $version = $Name.Substring($prefix.Length, $Name.Length - $prefix.Length - $suffix.Length)
        if ($version -cmatch '^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$') {
            return @{ Rid = [string]$platform.Rid; Version = $version }
        }
        return $null
    }
    return $null
}

function Assert-FileDigest([string]$Path, [string]$ExpectedDigest, [string]$Name) {
    $actual = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -cne $ExpectedDigest) {
        throw "The download of $Name does not match its SHA-256 digest in SHA256SUMS. Nothing was installed. Run the script again. If it repeats, report it, because the release may be damaged."
    }
}

# The archive holds slnfgen.exe, LICENSE and README.md, as package-release.sh writes it. Each name may appear once, and no
# other name may appear. The check runs before anything is extracted.
function Assert-ArchiveMembers([string]$Path) {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $allowed = @('slnfgen.exe', 'LICENSE', 'README.md')
    $zip = [System.IO.Compression.ZipFile]::OpenRead($Path)
    try {
        $names = New-Object System.Collections.Generic.List[string]
        foreach ($entry in $zip.Entries) {
            $names.Add($entry.FullName)
        }
        $listing = $names -join ', '
        foreach ($name in $names) {
            if (-not ($allowed -ccontains $name)) {
                throw "The archive must hold slnfgen.exe, LICENSE and README.md, each once, and nothing else. It holds: $listing. Nothing was installed."
            }
        }
        $distinct = New-Object 'System.Collections.Generic.HashSet[string]' -ArgumentList ([System.StringComparer]::Ordinal)
        foreach ($name in $names) {
            if (-not $distinct.Add($name)) {
                throw "The archive holds $(Get-PrintableText $name) twice. Nothing was installed."
            }
        }
        if (-not $distinct.Contains('slnfgen.exe')) {
            throw "The archive has no slnfgen.exe. It holds: $listing. Nothing was installed."
        }
    }
    finally {
        $zip.Dispose()
    }
}

function Copy-ExecutableFromArchive([string]$ArchivePath, [string]$Destination, [long]$Limit) {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::OpenRead($ArchivePath)
    try {
        $entry = $zip.GetEntry('slnfgen.exe')
        if ($null -eq $entry) {
            throw 'The archive has no slnfgen.exe. Nothing was installed.'
        }
        if ($entry.Length -gt $Limit) {
            throw "The slnfgen.exe in the archive is larger than $Limit bytes. Nothing was installed."
        }
        $source = $entry.Open()
        try {
            Copy-Bounded -Source $source -Destination $Destination -Limit $Limit -Subject 'The slnfgen.exe in the archive'
        }
        finally {
            $source.Dispose()
        }
    }
    finally {
        $zip.Dispose()
    }
}

# The first run of the downloaded program. It happens after the digest and the listing passed, and before the install folder
# is touched, so a broken new build cannot replace a working install.
function Assert-ReportedVersion([string]$Path, [string]$ExpectedVersion, [string]$Before) {
    $result = Invoke-Program -FilePath $Path
    if ($result.ExitCode -ne 0) {
        throw "the new slnfgen did not run: $(Get-PrintableText $result.Output). $Before"
    }
    $reported = $result.Output.Trim()
    if ($reported -cne $ExpectedVersion) {
        throw "the archive holds slnfgen '$(Get-PrintableText $reported)', not $ExpectedVersion. $Before"
    }
}

# Runs a program with --version. PowerShell 5.1 turns native error output into errors when the error preference is Stop, so
# the preference is relaxed for this one call, and the exit code is read from $LASTEXITCODE.
function Invoke-Program([string]$FilePath) {
    $previousPreference = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $lines = & $FilePath --version 2>&1 | ForEach-Object { [string]$_ }
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previousPreference
    }
    return [pscustomobject]@{ ExitCode = $exitCode; Output = (@($lines) -join "`n") }
}

# Tells whether a process of this executable runs. A process whose path cannot be read is skipped, so another user's
# process does not stop the install.
function Test-ExecutableRunning([string]$Path) {
    foreach ($process in @(Get-Process -Name 'slnfgen' -ErrorAction SilentlyContinue)) {
        $processPath = $null
        try {
            $processPath = $process.Path
        }
        catch {
            $processPath = $null
        }
        if ($processPath -and ($processPath -ieq $Path)) {
            return $true
        }
    }
    return $false
}

# Copies the verified executable next to the target and moves it over the target. The copy has a temporary name in the same
# folder, so the move is a rename. A target that is in use cannot be replaced, and then the old file stays in place.
function Put-Executable([string]$StagedPath, [string]$FolderPath, [string]$ExpectedVersion) {
    try {
        New-Item -ItemType Directory -Force -Path $FolderPath | Out-Null
    }
    catch {
        throw "could not create $FolderPath. Nothing was installed. Choose another folder with -Dir."
    }
    $targetPath = Join-Path $FolderPath 'slnfgen.exe'
    if (Test-Path -LiteralPath $targetPath -PathType Container) {
        throw "$targetPath is a folder. Nothing was installed. Choose another folder with -Dir."
    }
    if (Test-ExecutableRunning -Path $targetPath) {
        throw "$targetPath is running. Run 'slnfgen update' to update it, or close the program that uses it, then run this script again. Nothing was installed."
    }
    $tempPath = Join-Path $FolderPath ('.slnfgen-install-' + [guid]::NewGuid().ToString('N') + '.tmp')
    try {
        [System.IO.File]::Copy($StagedPath, $tempPath, $false)
        try {
            Move-Item -LiteralPath $tempPath -Destination $targetPath -Force -ErrorAction Stop
        }
        catch {
            throw "could not replace $targetPath. It may be in use: close the program that uses it, then run this script again. Nothing was changed."
        }
    }
    finally {
        if (Test-Path -LiteralPath $tempPath) {
            Remove-Item -LiteralPath $tempPath -Force -ErrorAction SilentlyContinue
        }
    }
    Assert-ReportedVersion -Path $targetPath -ExpectedVersion $ExpectedVersion -Before 'The installed file could not be checked.'
    return $targetPath
}

# Prints the PATH line for the folder. The user PATH is not changed: the script only shows what the user can run.
function Write-PathHint([string]$FolderPath) {
    $wanted = $FolderPath.TrimEnd('\')
    $entries = @(([string]$env:Path) -split ';' | ForEach-Object { $_.TrimEnd('\') })
    if ($entries -contains $wanted) {
        return
    }
    Write-Host "Note: $FolderPath is not on your PATH. To run slnfgen from any folder, add it to your user PATH, then open a new terminal. In PowerShell:"
    Write-Host "  [Environment]::SetEnvironmentVariable('Path', [Environment]::GetEnvironmentVariable('Path', 'User') + ';$FolderPath', 'User')"
}

# A script that runs as a file has its own scope, and its variables and functions end with it. Otherwise the script was run
# in the user's session (Invoke-Expression, or the scriptblock form), and the names below are removed when it ends, so that
# a user's own variables and functions are not left changed. A user variable named Version or Dir, or a function with one
# of these names, is replaced at the start and cannot be restored: that is the price of the raw form. The finally block
# runs after a failure too, and the failure is still reported.
$runFromFile = -not [string]::IsNullOrEmpty($PSCommandPath)
$installFailed = $false
try {
    Install-Slnfgen -RequestedVersion $Version -TargetFolder $Dir
}
catch {
    $installFailed = $true
    Write-Error -Message $_.Exception.Message -ErrorAction Continue
}
finally {
    if (-not $runFromFile) {
        foreach ($name in @('Version', 'Dir', 'runFromFile', 'installFailed')) {
            Remove-Variable -Name $name -ErrorAction SilentlyContinue
        }
        foreach ($name in @('Install-Slnfgen', 'Get-PrintableText', 'Get-ReleaseBase', 'Resolve-InstallFolder', 'New-HttpClient', 'Save-Download', 'Copy-Bounded', 'Assert-AddressAllowed', 'Read-ChecksumList', 'Split-ArchiveName', 'Assert-FileDigest', 'Assert-ArchiveMembers', 'Copy-ExecutableFromArchive', 'Assert-ReportedVersion', 'Invoke-Program', 'Test-ExecutableRunning', 'Put-Executable', 'Write-PathHint')) {
            Remove-Item -LiteralPath "Function:\$name" -ErrorAction SilentlyContinue
        }
    }
}

# Started as a file, a failure is the exit code of the process, so that a caller can tell. In the user's own session the
# error above is all that is shown: an exit there would close the terminal window.
if ($installFailed -and $runFromFile) {
    exit 1
}
