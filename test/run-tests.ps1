# Runs all tests without opening a window or using the mouse, keyboard, screen or clipboard.
# Needs: Python with playwright, numpy and pillow. Pictures of failed tests go to test-results.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$temp = Join-Path $env:TEMP ("scrolly-tests-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $temp | Out-Null
Set-Location $root
if (Test-Path test-results) { Remove-Item test-results\stitch_*.png, test-results\web_*.png }
try {
    $csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    foreach ($name in 'StitchTest', 'WebStitch') {
        & $csc -nologo "-out:$temp\$name.exe" -r:System.Drawing.dll "test\$name.cs" src\Stitcher.cs
        if ($LASTEXITCODE) { throw "Could not build $name" }
    }
    # Both tests run at the same time.
    $stitch = Start-Process "$temp\StitchTest.exe" -WindowStyle Hidden -PassThru -RedirectStandardOutput "$temp\stitch.txt"
    $null = $stitch.Handle # keeps the exit code readable
    python test\web_test.py "$temp\WebStitch.exe" "$temp\web"
    $web = $LASTEXITCODE
    $stitch.WaitForExit()
    Get-Content "$temp\stitch.txt"
    $failed = $web -ne 0 -or $stitch.ExitCode -ne 0
}
finally { Remove-Item -Recurse -Force $temp }
if ($failed) { 'RESULT: some tests FAILED, see test-results'; exit 1 }
'RESULT: all tests passed'
