# Pozene vse teste z merjenjem pokritosti in izpise vrstice, ki se niso pokrite.
# Uporaba (v korenski mapi repozitorija):  .\coverage.ps1

# Stara porocila pobrisemo, da se ne mesajo z novimi
$report = Join-Path $PSScriptRoot "NutriLife.Api.Tests/coverage.cobertura.xml"
if (Test-Path $report) { Remove-Item $report -Force }

dotnet test NutriLife.slnx `
    -p:CollectCoverage=true `
    -p:CoverletOutputFormat=cobertura `
    "-p:ExcludeByFile=**/Microsoft.AspNetCore.OpenApi.SourceGenerators/**/*.cs"

if (-not (Test-Path $report)) {
    Write-Host "Poročilo o pokritosti ni bilo ustvarjeno (preveri, ali so testi uspeli)." -ForegroundColor Red
    exit 1
}

$xml = [xml](Get-Content $report)
$uncovered = foreach ($class in $xml.coverage.packages.package.classes.class) {
    foreach ($line in $class.lines.line) {
        if ($line.hits -eq '0') {
            [pscustomobject]@{ File = $class.filename; Line = [int]$line.number }
        }
    }
}

$rate = [math]::Round([double]$xml.coverage.'line-rate' * 100, 2)
Write-Host ""
Write-Host "Pokritost vrstic: $rate %" -ForegroundColor Cyan

if (-not $uncovered) {
    Write-Host "Vse vrstice so pokrite." -ForegroundColor Green
}
else {
    Write-Host "Nepokrite vrstice:" -ForegroundColor Yellow
    $uncovered |
        Group-Object File |
        ForEach-Object {
            $lines = ($_.Group.Line | Sort-Object -Unique) -join ', '
            Write-Host ("  {0}: {1}" -f (Split-Path $_.Name -Leaf), $lines)
        }
}

# HTML porocilo (ReportGenerator), enako kot coverage-report/index.html
if (Get-Command reportgenerator -ErrorAction SilentlyContinue) {
    $target = Join-Path $PSScriptRoot "coverage-report"
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    reportgenerator "-reports:$report" "-targetdir:$target" "-reporttypes:Html" "-filefilters:-**/obj/**"
    Write-Host "HTML porocilo: $target\index.html" -ForegroundColor Cyan
    Start-Process (Join-Path $target "index.html")
}
else {
    Write-Host "Za HTML porocilo namesti ReportGenerator: dotnet tool install -g dotnet-reportgenerator-globaltool" -ForegroundColor Yellow
}
