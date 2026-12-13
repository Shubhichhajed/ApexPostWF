<#
  DEBUGGING-LOG.md, investigation 1. Creates a throw-away git worktree of the commit BEFORE the fix, adds the
  reproduction test, and opens it so you can debug with a conditional breakpoint. Nothing is committed.

    ./tools/week6/reproduce-101st-scan.ps1
    # then in Visual Studio: open <worktree>/ApexPost.sln, set the breakpoints from DEBUGGING-LOG.md,
    # Test Explorer -> Upload101ScansRepro -> Debug
    # clean up afterwards:  git worktree remove --force <worktree>
#>
param([string]$Worktree = (Join-Path ([IO.Path]::GetTempPath()) "apexpost-before-101"))
$ErrorActionPreference = "Stop"
$fix = git log --format=%H --grep "101st-scan" -n 1
if (-not $fix) { throw "Fix commit not found (look for the commit whose message mentions the 101st-scan bug)." }
git worktree add --detach $Worktree "$fix~1"
Copy-Item tools/week6/repro/Upload101ScansRepro.cs (Join-Path $Worktree "tests/ApexPost.Courier.Tests/Upload101ScansRepro.cs")
Write-Host "Worktree ready at $Worktree (code before the fix). Run: dotnet test `"$Worktree/tests/ApexPost.Courier.Tests`" --filter Upload101ScansRepro"
